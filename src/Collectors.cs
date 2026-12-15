using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Net.NetworkInformation;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace PRDTech.Diagnostico
{
    public static class Collectors
    {
        public static bool IsRunningAsAdmin()
        {
            try
            {
                using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                {
                    WindowsPrincipal principal = new WindowsPrincipal(id);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        public static DiagnosticReport RunAll(Action<int, string> onProgress)
        {
            DiagnosticReport r = new DiagnosticReport();
            r.CollectedAt = DateTime.Now;
            r.ComputerName = Environment.MachineName;
            r.UserName = Environment.UserName;
            r.IsAdmin = IsRunningAsAdmin();

            ReportProgress(onProgress, 8, "Coletando informações do sistema operacional e bateria...");
            CollectOsAndContext(r);

            ReportProgress(onProgress, 20, "Identificando placa-mãe, CPU, memória RAM e GPU...");
            CollectHardware(r);

            ReportProgress(onProgress, 36, "Verificando discos físicos, SMART e espaço livre...");
            CollectStorage(r);

            ReportProgress(onProgress, 50, "Analisando configurações do Windows, energia e jogos...");
            CollectSettings(r);

            ReportProgress(onProgress, 64, "Verificando processos ativos, inicialização e conflitos...");
            CollectProcessesStartupAndHooks(r);

            ReportProgress(onProgress, 74, "Medindo arquivos temporários e caches (somente leitura)...");
            CollectCleanupOpportunities(r);

            ReportProgress(onProgress, 84, "Lendo logs do Windows (BSOD, WHEA, drivers, antivírus e updates)...");
            CollectHealthAndLogs(r);
            CollectSecurityAndUpdates(r);

            ReportProgress(onProgress, 94, "Verificando adaptadores de rede e DNS...");
            CollectNetwork(r);

            ReportProgress(onProgress, 98, "Calculando diagnóstico e semáforo PRD Tech...");
            Analyzer.Analyze(r);

            ReportProgress(onProgress, 100, "Diagnóstico concluído com sucesso!");
            return r;
        }

        private static void ReportProgress(Action<int, string> onProgress, int pct, string msg)
        {
            if (onProgress != null)
            {
                try { onProgress(pct, msg); } catch { }
            }
        }

        private static void CollectOsAndContext(DiagnosticReport r)
        {
            try
            {
                r.OsDisplayVersion = ReadRegString(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "DisplayVersion", "");
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT Caption, BuildNumber, OSArchitecture, LastBootUpTime, TotalVisibleMemorySize, FreePhysicalMemory FROM Win32_OperatingSystem"))
                {
                    foreach (ManagementObject mo in s.Get())
                    {
                        r.OsCaption = SafeStr(mo["Caption"]).Trim();
                        r.OsBuild = SafeStr(mo["BuildNumber"]);
                        r.OsArch = SafeStr(mo["OSArchitecture"]);

                        string bootRaw = SafeStr(mo["LastBootUpTime"]);
                        if (!string.IsNullOrEmpty(bootRaw))
                        {
                            DateTime bootDt = ManagementDateTimeConverter.ToDateTime(bootRaw);
                            TimeSpan up = DateTime.Now - bootDt;
                            r.UptimeHours = Math.Round(up.TotalHours, 1);
                            r.UptimeFormatted = string.Format("{0}d {1}h {2}m", (int)up.TotalDays, up.Hours, up.Minutes);
                        }

                        double totalKB = SafeDouble(mo["TotalVisibleMemorySize"]);
                        double freeKB = SafeDouble(mo["FreePhysicalMemory"]);
                        r.RamTotalGB = Math.Round(totalKB / (1024.0 * 1024.0), 2);
                        r.RamFreeGB = Math.Round(freeKB / (1024.0 * 1024.0), 2);
                        r.RamUsedGB = Math.Round(r.RamTotalGB - r.RamFreeGB, 2);
                        if (r.RamTotalGB > 0)
                        {
                            r.RamUsedPct = Math.Round((r.RamUsedGB / r.RamTotalGB) * 100.0, 1);
                        }
                        break;
                    }
                }
            }
            catch { }

            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT Name, EstimatedChargeRemaining, BatteryStatus FROM Win32_Battery"))
                {
                    foreach (ManagementObject mo in s.Get())
                    {
                        r.IsLaptop = true;
                        r.BatterySummary = string.Format("{0} ({1}%)", SafeStr(mo["Name"]).Trim(), SafeStr(mo["EstimatedChargeRemaining"]));
                        break;
                    }
                }
            }
            catch { }

            // Saude real da bateria de notebooks (Design vs Full Charge Capacity em root\wmi)
            if (r.IsLaptop)
            {
                try
                {
                    ManagementScope wmiScope = new ManagementScope(@"\\.\root\wmi");
                    wmiScope.Connect();
                    using (ManagementObjectSearcher s1 = new ManagementObjectSearcher(wmiScope, new ObjectQuery("SELECT DesignedCapacity FROM BatteryStaticData")))
                    {
                        foreach (ManagementObject mo in s1.Get())
                        {
                            int dc = SafeInt(mo["DesignedCapacity"]);
                            if (dc > 0) { r.BatteryDesignMWh = dc; break; }
                        }
                    }
                    using (ManagementObjectSearcher s2 = new ManagementObjectSearcher(wmiScope, new ObjectQuery("SELECT FullChargedCapacity FROM BatteryFullChargedCapacity")))
                    {
                        foreach (ManagementObject mo in s2.Get())
                        {
                            int fc = SafeInt(mo["FullChargedCapacity"]);
                            if (fc > 0) { r.BatteryFullChargeMWh = fc; break; }
                        }
                    }
                    using (ManagementObjectSearcher s3 = new ManagementObjectSearcher(wmiScope, new ObjectQuery("SELECT CycleCount FROM BatteryCycleCount")))
                    {
                        foreach (ManagementObject mo in s3.Get())
                        {
                            int cc = SafeInt(mo["CycleCount"]);
                            if (cc > 0) { r.BatteryCycleCount = cc; break; }
                        }
                    }
                    if (r.BatteryDesignMWh > 0 && r.BatteryFullChargeMWh > 0)
                    {
                        double pct = Math.Round(((double)r.BatteryFullChargeMWh / (double)r.BatteryDesignMWh) * 100.0, 1);
                        if (pct > 100.0) pct = 100.0;
                        r.BatteryHealthPct = pct;
                    }
                }
                catch { }
            }
        }

        private static void CollectHardware(DiagnosticReport r)
        {
            // Placa-mae e BIOS
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT Manufacturer, Product FROM Win32_BaseBoard"))
                {
                    foreach (ManagementObject mo in s.Get())
                    {
                        r.Motherboard = (SafeStr(mo["Manufacturer"]).Trim() + " " + SafeStr(mo["Product"]).Trim()).Trim();
                        break;
                    }
                }
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT SMBIOSBIOSVersion, ReleaseDate FROM Win32_BIOS"))
                {
                    foreach (ManagementObject mo in s.Get())
                    {
                        r.BiosVersion = SafeStr(mo["SMBIOSBIOSVersion"]).Trim();
                        string rd = SafeStr(mo["ReleaseDate"]);
                        if (!string.IsNullOrEmpty(rd) && rd.Length >= 8)
                        {
                            try { r.BiosDate = ManagementDateTimeConverter.ToDateTime(rd).ToString("dd/MM/yyyy"); }
                            catch { r.BiosDate = rd.Substring(0, 8); }
                        }
                        break;
                    }
                }
            }
            catch { }

            // CPU
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT Name, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed, LoadPercentage, VirtualizationFirmwareEnabled FROM Win32_Processor"))
                {
                    foreach (ManagementObject mo in s.Get())
                    {
                        r.CpuName = SafeStr(mo["Name"]).Trim();
                        r.CpuCores = SafeInt(mo["NumberOfCores"]);
                        r.CpuThreads = SafeInt(mo["NumberOfLogicalProcessors"]);
                        r.CpuMaxClockMHz = SafeInt(mo["MaxClockSpeed"]);
                        r.CpuLoadPct = SafeInt(mo["LoadPercentage"]);
                        r.VirtualizationEnabled = SafeBool(mo["VirtualizationFirmwareEnabled"]);
                        break;
                    }
                }
            }
            catch { }

            // Fallback de CPU via Registro caso WMI falhe em PC corrompido
            if (string.IsNullOrEmpty(r.CpuName))
            {
                r.CpuName = ReadRegString(Registry.LocalMachine, @"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", "").Trim();
                r.CpuThreads = Environment.ProcessorCount;
                int? mhz = ReadRegInt(Registry.LocalMachine, @"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "~MHz");
                if (mhz.HasValue) r.CpuMaxClockMHz = mhz.Value;
            }
            if (string.IsNullOrEmpty(r.OsCaption))
            {
                r.OsCaption = ReadRegString(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "ProductName", "Windows");
                r.OsBuild = ReadRegString(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber", "");
                r.OsArch = Environment.Is64BitOperatingSystem ? "64 bits" : "32 bits";
            }

            // Pentes de RAM
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT DeviceLocator, Capacity, ConfiguredClockSpeed, Speed, Manufacturer FROM Win32_PhysicalMemory"))
                {
                    foreach (ManagementObject mo in s.Get())
                    {
                        RamStickInfo st = new RamStickInfo();
                        st.Slot = SafeStr(mo["DeviceLocator"]).Trim();
                        st.CapacityGB = Math.Round(SafeDouble(mo["Capacity"]) / (1024.0 * 1024.0 * 1024.0), 1);
                        st.ConfiguredClockMHz = SafeInt(mo["ConfiguredClockSpeed"]);
                        st.SpeedMHz = SafeInt(mo["Speed"]);
                        st.Manufacturer = SafeStr(mo["Manufacturer"]).Trim();
                        r.RamSticks.Add(st);
                    }
                }
            }
            catch { }

            // GPUs
            string nvTemp = "", nvVramUsed = "", nvVramTotal = "";
            TryQueryNvidiaSmi(out nvTemp, out nvVramUsed, out nvVramTotal);

            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT Name, DriverVersion, DriverDate, CurrentHorizontalResolution, CurrentVerticalResolution, CurrentRefreshRate, Status FROM Win32_VideoController"))
                {
                    foreach (ManagementObject mo in s.Get())
                    {
                        GpuInfo g = new GpuInfo();
                        g.Name = SafeStr(mo["Name"]).Trim();
                        g.DriverVersion = SafeStr(mo["DriverVersion"]).Trim();
                        g.Width = SafeInt(mo["CurrentHorizontalResolution"]);
                        g.Height = SafeInt(mo["CurrentVerticalResolution"]);
                        g.RefreshRateHz = SafeInt(mo["CurrentRefreshRate"]);
                        g.Status = SafeStr(mo["Status"]).Trim();

                        string dd = SafeStr(mo["DriverDate"]);
                        if (!string.IsNullOrEmpty(dd))
                        {
                            try
                            {
                                DateTime dt = ManagementDateTimeConverter.ToDateTime(dd);
                                g.DriverDate = dt.ToString("dd/MM/yyyy");
                                g.DriverAgeMonths = (int)((DateTime.Now - dt).TotalDays / 30.0);
                            }
                            catch { g.DriverDate = dd; }
                        }

                        if (g.Name.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0 && !string.IsNullOrEmpty(nvVramTotal))
                        {
                            g.NvidiaTempC = nvTemp;
                            g.NvidiaVramUsedMB = nvVramUsed;
                            g.NvidiaVramTotalMB = nvVramTotal;
                        }
                        r.Gpus.Add(g);
                    }
                }
            }
            catch { }
        }

        private static void TryQueryNvidiaSmi(out string tempC, out string usedMB, out string totalMB)
        {
            tempC = ""; usedMB = ""; totalMB = "";
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "nvidia-smi";
                psi.Arguments = "--query-gpu=temperature.gpu,memory.used,memory.total --format=csv,noheader,nounits";
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.CreateNoWindow = true;
                using (Process p = Process.Start(psi))
                {
                    if (p != null && p.WaitForExit(3000))
                    {
                        string line = p.StandardOutput.ReadLine();
                        if (!string.IsNullOrEmpty(line))
                        {
                            string[] parts = line.Split(',');
                            if (parts.Length >= 3)
                            {
                                tempC = parts[0].Trim();
                                usedMB = parts[1].Trim();
                                totalMB = parts[2].Trim();
                            }
                        }
                    }
                }
            }
            catch { }
        }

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
        }

        private static void CollectSettings(DiagnosticReport r)
        {
            // Plano de energia ativo via powercfg /getactivescheme
            r.ActivePowerPlan = "Desconhecido";
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("powercfg", "/getactivescheme");
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.StandardOutputEncoding = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage);
                psi.CreateNoWindow = true;
                using (Process p = Process.Start(psi))
                {
                    if (p != null && p.WaitForExit(3000))
                    {
                        string outText = p.StandardOutput.ReadToEnd();
                        Match m = Regex.Match(outText, @"\(([^)]+)\)");
                        if (m.Success) r.ActivePowerPlan = m.Groups[1].Value.Trim();
                    }
                }
            }
            catch { }

            int? gm = ReadRegInt(Registry.CurrentUser, @"Software\Microsoft\GameBar", "AutoGameModeEnabled");
            r.GameModeState = gm.HasValue ? (gm.Value == 1 ? "Ativado" : "Desativado") : "Padrão do Windows";

            int? gdvr = ReadRegInt(Registry.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled");
            int? gdvrPol = ReadRegInt(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR");
            if ((gdvrPol.HasValue && gdvrPol.Value == 0) || (gdvr.HasValue && gdvr.Value == 0))
                r.GameDvrState = "Desativado";
            else
                r.GameDvrState = "Ativado";

            int? hags = ReadRegInt(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode");
            r.HagsState = hags.HasValue ? (hags.Value == 2 ? "Ativado" : "Desativado") : "Padrão";

            int? edgeBg1 = ReadRegInt(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Edge", "BackgroundModeEnabled");
            int? edgeBg2 = ReadRegInt(Registry.CurrentUser, @"Software\Policies\Microsoft\Edge", "BackgroundModeEnabled");
            bool edgeBlocked = (edgeBg1.HasValue && edgeBg1.Value == 0) || (edgeBg2.HasValue && edgeBg2.Value == 0);
            r.EdgeBackgroundState = edgeBlocked ? "Desativado (Otimizado)" : "Ativado (Padrão)";

            string ms = ReadRegString(Registry.CurrentUser, @"Control Panel\Mouse", "MouseSpeed", "1");
            r.MouseAccelState = ms == "0" ? "Desativada (Precisão 1:1)" : "Ativada";

            int? ss = ReadRegInt(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy", "01");
            r.StorageSenseState = (ss.HasValue && ss.Value == 1) ? "Ativado" : "Desativado";

            int? tr = ReadRegInt(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency");
            r.TransparencyState = (tr.HasValue && tr.Value == 0) ? "Desativada" : "Ativada";

            // DiagTrack
            r.TelemetryServiceState = "Desconhecido";
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT StartMode, State FROM Win32_Service WHERE Name = 'DiagTrack'"))
                {
                    foreach (ManagementObject mo in s.Get())
                    {
                        r.TelemetryServiceState = string.Format("{0} ({1})", SafeStr(mo["State"]), SafeStr(mo["StartMode"]));
                        break;
                    }
                }
            }
            catch { }

            // VBS/HVCI
            r.VbsStatus = "Desativado";
            try
            {
                ManagementScope dgScope = new ManagementScope(@"\\.\root\Microsoft\Windows\DeviceGuard");
                dgScope.Connect();
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(dgScope, new ObjectQuery("SELECT VirtualizationBasedSecurityStatus FROM Win32_DeviceGuard")))
                {
                    foreach (ManagementObject mo in s.Get())
                    {
                        int st = SafeInt(mo["VirtualizationBasedSecurityStatus"]);
                        r.VbsStatus = st == 2 ? "Ativo (Rodando)" : (st == 1 ? "Configurado" : "Desativado");
                        break;
                    }
                }
            }
            catch { }
        }

        private static void CollectProcessesStartupAndHooks(DiagnosticReport r)
        {
            Process[] procs = new Process[0];
            try { procs = Process.GetProcesses(); } catch { }
            r.TotalProcessCount = procs.Length;

            Dictionary<string, ProcessRamInfo> grouped = new Dictionary<string, ProcessRamInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (Process p in procs)
            {
                try
                {
                    string name = p.ProcessName;
                    double mb = p.WorkingSet64 / (1024.0 * 1024.0);
                    ProcessRamInfo item;
                    if (!grouped.TryGetValue(name, out item))
                    {
                        item = new ProcessRamInfo { Name = name, Count = 0, RamMB = 0 };
                        grouped[name] = item;
                    }
                    item.Count++;
                    item.RamMB += mb;
                }
                catch { }
                finally { try { p.Dispose(); } catch { } }
            }

            foreach (ProcessRamInfo item in grouped.Values)
            {
                item.RamMB = Math.Round(item.RamMB, 1);
            }
            r.TopProcessesByRam = grouped.Values.OrderByDescending(x => x.RamMB).Take(12).ToList();

            // Detector de hooks/overlays conhecidos
            var hookPatterns = new Dictionary<string, string>
            {
                { "DisplayFusion (Hooks de janela)", "DisplayFusion" },
                { "TaskBarHero", "TaskBarHero" },
                { "Wallpaper Engine", "wallpaper32|wallpaper64" },
                { "MSI Afterburner / RTSS", "MSIAfterburner|RTSS" },
                { "Overwolf / Outplayed", "Overwolf" },
                { "Apps RGB / Placa-Mãe", "Armoury|Aura|LightningService|GCC|iCUE|NZXT|SignalRgb|Razer|LGHUB" },
                { "Microsoft Edge em 2º plano", "^msedge$" },
                { "Vincular ao Celular (Phone Link)", "PhoneExperienceHost|CrossDevice" }
            };

            foreach (KeyValuePair<string, string> kv in hookPatterns)
            {
                List<ProcessRamInfo> matches = grouped.Values.Where(p => Regex.IsMatch(p.Name, kv.Value, RegexOptions.IgnoreCase)).ToList();
                if (matches.Count > 0)
                {
                    HookAppInfo hi = new HookAppInfo();
                    hi.Category = kv.Key;
                    hi.Processes = string.Join(", ", matches.Select(m => m.Name).ToArray());
                    hi.RamMB = Math.Round(matches.Sum(m => m.RamMB), 1);
                    r.DetectedHooks.Add(hi);
                }
            }

            // Startup items + StartupApproved
            Dictionary<string, bool> approvedUser = ReadStartupApproved(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run");
            Dictionary<string, bool> approvedMachine = ReadStartupApproved(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run");

            ReadRunKey(r.StartupItems, Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Run", "Usuário (HKCU)", approvedUser);
            ReadRunKey(r.StartupItems, Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "Sistema (HKLM)", approvedMachine);
            ReadStartupFolder(r.StartupItems, Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Pasta Startup (Usuário)");
            ReadStartupFolder(r.StartupItems, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), "Pasta Startup (Global)");
        }

        private static Dictionary<string, bool> ReadStartupApproved(RegistryKey root, string subKey)
        {
            Dictionary<string, bool> map = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (RegistryKey k = root.OpenSubKey(subKey))
                {
                    if (k != null)
                    {
                        foreach (string name in k.GetValueNames())
                        {
                            byte[] bytes = k.GetValue(name) as byte[];
                            if (bytes != null && bytes.Length > 0)
                            {
                                bool enabled = (bytes[0] == 2 || bytes[0] == 6);
                                map[name] = enabled;
                            }
                        }
                    }
                }
            }
            catch { }
            return map;
        }

        private static void ReadRunKey(List<StartupItemInfo> list, RegistryKey root, string subKey, string source, Dictionary<string, bool> approved)
        {
            try
            {
                using (RegistryKey k = root.OpenSubKey(subKey))
                {
                    if (k != null)
                    {
                        foreach (string name in k.GetValueNames())
                        {
                            bool enabled = true;
                            if (approved.ContainsKey(name)) enabled = approved[name];
                            list.Add(new StartupItemInfo
                            {
                                Source = source,
                                Name = name,
                                Command = SafeStr(k.GetValue(name)),
                                Enabled = enabled
                            });
                        }
                    }
                }
            }
            catch { }
        }

        private static void ReadStartupFolder(List<StartupItemInfo> list, string folder, string source)
        {
            try
            {
                if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
                {
                    foreach (string file in Directory.GetFiles(folder))
                    {
                        string fn = Path.GetFileName(file);
                        if (string.Equals(fn, "desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                        list.Add(new StartupItemInfo { Source = source, Name = fn, Command = file, Enabled = true });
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

        private static void CollectHealthAndLogs(DiagnosticReport r)
        {
            // Dispositivos com erro
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT Name, ConfigManagerErrorCode, DeviceID FROM Win32_PnPEntity WHERE ConfigManagerErrorCode <> 0"))
                {
                    foreach (ManagementObject mo in s.Get())
                    {
                        r.DeviceErrors.Add(new DeviceErrorInfo
                        {
                            Name = SafeStr(mo["Name"]).Trim(),
                            ErrorCode = SafeInt(mo["ConfigManagerErrorCode"]),
                            DeviceId = SafeStr(mo["DeviceID"]).Trim()
                        });
                    }
                }
            }
            catch { }

            // Minidumps
            try
            {
                string md = @"C:\Windows\Minidump";
                if (Directory.Exists(md))
                {
                    FileInfo[] dmps = new DirectoryInfo(md).GetFiles("*.dmp").OrderByDescending(f => f.LastWriteTime).ToArray();
                    r.MinidumpCount = dmps.Length;
                    if (dmps.Length > 0)
                    {
                        r.LatestMinidump = string.Format("{0} ({1})", dmps[0].Name, dmps[0].LastWriteTime.ToString("dd/MM/yyyy HH:mm"));
                    }
                }
            }
            catch { }

            // Event Viewer (System, ultimos 30 dias)
            DateTime cutoff = DateTime.Now.AddDays(-30);
            try
            {
                using (EventLog log = new EventLog("System"))
                {
                    r.EventLogAccessible = true;
                    EventLogEntryCollection entries = log.Entries;
                    int checkedCount = 0;
                    for (int i = entries.Count - 1; i >= 0 && checkedCount < 4000; i--)
                    {
                        EventLogEntry e = entries[i];
                        checkedCount++;
                        if (e.TimeGenerated < cutoff) break;

                        string src = e.Source ?? "";
                        int eid = (int)(e.InstanceId & 0xFFFF);

                        if ((src.IndexOf("WER-SystemErrorReporting", StringComparison.OrdinalIgnoreCase) >= 0 || src.IndexOf("BugCheck", StringComparison.OrdinalIgnoreCase) >= 0) && eid == 1001)
                        {
                            r.BsodCount30d++;
                            AddCriticalEvent(r, e, src, eid);
                        }
                        else if (src.IndexOf("WHEA-Logger", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            r.WheaCount30d++;
                            AddCriticalEvent(r, e, src, eid);
                        }
                        else if ((src.IndexOf("Kernel-Power", StringComparison.OrdinalIgnoreCase) >= 0 && eid == 41) || (src.Equals("EventLog", StringComparison.OrdinalIgnoreCase) && eid == 6008))
                        {
                            r.UnexpectedShutdownCount30d++;
                            AddCriticalEvent(r, e, src, eid);
                        }
                        else if ((src.IndexOf("nvlddmkm", StringComparison.OrdinalIgnoreCase) >= 0 || src.IndexOf("amdkmdag", StringComparison.OrdinalIgnoreCase) >= 0 || src.Equals("Display", StringComparison.OrdinalIgnoreCase)) && (e.EntryType == EventLogEntryType.Error || e.EntryType == EventLogEntryType.Warning))
                        {
                            r.GpuTdrCount30d++;
                            AddCriticalEvent(r, e, src, eid);
                        }
                        else if ((src.Equals("disk", StringComparison.OrdinalIgnoreCase) || src.Equals("ntfs", StringComparison.OrdinalIgnoreCase) || src.Equals("stornvme", StringComparison.OrdinalIgnoreCase)) && e.EntryType == EventLogEntryType.Error)
                        {
                            r.DiskErrorCount30d++;
                            AddCriticalEvent(r, e, src, eid);
                        }
                    }
                    r.EventLogNote = "Leitura concluída (últimos 30 dias).";
                }
            }
            catch (Exception ex)
            {
                r.EventLogAccessible = false;
                r.EventLogNote = "Acesso restrito sem elevação Admin (" + ex.Message + ").";
            }
        }

        private static void AddCriticalEvent(DiagnosticReport r, EventLogEntry e, string src, int eid)
        {
            if (r.RecentCriticalEvents.Count >= 12) return;
            string msg = (e.Message ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
            if (msg.Length > 180) msg = msg.Substring(0, 180) + "...";
            r.RecentCriticalEvents.Add(new EventIssueInfo
            {
                Time = e.TimeGenerated.ToString("dd/MM/yyyy HH:mm"),
                Source = src,
                EventId = eid,
                Message = msg
            });
        }

        private static void CollectSecurityAndUpdates(DiagnosticReport r)
        {
            // Antivirus via SecurityCenter2
            r.AntivirusName = "Não identificado";
            r.AntivirusActive = false;
            try
            {
                ManagementScope scScope = new ManagementScope(@"\\.\root\SecurityCenter2");
                scScope.Connect();
                List<string> activeNames = new List<string>();
                List<string> allNames = new List<string>();
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(scScope, new ObjectQuery("SELECT displayName, productState FROM AntiVirusProduct")))
                {
                    foreach (ManagementObject mo in s.Get())
                    {
                        string name = SafeStr(mo["displayName"]).Trim();
                        int state = SafeInt(mo["productState"]);
                        if (string.IsNullOrEmpty(name)) continue;
                        allNames.Add(name);
                        // Byte 1 (0x1000..0xFF00): 0x10 ou 0x11 indica protecao em tempo real ativa
                        int scannerState = (state >> 12) & 0xF;
                        if (scannerState == 1)
                        {
                            activeNames.Add(name);
                        }
                    }
                }
                if (activeNames.Count > 0)
                {
                    r.AntivirusActive = true;
                    r.AntivirusName = string.Join(", ", activeNames.Distinct().ToArray());
                }
                else if (allNames.Count > 0)
                {
                    r.AntivirusName = string.Join(", ", allNames.Distinct().ToArray()) + " (inativo)";
                }
            }
            catch { }

            // Ultimo Windows Update (HotFix)
            try
            {
                DateTime latest = DateTime.MinValue;
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT InstalledOn FROM Win32_QuickFixEngineering"))
                {
                    foreach (ManagementObject mo in s.Get())
                    {
                        string raw = SafeStr(mo["InstalledOn"]).Trim();
                        DateTime dt;
                        if (!string.IsNullOrEmpty(raw) && DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
                        {
                            if (dt > latest && dt <= DateTime.Now.AddDays(2)) latest = dt;
                        }
                        else if (!string.IsNullOrEmpty(raw) && DateTime.TryParse(raw, out dt))
                        {
                            if (dt > latest && dt <= DateTime.Now.AddDays(2)) latest = dt;
                        }
                    }
                }
                if (latest > DateTime.MinValue)
                {
                    r.LastWindowsUpdateDate = latest.ToString("dd/MM/yyyy");
                    r.DaysSinceLastUpdate = (int)Math.Max(0, (DateTime.Now - latest).TotalDays);
                }
            }
            catch { }
        }

        private static void CollectNetwork(DiagnosticReport r)
        {
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus == OperationalStatus.Up &&
                        ni.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                        ni.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                    {
                        IPInterfaceProperties props = ni.GetIPProperties();
                        List<string> dns = new List<string>();
                        foreach (var addr in props.DnsAddresses)
                        {
                            if (addr.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                            {
                                dns.Add(addr.ToString());
                            }
                        }
                        r.NetworkAdapters.Add(new NetworkAdapterInfo
                        {
                            Name = ni.Name,
                            Description = ni.Description,
                            SpeedMbps = Math.Round(ni.Speed / 1000000.0, 0),
                            DnsServers = dns.Count > 0 ? string.Join(", ", dns.ToArray()) : "Automatico"
                        });
                    }
                }
            }
            catch { }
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

        private static string ReadRegString(RegistryKey root, string subKey, string name, string defVal)
        {
            try
            {
                using (RegistryKey k = root.OpenSubKey(subKey))
                {
                    if (k != null)
                    {
                        object v = k.GetValue(name);
                        if (v != null) return v.ToString();
                    }
                }
            }
            catch { }
            return defVal;
        }

        private static int? ReadRegInt(RegistryKey root, string subKey, string name)
        {
            try
            {
                using (RegistryKey k = root.OpenSubKey(subKey))
                {
                    if (k != null)
                    {
                        object v = k.GetValue(name);
                        if (v != null) return Convert.ToInt32(v);
                    }
                }
            }
            catch { }
            return null;
        }

        private static string SafeStr(object o) { return o == null ? "" : o.ToString(); }
        private static int SafeInt(object o)
        {
            if (o == null) return 0;
            try { return Convert.ToInt32(o); } catch { return 0; }
        }
        private static double SafeDouble(object o)
        {
            if (o == null) return 0;
            try { return Convert.ToDouble(o); } catch { return 0; }
        }
        private static bool SafeBool(object o)
        {
            if (o == null) return false;
            try { return Convert.ToBoolean(o); } catch { return false; }
        }
    }
}
