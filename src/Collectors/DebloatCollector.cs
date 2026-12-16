using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace PRDTech.Diagnostico
{
    public static partial class Collectors
    {
        private static void CollectDebloatInventory(DiagnosticReport r)
        {
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 1. Permissao global de apps em segundo plano
            int? bgDis = ReadRegInt(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled");
            r.BackgroundAppsPolicy = (bgDis.HasValue && bgDis.Value == 1) ? "Restritos (Otimizado)" : "Permitidos (Padrão)";

            // 2. Sugestoes / anuncios no Menu Iniciar e Windows
            int? sug1 = ReadRegInt(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SystemPaneSuggestionsEnabled");
            int? sug2 = ReadRegInt(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338388Enabled");
            bool sugOff = (sug1.HasValue && sug1.Value == 0) && (!sug2.HasValue || sug2.Value == 0);
            r.WindowsSuggestionsState = sugOff ? "Desativadas (Otimizado)" : "Ativas (Padrão)";

            // 3. Apps Win32 conhecidos (Antivirus trial / Bloat OEM / Otimizadores duvidosos)
            var win32Patterns = new List<Tuple<string, string, string>>
            {
                Tuple.Create("McAfee", "McAfee (Trial/OEM)", "Antivírus Trial / OEM"),
                Tuple.Create("Norton", "Norton (Trial/OEM)", "Antivírus Trial / OEM"),
                Tuple.Create("Avast", "Avast (Pesado/Anúncios)", "Antivírus Trial / OEM"),
                Tuple.Create("AVG AntiVirus", "AVG (Pesado/Anúncios)", "Antivírus Trial / OEM"),
                Tuple.Create("CCleaner", "CCleaner", "Otimizador Terceiro"),
                Tuple.Create("Driver Booster", "IObit Driver Booster", "Otimizador Terceiro"),
                Tuple.Create("WildTangent", "WildTangent Games", "Bloat de Fabricante"),
                Tuple.Create("HP Wolf", "HP Wolf Security", "Bloat de Fabricante"),
                Tuple.Create("Dell SupportAssist", "Dell SupportAssist", "Bloat de Fabricante"),
                Tuple.Create("Acer Care Center", "Acer Care Center", "Bloat de Fabricante"),
                Tuple.Create("Armoury Crate", "ASUS Armoury Crate", "Bloat de Fabricante")
            };

            ScanUninstallKey(r, Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", win32Patterns, seen);
            ScanUninstallKey(r, Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall", win32Patterns, seen);
            ScanUninstallKey(r, Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Uninstall", win32Patterns, seen);

            // 4. Pacotes UWP/Store pre-instalados (leitura rapida direta do Registro, sem subprocesso PowerShell)
            var uwpPatterns = new List<Tuple<string, string, string>>
            {
                Tuple.Create("MicrosoftWindows.Client.WebExperience", "Widgets do Windows (Notícias/Clima)", "App Pré-instalado Windows"),
                Tuple.Create("Microsoft.Copilot", "Microsoft Copilot", "App Pré-instalado Windows"),
                Tuple.Create("Clipchamp.Clipchamp", "Microsoft Clipchamp", "App Pré-instalado Windows"),
                Tuple.Create("Microsoft.BingNews", "Microsoft Notícias (Bing News)", "App Pré-instalado Windows"),
                Tuple.Create("Microsoft.BingWeather", "Microsoft Clima (Bing Weather)", "App Pré-instalado Windows"),
                Tuple.Create("Microsoft.YourPhone", "Vincular ao Celular (Phone Link)", "App Pré-instalado Windows"),
                Tuple.Create("Microsoft.MicrosoftSolitaireCollection", "Microsoft Solitaire Collection", "App Pré-instalado Windows"),
                Tuple.Create("king.com.CandyCrush", "Candy Crush (Pré-instalado)", "Bloat de Fabricante"),
                Tuple.Create("MSTeams", "Microsoft Teams (Consumidor)", "App Pré-instalado Windows")
            };

            ScanUwpPackages(r, uwpPatterns, seen);
        }

        private static void ScanUninstallKey(DiagnosticReport r, RegistryKey root, string subKey, List<Tuple<string, string, string>> patterns, HashSet<string> seen)
        {
            try
            {
                using (RegistryKey k = root.OpenSubKey(subKey))
                {
                    if (k == null) return;
                    foreach (string sub in k.GetSubKeyNames())
                    {
                        try
                        {
                            using (RegistryKey item = k.OpenSubKey(sub))
                            {
                                if (item == null) continue;
                                string displayName = SafeStr(item.GetValue("DisplayName")).Trim();
                                if (string.IsNullOrEmpty(displayName)) continue;

                                foreach (var pat in patterns)
                                {
                                    if (displayName.IndexOf(pat.Item1, StringComparison.OrdinalIgnoreCase) >= 0)
                                    {
                                        if (seen.Add(pat.Item2))
                                        {
                                            r.DetectedBloatApps.Add(new BloatAppInfo
                                            {
                                                Name = pat.Item2,
                                                Category = pat.Item3,
                                                Source = "Win32"
                                            });
                                        }
                                        break;
                                    }
                                }
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        private static void ScanUwpPackages(DiagnosticReport r, List<Tuple<string, string, string>> patterns, HashSet<string> seen)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages"))
                {
                    if (k == null) return;
                    string[] pkgNames = k.GetSubKeyNames();
                    foreach (var pat in patterns)
                    {
                        if (seen.Contains(pat.Item2)) continue;
                        if (pkgNames.Any(p => p.IndexOf(pat.Item1, StringComparison.OrdinalIgnoreCase) >= 0))
                        {
                            seen.Add(pat.Item2);
                            r.DetectedBloatApps.Add(new BloatAppInfo
                            {
                                Name = pat.Item2,
                                Category = pat.Item3,
                                Source = "Microsoft Store (UWP)"
                            });
                        }
                    }
                }
            }
            catch { }
        }
    }
}
