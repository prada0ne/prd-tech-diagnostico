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
            RunTest("v0.2: XMP/DDR5, Legacy BIOS, Secure Boot e BIOS antiga", TestRamXmpAndFirmwareChecks);
            RunTest("v0.2: Monitor 144Hz limitado em 60Hz e Adaptador Básico Microsoft", TestMonitorAndBasicDisplayAdapter);
            RunTest("v0.2: TRIM desativado em SSD e Pagefile 0 GB", TestTrimAndPagefileChecks);
            RunTest("v0.2: Rede Ethernet 100Mbps, Wi-Fi 2.4GHz/sinal fraco, ping LAN e Proxy", TestNetworkChecks);
            RunTest("v0.2: Efeitos visuais honestos (PC básico vs gamer) e ClearType", TestVisualEffectsHonestAssessment);
            RunTest("v0.2: Inventário de Debloat (OEM/Trial) aparece nos achados e no HTML/TXT", TestDebloatInventoryAndExport);
            RunTest("Markdown GFM: estrutura, semáforo e escaping de tabelas/código", TestMarkdownStructureAndEscaping);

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
            r.BootMode = "UEFI";
            r.SecureBootState = "Ativado";
            r.TpmState = "TPM 2.0 Ativo";
            r.BiosAgeYears = 1;
            r.SsdTrimState = "Ativado";
            r.PagefileTotalGB = 4.0;
            r.FastStartupState = "Desativado";
            r.MonitorCurrentHz = 144;
            r.MonitorMaxSupportedHz = 144;
            r.MonitorResolution = "1920x1080";
            r.VisualEffectsMode = "Personalizado";
            r.WindowAnimationsEnabled = true;
            r.FontSmoothingEnabled = true;
            r.NetworkAdapters.Add(new NetworkAdapterInfo { Name = "Ethernet", Description = "Realtek PCIe GbE", AdapterKind = "Ethernet", SpeedMbps = 1000, DnsServers = "1.1.1.1", DnsProviderHint = "Cloudflare" });
            r.GatewayPingAvgMs = 1.0;
            r.GatewayPingLossPct = 0;
            r.GatewayPingSummary = "1 ms (0% perda — LAN)";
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
            string md = ReportExporter.BuildMarkdown(r, true);
            string json = ReportExporter.BuildJson(r, true);

            AssertContains(txt, "PC-ANONIMO", "TXT privado deve conter PC-ANONIMO");
            AssertNotContains(txt, "DESKTOP-SECRETO", "TXT privado não pode conter nome do PC");
            AssertNotContains(txt, "JoaoSilva", "TXT privado não pode conter nome do usuário");

            AssertContains(html, "PC-ANONIMO", "HTML privado deve conter PC-ANONIMO");
            AssertNotContains(html, "DESKTOP-SECRETO", "HTML privado não pode conter nome do PC");
            AssertNotContains(html, "JoaoSilva", "HTML privado não pode conter nome do usuário");

            AssertContains(md, "PC-ANONIMO", "MD privado deve conter PC-ANONIMO");
            AssertNotContains(md, "DESKTOP-SECRETO", "MD privado não pode conter nome do PC");
            AssertNotContains(md, "JoaoSilva", "MD privado não pode conter nome do usuário");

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
                    AssertEqual(4, za.Entries.Count, "ZIP deve conter 4 arquivos");
                    AssertTrue(za.Entries.Any(e => e.Name == "relatorio_diagnostico.md"), "ZIP deve conter relatorio_diagnostico.md");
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
            string md = ReportExporter.BuildMarkdown(r, false);
            AssertContains(txt, "PC-BANCADA-01", "TXT bancada deve preservar nome do PC");
            AssertContains(txt, "ClienteExemplo", "TXT bancada deve preservar usuário");
            AssertContains(md, "PC-BANCADA-01", "MD bancada deve preservar nome do PC");
            AssertContains(md, "ClienteExemplo", "MD bancada deve preservar usuário");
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
            string md = ReportExporter.BuildMarkdown(r, true);

            AssertNotContains(summary, "PC-SECRETO", "Resumo curto não expõe nome do PC");
            AssertNotContains(summary, "UsuarioSecreto", "Resumo curto não expõe nome do usuário");
            AssertContains(summary, "@prd.tech", "Resumo curto contém @prd.tech");
            AssertContains(html, "@prd.tech", "HTML contém @prd.tech");
            AssertContains(md, "@prd.tech", "MD contém @prd.tech");

            foreach (string s in new[] { summary, html, txt, md })
            {
                AssertNotContains(s, "wa.me", "Sem links wa.me");
                AssertNotContains(s, "WhatsApp", "Sem referências a WhatsApp");
            }
        }

        private static void TestRamXmpAndFirmwareChecks()
        {
            DiagnosticReport r = CreateHealthyDesktop();
            r.RamSticks[0].DdrGeneration = "DDR5";
            r.RamSticks[0].ConfiguredClockMHz = 4800;
            r.RamSticks[0].SpeedMHz = 6000;
            r.RamSticks[1].DdrGeneration = "DDR5";
            r.RamSticks[1].ConfiguredClockMHz = 4800;
            r.RamSticks[1].SpeedMHz = 6000;
            r.BootMode = "Legacy (BIOS)";
            r.BiosAgeYears = 4;
            r.BiosDate = "10/01/2022";
            Analyzer.Analyze(r);

            // XMP (-4) + Legacy (-4) + BIOS antiga (-2) = 90
            AssertEqual(90, r.HealthScore, "Score DDR5 sem XMP + Legacy + BIOS antiga");
            AssertTrue(r.Findings.Any(f => f.Title.IndexOf("XMP/EXPO", StringComparison.OrdinalIgnoreCase) >= 0), "Alerta XMP/EXPO");
            AssertTrue(r.Findings.Any(f => f.Title.IndexOf("Legacy", StringComparison.OrdinalIgnoreCase) >= 0), "Alerta Legacy");
            AssertTrue(r.Findings.Any(f => f.Title.IndexOf("BIOS da placa-mãe antiga", StringComparison.OrdinalIgnoreCase) >= 0), "Alerta BIOS antiga");

            // UEFI com Secure Boot desativado
            DiagnosticReport rSb = CreateHealthyDesktop();
            rSb.BootMode = "UEFI";
            rSb.SecureBootState = "Desativado";
            Analyzer.Analyze(rSb);
            AssertEqual(98, rSb.HealthScore, "Secure Boot desativado (-2)");
        }

        private static void TestMonitorAndBasicDisplayAdapter()
        {
            DiagnosticReport rHz = CreateHealthyDesktop();
            rHz.MonitorCurrentHz = 60;
            rHz.MonitorMaxSupportedHz = 165;
            Analyzer.Analyze(rHz);

            AssertEqual(96, rHz.HealthScore, "Monitor 165Hz rodando em 60Hz (-4)");
            AssertTrue(rHz.Findings.Any(f => f.Title.Contains("165 Hz") && f.Title.Contains("60 Hz")), "Alerta taxa de atualização");

            DiagnosticReport rBasic = CreateHealthyDesktop();
            rBasic.HasBasicDisplayAdapter = true;
            Analyzer.Analyze(rBasic);

            AssertEqual(85, rBasic.HealthScore, "Adaptador Básico Microsoft (-15)");
            AssertTrue(rBasic.Findings.Any(f => f.Severity == Severity.Critical && f.Title.Contains("Adaptador Básico")), "Finding crítico de driver de vídeo");
        }

        private static void TestTrimAndPagefileChecks()
        {
            DiagnosticReport r = CreateHealthyDesktop();
            r.SsdTrimState = "Desativado";
            r.PagefileTotalGB = 0;
            Analyzer.Analyze(r);

            AssertEqual(90, r.HealthScore, "TRIM desativado (-5) + Pagefile 0 (-5)");
            AssertTrue(r.Findings.Any(f => f.Title.Contains("TRIM")), "Alerta TRIM");
            AssertTrue(r.Findings.Any(f => f.Title.Contains("Pagefile")), "Alerta Pagefile");
        }

        private static void TestNetworkChecks()
        {
            DiagnosticReport r = CreateHealthyDesktop();
            r.NetworkAdapters[0].SpeedMbps = 100;
            r.WifiBand = "2.4 GHz (802.11n)";
            r.WifiSignalPct = 42;
            r.GatewayPingLossPct = 25;
            r.GatewayPingAvgMs = 18;
            r.GatewayPingSummary = "18 ms (25% perda — LAN)";
            r.ProxyEnabled = true;
            Analyzer.Analyze(r);

            // Eth 100M (-4) + WiFi 2.4 (-2) + Sinal fraco (-3) + Ping LAN (-3) + Proxy (-2) = 86
            AssertEqual(86, r.HealthScore, "Score problemas de rede (-14)");
            AssertTrue(r.Findings.Any(f => f.Title.Contains("100 Mbps")), "Alerta cabo 100 Mbps");
            AssertTrue(r.Findings.Any(f => f.Title.Contains("2.4 GHz")), "Alerta Wi-Fi 2.4 GHz");
            AssertTrue(r.Findings.Any(f => f.Title.Contains("Sinal Wi-Fi fraco")), "Alerta sinal fraco");
            AssertTrue(r.Findings.Any(f => f.Title.Contains("roteador")), "Alerta ping roteador");
            AssertTrue(r.Findings.Any(f => f.Title.Contains("Proxy")), "Alerta Proxy");
        }

        private static void TestVisualEffectsHonestAssessment()
        {
            // PC gamer (RTX 3060 + 16 GB): nao penaliza animacoes e traz nota honesta 0-1% FPS
            DiagnosticReport rGamer = CreateHealthyDesktop();
            rGamer.WindowAnimationsEnabled = true;
            rGamer.TransparencyState = "Ativada";
            Analyzer.Analyze(rGamer);

            AssertEqual(100, rGamer.HealthScore, "PC gamer não perde pontos por animações");
            AssertContains(rGamer.VisualEffectsGainNote, "0–1%", "Nota honesta para PC gamer");

            // PC basico (8 GB + video integrado): gera aviso (-2) + ClearType desativado (-1)
            DiagnosticReport rBasic = CreateHealthyDesktop();
            rBasic.RamTotalGB = 8.0;
            rBasic.Gpus[0].Name = "Intel(R) UHD Graphics";
            rBasic.WindowAnimationsEnabled = true;
            rBasic.TransparencyState = "Ativada";
            rBasic.FontSmoothingEnabled = false;
            Analyzer.Analyze(rBasic);

            AssertEqual(97, rBasic.HealthScore, "PC básico efeitos visuais (-2) + ClearType off (-1)");
            AssertTrue(rBasic.Findings.Any(f => f.Title.Contains("Efeitos visuais")), "Aviso honesto de efeitos visuais");
            AssertTrue(rBasic.Findings.Any(f => f.Title.Contains("ClearType")), "Aviso ClearType desativado");
        }

        private static void TestDebloatInventoryAndExport()
        {
            DiagnosticReport r = CreateHealthyDesktop();
            r.DetectedBloatApps.Add(new BloatAppInfo { Name = "McAfee (Trial/OEM)", Category = "Antivírus Trial / OEM", Source = "Win32" });
            r.DetectedBloatApps.Add(new BloatAppInfo { Name = "Microsoft Clipchamp", Category = "App Pré-instalado Windows", Source = "Microsoft Store (UWP)" });
            Analyzer.Analyze(r);

            AssertEqual(97, r.HealthScore, "Antivírus trial OEM (-3)");
            AssertTrue(r.Findings.Any(f => f.Title.Contains("pré-instalado")), "Finding de revisão de debloat");

            string txt = ReportExporter.BuildPlainText(r, true);
            string html = ReportExporter.BuildHtml(r, true);
            string md = ReportExporter.BuildMarkdown(r, true);
            AssertContains(txt, "McAfee (Trial/OEM)", "TXT lista bloat detectado");
            AssertContains(html, "McAfee (Trial/OEM)", "HTML lista bloat detectado");
            AssertContains(md, "McAfee (Trial/OEM)", "MD lista bloat detectado");
        }

        private static void TestMarkdownStructureAndEscaping()
        {
            DiagnosticReport r = CreateHealthyDesktop();
            r.SystemDriveMediaType = "HDD (SATA)";
            r.AntivirusActive = false;
            r.AntivirusName = "Windows Defender (inativo)";
            r.StartupItems.Add(new StartupItemInfo
            {
                Name = "App|Estranho",
                Source = "Usuário\r\n(HKCU)",
                Command = @"C:\Temp\run`test|arg.exe",
                Enabled = true
            });
            r.RecentCriticalEvents.Add(new EventIssueInfo
            {
                Time = "16/12/2026 09:00",
                Source = "Event|Src",
                EventId = 41,
                Message = "Linha 1\r\nLinha 2 | detalhe"
            });
            Analyzer.Analyze(r);

            string md = ReportExporter.BuildMarkdown(r, true);
            AssertContains(md, "# PRD Tech — Relatório de Diagnóstico", "MD deve conter título H1");
            AssertContains(md, "## Resumo por Categoria", "MD deve conter tabela de categorias");
            AssertContains(md, "## Pontos Encontrados & Recomendações", "MD deve conter seção de achados");
            AssertContains(md, "🔴 Crítico", "MD deve conter emoji crítico");
            AssertContains(md, "🟡 Atenção", "MD deve conter emoji atenção");
            AssertContains(md, "🟢 OK", "MD deve conter emoji OK");
            AssertContains(md, @"App\|Estranho", "MD deve escapar pipe em nome de item");
            AssertContains(md, "Usuário (HKCU)", "MD deve remover quebra de linha em célula");
            AssertContains(md, @"C:\Temp\run'test\|arg.exe", "MD deve escapar backtick e pipe em span de código");
            AssertContains(md, @"Linha 1 Linha 2 \| detalhe", "MD deve escapar quebra de linha e pipe em mensagem de evento");
            AssertNotContains(md, "Linha 1\r\nLinha 2", "MD não pode manter quebra crua dentro da tabela");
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
