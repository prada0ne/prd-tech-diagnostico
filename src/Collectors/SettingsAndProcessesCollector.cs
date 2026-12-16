using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace PRDTech.Diagnostico
{
    public static partial class Collectors
    {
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

            // Inicializacao Rapida (Fast Startup / Hiberboot)
            int? hiberboot = ReadRegInt(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled");
            r.FastStartupState = hiberboot.HasValue ? (hiberboot.Value == 1 ? "Ativado" : "Desativado") : "Desconhecido";

            // Efeitos Visuais do Windows
            int? vfx = ReadRegInt(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting");
            if (vfx.HasValue)
            {
                switch (vfx.Value)
                {
                    case 0: r.VisualEffectsMode = "Deixar o Windows escolher"; break;
                    case 1: r.VisualEffectsMode = "Melhor aparência"; break;
                    case 2: r.VisualEffectsMode = "Melhor desempenho"; break;
                    case 3: r.VisualEffectsMode = "Personalizado"; break;
                    default: r.VisualEffectsMode = "Padrão"; break;
                }
            }
            else
            {
                r.VisualEffectsMode = "Deixar o Windows escolher";
            }

            string minAnim = ReadRegString(Registry.CurrentUser, @"Control Panel\Desktop\WindowMetrics", "MinAnimate", "1");
            r.WindowAnimationsEnabled = (minAnim != "0");

            string fontSmooth = ReadRegString(Registry.CurrentUser, @"Control Panel\Desktop", "FontSmoothing", "2");
            r.FontSmoothingEnabled = (fontSmooth != "0");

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
    }
}
