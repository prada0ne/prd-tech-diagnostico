using System;
using System.Diagnostics;
using System.Management;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace PRDTech.Diagnostico
{
    public static partial class Collectors
    {
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern uint GetFirmwareEnvironmentVariable(string lpName, string lpGuid, IntPtr pBuffer, uint nSize);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplaySettings(string lpszDeviceName, int iModeNum, ref DEVMODE lpDevMode);

        private const int ENUM_CURRENT_SETTINGS = -1;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmDeviceName;
            public ushort dmSpecVersion;
            public ushort dmDriverVersion;
            public ushort dmSize;
            public ushort dmDriverExtra;
            public uint dmFields;
            public int dmPositionX;
            public int dmPositionY;
            public uint dmDisplayOrientation;
            public uint dmDisplayFixedOutput;
            public short dmColor;
            public short dmDuplex;
            public short dmYResolution;
            public short dmTTOption;
            public short dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmFormName;
            public ushort dmLogPixels;
            public uint dmBitsPerPel;
            public uint dmPelsWidth;
            public uint dmPelsHeight;
            public uint dmDisplayFlags;
            public uint dmDisplayFrequency;
            public uint dmICMMethod;
            public uint dmICMIntent;
            public uint dmMediaType;
            public uint dmDitherType;
            public uint dmReserved1;
            public uint dmReserved2;
            public uint dmPanningWidth;
            public uint dmPanningHeight;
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
                            try
                            {
                                DateTime biosDt = ManagementDateTimeConverter.ToDateTime(rd);
                                r.BiosDate = biosDt.ToString("dd/MM/yyyy");
                                r.BiosAgeYears = (int)Math.Max(0, Math.Floor((DateTime.Now - biosDt).TotalDays / 365.25));
                            }
                            catch { r.BiosDate = rd.Substring(0, 8); }
                        }
                        break;
                    }
                }
            }
            catch { }

            // Firmware (UEFI, Secure Boot, TPM) e Monitor (Hz real suportado)
            CollectFirmwareStatus(r);
            CollectMonitorRefreshRates(r);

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

            // Pentes de RAM (+ geracao DDR via SMBIOSMemoryType)
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT DeviceLocator, Capacity, ConfiguredClockSpeed, Speed, Manufacturer, SMBIOSMemoryType FROM Win32_PhysicalMemory"))
                {
                    foreach (ManagementObject mo in s.Get())
                    {
                        RamStickInfo st = new RamStickInfo();
                        st.Slot = SafeStr(mo["DeviceLocator"]).Trim();
                        st.CapacityGB = Math.Round(SafeDouble(mo["Capacity"]) / (1024.0 * 1024.0 * 1024.0), 1);
                        st.ConfiguredClockMHz = SafeInt(mo["ConfiguredClockSpeed"]);
                        st.SpeedMHz = SafeInt(mo["Speed"]);
                        st.Manufacturer = SafeStr(mo["Manufacturer"]).Trim();
                        st.DdrGeneration = MapDdrType(SafeInt(mo["SMBIOSMemoryType"]));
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

            if (r.Gpus.Count > 0)
            {
                bool allBasic = true;
                foreach (GpuInfo g in r.Gpus)
                {
                    if (g.Name.IndexOf("Basic Display", StringComparison.OrdinalIgnoreCase) < 0 &&
                        g.Name.IndexOf("Vídeo Básico", StringComparison.OrdinalIgnoreCase) < 0 &&
                        g.Name.IndexOf("Video Basico", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        allBasic = false;
                        break;
                    }
                }
                r.HasBasicDisplayAdapter = allBasic;
            }
        }

        private static void CollectFirmwareStatus(DiagnosticReport r)
        {
            // Modo UEFI vs Legacy
            try
            {
                GetFirmwareEnvironmentVariable("", "{00000000-0000-0000-0000-000000000000}", IntPtr.Zero, 0);
                int err = Marshal.GetLastWin32Error();
                r.BootMode = (err == 1) ? "Legacy (BIOS)" : "UEFI";
            }
            catch
            {
                r.BootMode = "Desconhecido";
            }

            // Secure Boot
            int? sb = ReadRegInt(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\SecureBoot\State", "UEFISecureBootEnabled");
            if (sb.HasValue)
            {
                r.SecureBootState = sb.Value == 1 ? "Ativado" : "Desativado";
                if (r.BootMode == "Desconhecido") r.BootMode = "UEFI";
            }
            else if (r.BootMode == "Legacy (BIOS)")
            {
                r.SecureBootState = "Indisponível (Legacy)";
            }
            else
            {
                r.SecureBootState = "Desativado / Indisponível";
            }

            // TPM 2.0 (requer Admin no namespace Security\MicrosoftTpm)
            r.TpmState = "Requer Admin / Não verificado";
            try
            {
                ManagementScope tpmScope = new ManagementScope(@"\\.\root\CIMV2\Security\MicrosoftTpm");
                tpmScope.Connect();
                bool found = false;
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(tpmScope, new ObjectQuery("SELECT SpecVersion, IsEnabled_InitialValue, IsActivated_InitialValue FROM Win32_Tpm")))
                {
                    foreach (ManagementObject mo in s.Get())
                    {
                        found = true;
                        string spec = SafeStr(mo["SpecVersion"]).Trim();
                        bool enabled = SafeBool(mo["IsEnabled_InitialValue"]);
                        bool activated = SafeBool(mo["IsActivated_InitialValue"]);
                        string ver = spec.StartsWith("2.") ? "TPM 2.0" : (spec.StartsWith("1.") ? "TPM 1.2" : ("TPM " + spec));
                        r.TpmState = (enabled && activated) ? (ver + " Ativo") : (ver + " (Desativado)");
                        break;
                    }
                }
                if (!found) r.TpmState = "Ausente / Desativado";
            }
            catch
            {
                // Dica basica via servico TPM quando nao for Admin
                int? tpmStart = ReadRegInt(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Services\TPM", "Start");
                if (tpmStart.HasValue && tpmStart.Value <= 3)
                {
                    r.TpmState = "Driver TPM presente (use Admin para versão)";
                }
            }
        }

        private static void CollectMonitorRefreshRates(DiagnosticReport r)
        {
            try
            {
                DEVMODE cur = new DEVMODE();
                cur.dmSize = (ushort)Marshal.SizeOf(typeof(DEVMODE));
                if (EnumDisplaySettings(null, ENUM_CURRENT_SETTINGS, ref cur))
                {
                    r.MonitorCurrentHz = (int)cur.dmDisplayFrequency;
                    r.MonitorResolution = string.Format("{0}x{1}", cur.dmPelsWidth, cur.dmPelsHeight);
                    int maxHz = (int)cur.dmDisplayFrequency;

                    DEVMODE mode = new DEVMODE();
                    mode.dmSize = (ushort)Marshal.SizeOf(typeof(DEVMODE));
                    for (int i = 0; i < 600; i++)
                    {
                        if (!EnumDisplaySettings(null, i, ref mode)) break;
                        if (mode.dmPelsWidth == cur.dmPelsWidth &&
                            mode.dmPelsHeight == cur.dmPelsHeight &&
                            mode.dmBitsPerPel == cur.dmBitsPerPel &&
                            (int)mode.dmDisplayFrequency > maxHz &&
                            (int)mode.dmDisplayFrequency <= 540)
                        {
                            maxHz = (int)mode.dmDisplayFrequency;
                        }
                    }
                    r.MonitorMaxSupportedHz = maxHz;
                }
            }
            catch { }
        }

        private static string MapDdrType(int smbiosType)
        {
            switch (smbiosType)
            {
                case 24: return "DDR3";
                case 26: return "DDR4";
                case 30: return "LPDDR4";
                case 34: return "DDR5";
                case 35: return "LPDDR5";
                default: return "";
            }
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
