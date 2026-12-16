using System;
using System.Collections.Generic;
using System.IO;
using System.Management;

namespace PRDTech.Diagnostico
{
    public static partial class Collectors
    {
        private static void CollectStorage(DiagnosticReport r)
        {
            Dictionary<string, PhysicalDiskInfo> byDeviceId = new Dictionary<string, PhysicalDiskInfo>();

            // MSFT_PhysicalDisk (Windows 8/10/11)
            try
            {
                ManagementScope scope = new ManagementScope(@"\\.\root\Microsoft\Windows\Storage");
                scope.Connect();
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT DeviceId, FriendlyName, MediaType, BusType, HealthStatus, Size FROM MSFT_PhysicalDisk")))
                {
                    foreach (ManagementObject mo in s.Get())
                    {
                        PhysicalDiskInfo d = new PhysicalDiskInfo();
                        d.Name = SafeStr(mo["FriendlyName"]).Trim();
                        int mt = SafeInt(mo["MediaType"]);
                        d.MediaType = mt == 4 ? "SSD" : (mt == 3 ? "HDD" : (mt == 5 ? "SCM" : "Outro"));
                        int bt = SafeInt(mo["BusType"]);
                        d.BusType = MapBusType(bt);
                        int hs = SafeInt(mo["HealthStatus"]);
                        d.HealthStatus = hs == 0 ? "Saudavel" : (hs == 1 ? "Aviso" : (hs == 2 ? "Critico" : "Desconhecido"));
                        d.SizeGB = Math.Round(SafeDouble(mo["Size"]) / (1024.0 * 1024.0 * 1024.0), 1);
                        r.PhysicalDisks.Add(d);

                        string devId = SafeStr(mo["DeviceId"]);
                        if (!string.IsNullOrEmpty(devId) && !byDeviceId.ContainsKey(devId))
                        {
                            byDeviceId[devId] = d;
                        }
                    }
                }

                // Tentar SMART Reliability Counters (funciona melhor como Admin)
                try
                {
                    using (ManagementObjectSearcher s2 = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT DeviceId, Temperature, Wear, ReadErrorsTotal, PowerOnHours FROM MSFT_StorageReliabilityCounter")))
                    {
                        foreach (ManagementObject mo in s2.Get())
                        {
                            string devId = SafeStr(mo["DeviceId"]);
                            PhysicalDiskInfo target;
                            if (!string.IsNullOrEmpty(devId) && byDeviceId.TryGetValue(devId, out target))
                            {
                                string t = SafeStr(mo["Temperature"]);
                                if (!string.IsNullOrEmpty(t) && t != "0") target.SmartTempC = t + " C";
                                string w = SafeStr(mo["Wear"]);
                                if (!string.IsNullOrEmpty(w)) target.SmartWearPct = w + "%";
                                string re = SafeStr(mo["ReadErrorsTotal"]);
                                if (!string.IsNullOrEmpty(re)) target.SmartReadErrors = re;
                                string poh = SafeStr(mo["PowerOnHours"]);
                                if (!string.IsNullOrEmpty(poh) && poh != "0") target.SmartPowerOnHours = poh + "h";
                            }
                        }
                    }
                }
                catch { }

                // Identificar tipo de disco do volume C:
                try
                {
                    using (ManagementObjectSearcher s3 = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT DiskNumber, DriveLetter FROM MSFT_Partition WHERE DriveLetter = 'C'")))
                    {
                        foreach (ManagementObject mo in s3.Get())
                        {
                            string dn = SafeStr(mo["DiskNumber"]);
                            PhysicalDiskInfo sysDisk;
                            if (byDeviceId.TryGetValue(dn, out sysDisk))
                            {
                                r.SystemDriveMediaType = sysDisk.MediaType + " (" + sysDisk.BusType + ")";
                            }
                            break;
                        }
                    }
                }
                catch { }
            }
            catch
            {
                // Fallback Win32_DiskDrive
                try
                {
                    using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT Model, InterfaceType, Size, Status FROM Win32_DiskDrive"))
                    {
                        foreach (ManagementObject mo in s.Get())
                        {
                            PhysicalDiskInfo d = new PhysicalDiskInfo();
                            d.Name = SafeStr(mo["Model"]).Trim();
                            d.BusType = SafeStr(mo["InterfaceType"]).Trim();
                            d.MediaType = d.Name.IndexOf("SSD", StringComparison.OrdinalIgnoreCase) >= 0 || d.Name.IndexOf("NVMe", StringComparison.OrdinalIgnoreCase) >= 0 ? "SSD" : "Disco";
                            d.HealthStatus = SafeStr(mo["Status"]).Trim();
                            d.SizeGB = Math.Round(SafeDouble(mo["Size"]) / (1024.0 * 1024.0 * 1024.0), 1);
                            r.PhysicalDisks.Add(d);
                        }
                    }
                }
                catch { }
            }

            // Volumes
            try
            {
                foreach (DriveInfo di in DriveInfo.GetDrives())
                {
                    if (di.DriveType == DriveType.Fixed && di.IsReady)
                    {
                        VolumeInfo v = new VolumeInfo();
                        v.DriveLetter = di.Name.TrimEnd('\\');
                        v.Label = di.VolumeLabel;
                        v.FileSystem = di.DriveFormat;
                        v.TotalGB = Math.Round(di.TotalSize / (1024.0 * 1024.0 * 1024.0), 2);
                        v.FreeGB = Math.Round(di.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0), 2);
                        if (v.TotalGB > 0)
                        {
                            v.UsedPct = Math.Round(((v.TotalGB - v.FreeGB) / v.TotalGB) * 100.0, 1);
                        }
                        r.Volumes.Add(v);
                    }
                }
            }
            catch { }

            // Hibernacao
            try
            {
                FileInfo hib = new FileInfo(@"C:\hiberfil.sys");
                if (hib.Exists)
                {
                    r.HasHiberfil = true;
                    r.HiberfilGB = Math.Round(hib.Length / (1024.0 * 1024.0 * 1024.0), 2);
                }
            }
            catch { }

            // TRIM do SSD (DisableDeleteNotify: 0 ou ausente = Ativado, 1 = Desativado)
            int? trimOff = ReadRegInt(Microsoft.Win32.Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\FileSystem", "DisableDeleteNotify");
            r.SsdTrimState = (trimOff.HasValue && trimOff.Value == 1) ? "Desativado" : "Ativado";

            // Memoria Virtual (Pagefile)
            CollectPagefile(r);
        }

        private static void CollectPagefile(DiagnosticReport r)
        {
            try
            {
                double totalMB = 0;
                bool found = false;
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT AllocatedBaseSize FROM Win32_PageFileUsage"))
                {
                    foreach (ManagementObject mo in s.Get())
                    {
                        totalMB += SafeDouble(mo["AllocatedBaseSize"]);
                        found = true;
                    }
                }
                if (found)
                {
                    r.PagefileTotalGB = Math.Round(totalMB / 1024.0, 2);
                    return;
                }
            }
            catch { }

            try
            {
                FileInfo pf = new FileInfo(@"C:\pagefile.sys");
                if (pf.Exists)
                {
                    r.PagefileTotalGB = Math.Round(pf.Length / (1024.0 * 1024.0 * 1024.0), 2);
                    return;
                }
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management"))
                {
                    if (k != null)
                    {
                        string[] vals = k.GetValue("PagingFiles") as string[];
                        if (vals == null || vals.Length == 0 || (vals.Length == 1 && string.IsNullOrWhiteSpace(vals[0])))
                        {
                            r.PagefileTotalGB = 0;
                        }
                    }
                }
            }
            catch { }
        }

        private static void CollectCleanupOpportunities(DiagnosticReport r)
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var targets = new List<Tuple<string, string, bool>>
            {
                Tuple.Create("Temporários do Usuário (%TEMP%)", Path.GetTempPath(), true),
                Tuple.Create("Temporários do Windows", @"C:\Windows\Temp", true),
                Tuple.Create("Relatórios de Falha (CrashDumps)", Path.Combine(localApp, "CrashDumps"), true),
                Tuple.Create("Cache Windows Update", @"C:\Windows\SoftwareDistribution\Download", true),
                Tuple.Create("Cache de Shaders NVIDIA (DXCache)", Path.Combine(localApp, @"NVIDIA\DXCache"), false),
                Tuple.Create("Cache de Shaders AMD (DxCache)", Path.Combine(localApp, @"AMD\DxCache"), false),
                Tuple.Create("Instalador Antigo C:\\AMD", @"C:\AMD", true),
                Tuple.Create("Instalador Antigo C:\\NVIDIA", @"C:\NVIDIA", true),
                Tuple.Create("Backup Windows.old", @"C:\Windows.old", false)
            };

            double safeTotal = 0;
            foreach (var t in targets)
            {
                if (Directory.Exists(t.Item2))
                {
                    double mb = MeasureDirectoryMB(t.Item2, 20000);
                    if (mb >= 1.0)
                    {
                        r.CleanupTargets.Add(new CleanupTargetInfo
                        {
                            Label = t.Item1,
                            Path = t.Item2,
                            SizeMB = mb,
                            SafeAutoNote = t.Item3
                        });
                        if (t.Item3) safeTotal += mb;
                    }
                }
            }
            r.TotalSafeCleanupMB = Math.Round(safeTotal, 1);
        }

        private static double MeasureDirectoryMB(string path, int maxFiles)
        {
            long totalBytes = 0;
            int counted = 0;
            Stack<string> dirs = new Stack<string>();
            dirs.Push(path);
            while (dirs.Count > 0 && counted < maxFiles)
            {
                string current = dirs.Pop();
                try
                {
                    foreach (string f in Directory.GetFiles(current))
                    {
                        try { totalBytes += new FileInfo(f).Length; } catch { }
                        counted++;
                        if (counted >= maxFiles) break;
                    }
                    foreach (string sub in Directory.GetDirectories(current))
                    {
                        dirs.Push(sub);
                    }
                }
                catch { }
            }
            return Math.Round(totalBytes / (1024.0 * 1024.0), 1);
        }

        private static string MapBusType(int bt)
        {
            switch (bt)
            {
                case 3: return "ATA";
                case 7: return "USB";
                case 11: return "SATA";
                case 17: return "NVMe";
                default: return "Bus(" + bt + ")";
            }
        }
    }
}
