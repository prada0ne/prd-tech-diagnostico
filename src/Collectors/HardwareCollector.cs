using System;
using System.Diagnostics;
using System.Management;
using Microsoft.Win32;

namespace PRDTech.Diagnostico
{
    public static partial class Collectors
    {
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

            // Fallback de CPU e SO via Registro caso WMI falhe em PC corrompido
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
    }
}
