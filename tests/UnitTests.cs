using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace PRDTech.Diagnostico.Tests
{
    internal static class UnitTests
    {
        private static int _passed = 0;
        private static int _failed = 0;

        public static int Main()
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.WriteLine("=== PRD Tech Diagnóstico — Suíte de Testes Unitários ===");

            RunTest("PC saudável recebe nota 100 e semáforo OK", TestHealthyDesktopScore100);
            RunTest("Falso positivo: Edge desativado e AV não identificado não penalizam", TestNoFalsePositives);
            RunTest("Antivírus explicitamente inativo gera aviso e reduz nota", TestInactiveAntivirusWarning);
            RunTest("HD mecânico e disco C: quase cheio geram alertas críticos", TestHddAndFullDiskCritical);
            RunTest("Bateria de notebook <60% Crítico e <80% Atenção; hibernação só penaliza Desktop", TestLaptopBatteryAndHibernation);
            RunTest("BSOD, WHEA e Windows Update desatualizado (>90d) reduzem nota", TestStabilityAndOldWindowsUpdate);
            RunTest("Score nunca fica negativo (clamp 0..100)", TestScoreNeverNegative);
            RunTest("Modo Privacidade oculta PC e usuário em TXT, HTML, JSON e ZIP", TestPrivacyModeMasksAllExports);
            RunTest("Modo Bancada (anonymize=false) preserva nome do PC e usuário", TestBenchModeKeepsIdentity);
            RunTest("Resumo rápido e relatórios nunca expõem WhatsApp/wa.me e mantêm @prd.tech", TestPublicBrandOnlyNoWhatsApp);

            Console.WriteLine();
            Console.WriteLine(string.Format("Resultado: {0} passou(aram) | {1} falhou(aram)", _passed, _failed));
            return _failed == 0 ? 0 : 1;
        }

        private static DiagnosticReport CreateHealthyDesktop()
        {
            DiagnosticReport r = new DiagnosticReport();
            r.CollectedAt = new DateTime(2026, 12, 16, 10, 0, 0);
            r.ComputerName = "PC-BANCADA-TESTE";
            r.UserName = "TecnicoTeste";
            r.IsAdmin = true;
            r.IsLaptop = false;
            r.OsCaption = "Microsoft Windows 11 Pro";
            r.OsDisplayVersion = "24H2";
            r.OsBuild = "26100";
            r.OsArch = "64 bits";
            r.CpuName = "AMD Ryzen 5 5600X";
            r.CpuCores = 6;
            r.CpuThreads = 12;
            r.CpuMaxClockMHz = 3700;
            r.RamTotalGB = 16.0;
            r.RamUsedGB = 5.6;
            r.RamFreeGB = 10.4;
            r.RamUsedPct = 35.0;
            r.RamSticks.Add(new RamStickInfo { Slot = "DIMM_A2", CapacityGB = 8, ConfiguredClockMHz = 3200, SpeedMHz = 3200, Manufacturer = "Kingston" });
            r.RamSticks.Add(new RamStickInfo { Slot = "DIMM_B2", CapacityGB = 8, ConfiguredClockMHz = 3200, SpeedMHz = 3200, Manufacturer = "Kingston" });
            r.Gpus.Add(new GpuInfo { Name = "NVIDIA GeForce RTX 3060", DriverVersion = "32.0.15.6603", DriverDate = "01/11/2026", DriverAgeMonths = 1, Width = 1920, Height = 1080, RefreshRateHz = 144, Status = "OK" });
            r.SystemDriveMediaType = "SSD (NVMe)";
            r.PhysicalDisks.Add(new PhysicalDiskInfo { Name = "NVMe SSD 1TB", MediaType = "SSD", BusType = "NVMe", HealthStatus = "Saudavel", SizeGB = 953.9 });
            r.Volumes.Add(new VolumeInfo { DriveLetter = "C:", Label = "Sistema", FileSystem = "NTFS", TotalGB = 950.0, FreeGB = 520.0, UsedPct = 45.3 });
            r.HasHiberfil = false;
            r.TotalSafeCleanupMB = 120.0;
            r.EventLogAccessible = true;
            r.AntivirusName = "Windows Defender";
            r.AntivirusActive = true;
            r.LastWindowsUpdateDate = "05/12/2026";
            r.DaysSinceLastUpdate = 11;
            r.ActivePowerPlan = "Alto desempenho";
            r.GameModeState = "Ativado";
            r.GameDvrState = "Desativado";
            r.HagsState = "Ativado";
            r.EdgeBackgroundState = "Desativado (Otimizado)";
            r.MouseAccelState = "Desativada (Precisão 1:1)";
            r.StorageSenseState = "Ativado";
            r.TransparencyState = "Desativada";
            r.VbsStatus = "Desativado";
            r.TotalProcessCount = 110;
            r.StartupItems.Add(new StartupItemInfo { Name = "SecurityHealth", Source = "Sistema (HKLM)", Command = @"C:\Windows\System32\SecurityHealthSystray.exe", Enabled = true });
            return r;
        }

        private static void TestHealthyDesktopScore100()
        {
            DiagnosticReport r = CreateHealthyDesktop();
            Analyzer.Analyze(r);

            AssertEqual(100, r.HealthScore, "HealthScore");
            AssertEqual(Severity.Ok, r.OverallSeverity, "OverallSeverity");
            AssertEqual(0, r.Findings.Count, "Findings.Count");
            AssertEqual(6, r.Categories.Count, "Categories.Count");
        }

        private static void TestNoFalsePositives()
        {
            DiagnosticReport r = CreateHealthyDesktop();
            r.EdgeBackgroundState = "Desativado (Otimizado)";
            r.AntivirusActive = false;
            r.AntivirusName = "Não identificado";
            Analyzer.Analyze(r);

            AssertEqual(100, r.HealthScore, "HealthScore sem falsos positivos");
            AssertEqual(0, r.Findings.Count, "Findings sem falsos positivos");
        }

        private static void TestInactiveAntivirusWarning()
        {
            DiagnosticReport r = CreateHealthyDesktop();
            r.AntivirusActive = false;
            r.AntivirusName = "Windows Defender (inativo)";
            Analyzer.Analyze(r);

            AssertEqual(94, r.HealthScore, "HealthScore com AV inativo (-6)");
            CategorySummary secCat = r.Categories.First(c => c.Name == "Saúde, Logs & Seg.");
            AssertEqual(Severity.Warning, secCat.Severity, "Categoria Saúde/Seg. deve ficar Warning");
            AssertTrue(r.Findings.Any(f => f.Title.IndexOf("antivírus", StringComparison.OrdinalIgnoreCase) >= 0 && f.Severity == Severity.Warning), "Deve conter alerta Warning de antivírus");
        }

        private static void TestHddAndFullDiskCritical()
        {
            DiagnosticReport r = CreateHealthyDesktop();
            r.SystemDriveMediaType = "HDD (SATA)";
            r.Volumes[0].UsedPct = 92.5;
            r.Volumes[0].FreeGB = 12.0;
            Analyzer.Analyze(r);

            AssertEqual(68, r.HealthScore, "HealthScore HDD (-18) + C: cheio (-14)");
            CategorySummary stCat = r.Categories.First(c => c.Name == "Armazenamento");
            AssertEqual(Severity.Critical, stCat.Severity, "Categoria Armazenamento deve ficar Critical");
            AssertEqual(Severity.Warning, r.OverallSeverity, "OverallSeverity >=65 fica Warning (não Ok por haver Critical)");
            AssertTrue(r.Findings.Count(f => f.Severity == Severity.Critical) >= 2, "Pelo menos 2 findings críticos");
        }

        private static void TestLaptopBatteryAndHibernation()
        {
            // Notebook com bateria critica (<60%) e hiberfil presente (nao deve penalizar hibernacao em notebook)
            DiagnosticReport rCrit = CreateHealthyDesktop();
            rCrit.IsLaptop = true;
            rCrit.HasHiberfil = true;
            rCrit.HiberfilGB = 6.5;
            rCrit.BatteryDesignMWh = 50000;
            rCrit.BatteryFullChargeMWh = 26000;
            rCrit.BatteryHealthPct = 52.0;
            Analyzer.Analyze(rCrit);

            AssertEqual(90, rCrit.HealthScore, "Notebook bateria 52% (-10, sem penalidade de hibernação)");
            CategorySummary hwCat = rCrit.Categories.First(c => c.Name == "Hardware & Drivers");
            AssertEqual(Severity.Critical, hwCat.Severity, "Categoria Hardware deve ficar Critical para bateria <60%");
            AssertEqual(Severity.Warning, rCrit.OverallSeverity, "Overall não pode ser Ok quando há Critical");
            AssertTrue(!rCrit.Findings.Any(f => f.Title.IndexOf("hibernação", StringComparison.OrdinalIgnoreCase) >= 0), "Notebook não deve alertar hibernação");

            // Notebook com bateria em atencao (74%)
            DiagnosticReport rWarn = CreateHealthyDesktop();
            rWarn.IsLaptop = true;
            rWarn.BatteryHealthPct = 74.0;
            Analyzer.Analyze(rWarn);

            AssertEqual(97, rWarn.HealthScore, "Notebook bateria 74% (-3)");
            AssertEqual(Severity.Warning, rWarn.Categories.First(c => c.Name == "Hardware & Drivers").Severity, "Categoria Hardware Warning para bateria <80%");

            // Desktop com hibernacao deve penalizar -2
            DiagnosticReport rDesk = CreateHealthyDesktop();
            rDesk.IsLaptop = false;
            rDesk.HasHiberfil = true;
            rDesk.HiberfilGB = 6.5;
            Analyzer.Analyze(rDesk);

            AssertEqual(98, rDesk.HealthScore, "Desktop hibernação (-2)");
        }

        private static void TestStabilityAndOldWindowsUpdate()
        {
            DiagnosticReport r = CreateHealthyDesktop();
            r.BsodCount30d = 1;
            r.WheaCount30d = 1;
            r.DaysSinceLastUpdate = 120;
            r.LastWindowsUpdateDate = "10/08/2026";
            Analyzer.Analyze(r);

            AssertEqual(63, r.HealthScore, "BSOD (-18) + WHEA (-15) + Update >90d (-4)");
            AssertEqual(Severity.Critical, r.OverallSeverity, "Score <65 deve gerar OverallSeverity Critical");
        }

        private static void TestScoreNeverNegative()
        {
            DiagnosticReport r = CreateHealthyDesktop();
            r.SystemDriveMediaType = "HDD (SATA)";
            r.Volumes[0].UsedPct = 95.0;
            r.Volumes[0].FreeGB = 5.0;
            r.PhysicalDisks[0].HealthStatus = "Critico";
            r.RamUsedPct = 92.0;
            r.BsodCount30d = 3;
            r.WheaCount30d = 5;
            r.DiskErrorCount30d = 10;
            r.GpuTdrCount30d = 4;
            r.DeviceErrors.Add(new DeviceErrorInfo { Name = "GPU", ErrorCode = 43 });
            r.AntivirusActive = false;
            r.AntivirusName = "Defender (inativo)";
            r.DaysSinceLastUpdate = 180;
            Analyzer.Analyze(r);

            AssertTrue(r.HealthScore >= 15 && r.HealthScore <= 100, "HealthScore deve respeitar piso [15..100], atual=" + r.HealthScore);
            AssertEqual(15, r.HealthScore, "Score extremo deve travar no piso 15");
            AssertEqual(Severity.Critical, r.OverallSeverity, "OverallSeverity Critical no cenário extremo");
        }

        private static void TestPrivacyModeMasksAllExports()
        {
            DiagnosticReport r = CreateHealthyDesktop();
            r.ComputerName = "DESKTOP-SECRETO";
            r.UserName = "JoaoSilva";
            r.CleanupTargets.Add(new CleanupTargetInfo { Label = "Temp", Path = @"C:\Users\JoaoSilva\AppData\Local\Temp", SizeMB = 250.5, SafeAutoNote = true });
            r.StartupItems.Add(new StartupItemInfo { Name = "AppUser", Source = "Usuário (HKCU)", Command = @"C:\Users\JoaoSilva\AppData\Roaming\App\app.exe", Enabled = true });
            r.RecentCriticalEvents.Add(new EventIssueInfo { Time = "15/12/2026 10:00", Source = "Kernel-Power", EventId = 41, Message = "Falha em DESKTOP-SECRETO pelo usuario JoaoSilva" });
            Analyzer.Analyze(r);

            string txt = ReportExporter.BuildPlainText(r, true);
            string html = ReportExporter.BuildHtml(r, true);
            string json = ReportExporter.BuildJson(r, true);

            AssertContains(txt, "PC-ANONIMO", "TXT privado deve conter PC-ANONIMO");
            AssertNotContains(txt, "DESKTOP-SECRETO", "TXT privado não pode conter nome do PC");
            AssertNotContains(txt, "JoaoSilva", "TXT privado não pode conter nome do usuário");

            AssertContains(html, "PC-ANONIMO", "HTML privado deve conter PC-ANONIMO");
            AssertNotContains(html, "DESKTOP-SECRETO", "HTML privado não pode conter nome do PC");
            AssertNotContains(html, "JoaoSilva", "HTML privado não pode conter nome do usuário");

            AssertContains(json, "PC-ANONIMO", "JSON privado deve conter PC-ANONIMO");
            AssertNotContains(json, "DESKTOP-SECRETO", "JSON privado não pode conter nome do PC");
            AssertNotContains(json, "JoaoSilva", "JSON privado não pode conter nome do usuário");

            // Testar pacote ZIP real
            string tmpZip = Path.Combine(Path.GetTempPath(), "prd_unit_test_" + Guid.NewGuid().ToString("N") + ".zip");
            try
            {
                ReportExporter.ExportZipPackage(r, tmpZip, true);
                AssertTrue(File.Exists(tmpZip), "ZIP deve existir");
                using (ZipArchive za = ZipFile.OpenRead(tmpZip))
                {
                    AssertEqual(3, za.Entries.Count, "ZIP deve conter 3 arquivos");
                    foreach (ZipArchiveEntry entry in za.Entries)
                    {
                        using (StreamReader sr = new StreamReader(entry.Open(), Encoding.UTF8))
                        {
                            string content = sr.ReadToEnd();
                            AssertNotContains(content, "DESKTOP-SECRETO", entry.Name + " no ZIP não pode conter nome do PC");
                            AssertNotContains(content, "JoaoSilva", entry.Name + " no ZIP não pode conter nome do usuário");
                        }
                    }
                }
            }
            finally
            {
                try { if (File.Exists(tmpZip)) File.Delete(tmpZip); } catch { }
            }
        }

        private static void TestBenchModeKeepsIdentity()
        {
            DiagnosticReport r = CreateHealthyDesktop();
            r.ComputerName = "PC-BANCADA-01";
            r.UserName = "ClienteExemplo";
            Analyzer.Analyze(r);

            string txt = ReportExporter.BuildPlainText(r, false);
            AssertContains(txt, "PC-BANCADA-01", "TXT bancada deve preservar nome do PC");
            AssertContains(txt, "ClienteExemplo", "TXT bancada deve preservar usuário");
        }

        private static void TestPublicBrandOnlyNoWhatsApp()
        {
            DiagnosticReport r = CreateHealthyDesktop();
            r.ComputerName = "PC-SECRETO";
            r.UserName = "UsuarioSecreto";
            Analyzer.Analyze(r);

            string summary = ReportExporter.BuildShortSummary(r);
            string html = ReportExporter.BuildHtml(r, true);
            string txt = ReportExporter.BuildPlainText(r, true);

            AssertNotContains(summary, "PC-SECRETO", "Resumo curto não expõe nome do PC");
            AssertNotContains(summary, "UsuarioSecreto", "Resumo curto não expõe nome do usuário");
            AssertContains(summary, "@prd.tech", "Resumo curto contém @prd.tech");
            AssertContains(html, "@prd.tech", "HTML contém @prd.tech");

            foreach (string s in new[] { summary, html, txt })
            {
                AssertNotContains(s, "wa.me", "Sem links wa.me");
                AssertNotContains(s, "WhatsApp", "Sem referências a WhatsApp");
            }
        }

        private static void RunTest(string name, Action test)
        {
            try
            {
                test();
                _passed++;
                Console.WriteLine("[OK] " + name);
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine("[FAIL] " + name + " -> " + ex.Message);
            }
        }

        private static void AssertTrue(bool cond, string msg)
        {
            if (!cond) throw new Exception("AssertTrue falhou: " + msg);
        }

        private static void AssertEqual<T>(T expected, T actual, string msg)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new Exception(string.Format("{0}: esperado '{1}', obtido '{2}'", msg, expected, actual));
        }

        private static void AssertContains(string text, string sub, string msg)
        {
            if (text == null || text.IndexOf(sub, StringComparison.OrdinalIgnoreCase) < 0)
                throw new Exception(string.Format("{0}: trecho '{1}' não encontrado", msg, sub));
        }

        private static void AssertNotContains(string text, string sub, string msg)
        {
            if (text != null && text.IndexOf(sub, StringComparison.OrdinalIgnoreCase) >= 0)
                throw new Exception(string.Format("{0}: trecho proibido '{1}' foi encontrado", msg, sub));
        }
    }
}
