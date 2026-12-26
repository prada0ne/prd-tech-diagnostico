using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace PRDTech.Diagnostico
{
    public static class ReportExporter
    {
        public static string BuildShortSummary(DiagnosticReport r)
        {
            StringBuilder sb = new StringBuilder();
            GpuInfo primaryGpu = r.Gpus.FirstOrDefault(g => g.Width > 0) ?? r.Gpus.FirstOrDefault();
            VolumeInfo sysVol = r.Volumes.FirstOrDefault(v => v.DriveLetter.Equals("C:", StringComparison.OrdinalIgnoreCase));

            sb.AppendLine("PRD Tech Diagnóstico — Resumo Rápido");
            sb.AppendLine(string.Format("Nota Geral: {0}/100 ({1})", r.HealthScore, r.OverallLabel));
            sb.AppendLine(string.Format("Sistema: {0} {1} ({2})", r.OsCaption, r.OsDisplayVersion, r.OsArch));
            sb.AppendLine(string.Format("CPU: {0} ({1}C/{2}T)", r.CpuName, r.CpuCores, r.CpuThreads));
            if (primaryGpu != null)
            {
                sb.AppendLine(string.Format("GPU: {0} | Driver {1} ({2}) | {3}x{4} @ {5} Hz", primaryGpu.Name, primaryGpu.DriverVersion, primaryGpu.DriverDate, primaryGpu.Width, primaryGpu.Height, primaryGpu.RefreshRateHz));
            }
            sb.AppendLine(string.Format("RAM: {0} GB usados / {1} GB totais ({2}%)", r.RamUsedGB, r.RamTotalGB, r.RamUsedPct));
            if (sysVol != null)
            {
                string bat = (r.IsLaptop && r.BatteryHealthPct >= 0) ? string.Format(" | Bateria: {0}% vida útil", r.BatteryHealthPct) : "";
                sb.AppendLine(string.Format("Disco C:: {0} GB livres / {1} GB ({2}) | {3}{4}", sysVol.FreeGB, sysVol.TotalGB, r.SystemDriveMediaType, r.IsLaptop ? "Notebook" : "Desktop", bat));
            }
            sb.AppendLine(string.Format("Segurança: AV {0} | Último Update: {1}", r.AntivirusActive ? r.AntivirusName : "Verificar", string.IsNullOrEmpty(r.LastWindowsUpdateDate) ? "N/D" : r.LastWindowsUpdateDate));
            sb.AppendLine(string.Format("Estabilidade (30d): {0} BSOD | {1} WHEA | {2} Erros Disco | {3} Dispositivos c/ erro", r.BsodCount30d, r.WheaCount30d, r.DiskErrorCount30d, r.DeviceErrors.Count));
            if (r.Findings.Count > 0)
            {
                sb.AppendLine("Principais alertas:");
                foreach (Finding f in r.Findings.Take(5))
                {
                    string tag = f.Severity == Severity.Critical ? "[CRÍTICO]" : "[ATENÇÃO]";
                    sb.AppendLine(string.Format("  - {0} {1}", tag, f.Title));
                }
            }
            sb.AppendLine("Gerado com PRD Tech Diagnóstico (@prd.tech)");
            return sb.ToString();
        }

        private static string GetEmbeddedLogoDataUri()
        {
            try
            {
                using (Stream st = Assembly.GetExecutingAssembly().GetManifestResourceStream("PRDTech.prd-logo.png"))
                {
                    if (st != null)
                    {
                        using (MemoryStream ms = new MemoryStream())
                        {
                            st.CopyTo(ms);
                            return "data:image/png;base64," + Convert.ToBase64String(ms.ToArray());
                        }
                    }
                }
            }
            catch { }
            return "";
        }

        public static string ApplyPrivacyMask(string text, DiagnosticReport r, bool anonymize)
        {
            if (!anonymize || string.IsNullOrEmpty(text)) return text;
            string result = text;
            if (!string.IsNullOrEmpty(r.UserName))
            {
                // Mascara caminhos C:\Users\<Nome> primeiro (incluindo JSON escapado \\)
                result = Regex.Replace(result, @"Users\\" + Regex.Escape(r.UserName) + @"\b", @"Users\<Usuario>", RegexOptions.IgnoreCase);
                result = Regex.Replace(result, @"Users\\\\" + Regex.Escape(r.UserName) + @"\b", @"Users\\<Usuario>", RegexOptions.IgnoreCase);
                result = Regex.Replace(result, @"\b" + Regex.Escape(r.UserName) + @"\b", "Usuario", RegexOptions.IgnoreCase);
            }
            if (!string.IsNullOrEmpty(r.ComputerName))
            {
                result = Regex.Replace(result, @"\b" + Regex.Escape(r.ComputerName) + @"\b", "PC-ANONIMO", RegexOptions.IgnoreCase);
            }
            return result;
        }

        public static string BuildJson(DiagnosticReport r, bool anonymize)
        {
            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = int.MaxValue;
            return ApplyPrivacyMask(ser.Serialize(r), r, anonymize);
        }

        public static string BuildPlainText(DiagnosticReport r, bool anonymize)
        {
            string pcName = anonymize ? "PC-ANONIMO" : r.ComputerName;
            string usrName = anonymize ? "Usuario" : r.UserName;

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("======================================================================");
            sb.AppendLine("  PRD TECH — RELATÓRIO TÉCNICO DE DIAGNÓSTICO (100% SOMENTE LEITURA)");
            sb.AppendLine("======================================================================");
            sb.AppendLine(string.Format("Versão App : PRD Tech Diagnóstico v{0}", r.AppVersion));
            sb.AppendLine(string.Format("Data/Hora  : {0}", r.CollectedAt.ToString("dd/MM/yyyy HH:mm:ss")));
            sb.AppendLine(string.Format("Computador : {0} | Usuário: {1} | Admin: {2} | Privacidade: {3}", pcName, usrName, r.IsAdmin ? "Sim" : "Não", anonymize ? "Oculto" : "Visível"));
            sb.AppendLine(string.Format("Pontuação  : {0}/100 ({1})", r.HealthScore, r.OverallLabel));
            sb.AppendLine();

            sb.AppendLine("--- 1. SISTEMA & HARDWARE ---");
            sb.AppendLine(string.Format("SO         : {0} {1} (Build {2}, {3})", r.OsCaption, r.OsDisplayVersion, r.OsBuild, r.OsArch));
            string equip = r.IsLaptop ? ("Notebook (" + r.BatterySummary + ")") : "Desktop";
            if (r.IsLaptop && r.BatteryHealthPct >= 0)
            {
                equip += string.Format(" | Saúde da Bateria: {0}% ({1}/{2} mWh{3})", r.BatteryHealthPct, r.BatteryFullChargeMWh, r.BatteryDesignMWh, r.BatteryCycleCount > 0 ? ", " + r.BatteryCycleCount + " ciclos" : "");
            }
            sb.AppendLine(string.Format("Equipamento: {0} | Uptime: {1}", equip, r.UptimeFormatted));
            sb.AppendLine(string.Format("Placa-Mãe  : {0} | BIOS: {1} ({2})", r.Motherboard, r.BiosVersion, r.BiosDate));
            sb.AppendLine(string.Format("Firmware   : {0} | Secure Boot: {1} | TPM: {2}", r.BootMode, r.SecureBootState, r.TpmState));
            sb.AppendLine(string.Format("CPU        : {0} ({1}C/{2}T, {3} MHz, Carga {4}%, Virtualização={5})", r.CpuName, r.CpuCores, r.CpuThreads, r.CpuMaxClockMHz, r.CpuLoadPct, r.VirtualizationEnabled));
            sb.AppendLine(string.Format("RAM        : {0} GB usados / {1} GB totais ({2}% em uso, {3} GB livres)", r.RamUsedGB, r.RamTotalGB, r.RamUsedPct, r.RamFreeGB));
            foreach (RamStickInfo st in r.RamSticks)
            {
                string ddr = !string.IsNullOrEmpty(st.DdrGeneration) ? (st.DdrGeneration + " ") : "";
                sb.AppendLine(string.Format("  - Slot {0}: {1}{2} GB @ {3} MHz (Nominal {4} MHz) [{5}]", st.Slot, ddr, st.CapacityGB, st.ConfiguredClockMHz, st.SpeedMHz, st.Manufacturer));
            }
            foreach (GpuInfo g in r.Gpus)
            {
                string nv = !string.IsNullOrEmpty(g.NvidiaVramTotalMB) ? string.Format(" | NVIDIA {0}°C, VRAM {1}/{2} MB", g.NvidiaTempC, g.NvidiaVramUsedMB, g.NvidiaVramTotalMB) : "";
                sb.AppendLine(string.Format("GPU        : {0} | Driver {1} ({2}) | {3}x{4} @ {5} Hz{6}", g.Name, g.DriverVersion, g.DriverDate, g.Width, g.Height, g.RefreshRateHz, nv));
            }
            if (r.MonitorCurrentHz > 0)
            {
                sb.AppendLine(string.Format("Monitor    : {0} @ {1} Hz (Máximo suportado nesta resolução: {2} Hz)", r.MonitorResolution, r.MonitorCurrentHz, r.MonitorMaxSupportedHz));
            }
            sb.AppendLine();

            sb.AppendLine("--- 2. ARMAZENAMENTO ---");
            string pfTxt = r.PagefileTotalGB < 0 ? "N/D" : (r.PagefileTotalGB == 0 ? "Desativada (0 GB)" : r.PagefileTotalGB + " GB");
            sb.AppendLine(string.Format("Disco do Sistema (C:): {0} | Hibernação: {1} | TRIM SSD: {2} | Pagefile: {3}", r.SystemDriveMediaType, r.HasHiberfil ? r.HiberfilGB + " GB" : "Desativada", r.SsdTrimState, pfTxt));
            foreach (PhysicalDiskInfo d in r.PhysicalDisks)
            {
                string smart = (!string.IsNullOrEmpty(d.SmartTempC) || !string.IsNullOrEmpty(d.SmartPowerOnHours))
                    ? string.Format(" | Temp={0}, Wear={1}, ErrosLeit={2}, Horas={3}", d.SmartTempC, d.SmartWearPct, d.SmartReadErrors, d.SmartPowerOnHours)
                    : "";
                sb.AppendLine(string.Format("  - {0} ({1} {2}, {3} GB) | Saúde: {4}{5}", d.Name, d.MediaType, d.BusType, d.SizeGB, d.HealthStatus, smart));
            }
            foreach (VolumeInfo v in r.Volumes)
            {
                sb.AppendLine(string.Format("  - Volume {0} ({1}, {2}): {3} GB livres / {4} GB totais ({5}% usado)", v.DriveLetter, v.Label, v.FileSystem, v.FreeGB, v.TotalGB, v.UsedPct));
            }
            sb.AppendLine();

            sb.AppendLine("--- 3. CONFIGURAÇÕES WINDOWS, SEGURANÇA & JOGOS ---");
            sb.AppendLine(string.Format("Antivírus: {0} ({1}) | Último Windows Update: {2}", r.AntivirusName, r.AntivirusActive ? "Ativo" : "Verificar", string.IsNullOrEmpty(r.LastWindowsUpdateDate) ? "N/D" : r.LastWindowsUpdateDate + " (" + r.DaysSinceLastUpdate + " dias atrás)"));
            sb.AppendLine(string.Format("Energia: {0} | Inicialização Rápida: {1} | Modo Jogo: {2} | GameDVR: {3} | HAGS: {4}", r.ActivePowerPlan, r.FastStartupState, r.GameModeState, r.GameDvrState, r.HagsState));
            sb.AppendLine(string.Format("Edge 2º Plano: {0} | Mouse Accel: {1} | Sensor Armaz.: {2}", r.EdgeBackgroundState, r.MouseAccelState, r.StorageSenseState));
            sb.AppendLine(string.Format("Efeitos Visuais: {0} | Animações: {1} | Transparência: {2} | ClearType: {3}", r.VisualEffectsMode, r.WindowAnimationsEnabled ? "Ativas" : "Desativadas", r.TransparencyState, r.FontSmoothingEnabled ? "Ativo" : "Desativado"));
            if (!string.IsNullOrEmpty(r.VisualEffectsGainNote))
            {
                sb.AppendLine("  Nota Visual : " + r.VisualEffectsGainNote);
            }
            sb.AppendLine(string.Format("Apps 2º Plano: {0} | Sugestões Windows: {1} | Telemetria: {2} | VBS: {3}", r.BackgroundAppsPolicy, r.WindowsSuggestionsState, r.TelemetryServiceState, r.VbsStatus));
            sb.AppendLine();

            sb.AppendLine("--- 4. SAÚDE, LOGS (30 DIAS) & DISPOSITIVOS ---");
            sb.AppendLine(string.Format("Event Log: {0}", r.EventLogNote));
            sb.AppendLine(string.Format("BSOD: {0} | WHEA: {1} | Deslig. Inesperados: {2} | GPU TDR: {3} | Erros Disco: {4}", r.BsodCount30d, r.WheaCount30d, r.UnexpectedShutdownCount30d, r.GpuTdrCount30d, r.DiskErrorCount30d));
            sb.AppendLine(string.Format("Minidumps: {0} ({1})", r.MinidumpCount, string.IsNullOrEmpty(r.LatestMinidump) ? "Nenhum" : r.LatestMinidump));
            if (r.DeviceErrors.Count == 0)
            {
                sb.AppendLine("Dispositivos com erro: Nenhum (OK)");
            }
            else
            {
                foreach (DeviceErrorInfo de in r.DeviceErrors)
                {
                    sb.AppendLine(string.Format("  - [Erro {0}] {1} ({2})", de.ErrorCode, de.Name, de.DeviceId));
                }
            }
            if (r.RecentCriticalEvents.Count > 0)
            {
                sb.AppendLine("Eventos críticos recentes:");
                foreach (EventIssueInfo ev in r.RecentCriticalEvents)
                {
                    sb.AppendLine(string.Format("  - [{0}] {1} (ID {2}): {3}", ev.Time, ev.Source, ev.EventId, ev.Message));
                }
            }
            sb.AppendLine();

            sb.AppendLine("--- 5. TOP PROCESSOS POR RAM & HOOKS ---");
            sb.AppendLine(string.Format("Total de processos: {0}", r.TotalProcessCount));
            foreach (ProcessRamInfo p in r.TopProcessesByRam)
            {
                sb.AppendLine(string.Format("  - {0,-28} ({1,2} proc): {2,8:F1} MB", p.Name, p.Count, p.RamMB));
            }
            if (r.DetectedHooks.Count > 0)
            {
                sb.AppendLine("Apps de overlay/hook/2º plano detectados:");
                foreach (HookAppInfo h in r.DetectedHooks)
                {
                    sb.AppendLine(string.Format("  - {0}: {1:F1} MB ({2})", h.Category, h.RamMB, h.Processes));
                }
            }
            sb.AppendLine();

            sb.AppendLine("--- 6. ITENS DE INICIALIZAÇÃO ---");
            foreach (StartupItemInfo si in r.StartupItems)
            {
                sb.AppendLine(string.Format("  - [{0}] {1} ({2}) => {3}", si.Enabled ? "ATIVO" : "Desat.", si.Name, si.Source, si.Command));
            }
            sb.AppendLine();

            sb.AppendLine("--- 7. OPORTUNIDADES DE LIMPEZA (MEDIÇÃO SOMENTE LEITURA) ---");
            sb.AppendLine(string.Format("Total seguro estimado: {0:F1} MB ({1:F2} GB)", r.TotalSafeCleanupMB, r.TotalSafeCleanupMB / 1024.0));
            foreach (CleanupTargetInfo c in r.CleanupTargets)
            {
                sb.AppendLine(string.Format("  - {0,-36}: {1,8:F1} MB  ({2})", c.Label, c.SizeMB, c.Path));
            }
            sb.AppendLine();

            sb.AppendLine("--- 8. INVENTÁRIO DE DEBLOAT (SOMENTE VISUALIZAÇÃO) ---");
            if (r.DetectedBloatApps.Count == 0)
            {
                sb.AppendLine("  Nenhum app OEM/trial pesado conhecido detectado.");
            }
            else
            {
                foreach (BloatAppInfo b in r.DetectedBloatApps)
                {
                    sb.AppendLine(string.Format("  - {0} [{1}] ({2})", b.Name, b.Category, b.Source));
                }
            }
            sb.AppendLine();

            sb.AppendLine("--- 9. REDE (100% LOCAL / LAN) ---");
            foreach (NetworkAdapterInfo n in r.NetworkAdapters)
            {
                string kind = string.IsNullOrEmpty(n.AdapterKind) ? "Rede" : n.AdapterKind;
                string dnsHint = string.IsNullOrEmpty(n.DnsProviderHint) ? "" : (" [" + n.DnsProviderHint + "]");
                sb.AppendLine(string.Format("  - [{0}] {1} ({2}): {3} Mbps | DNS: {4}{5}", kind, n.Name, n.Description, n.SpeedMbps, n.DnsServers, dnsHint));
            }
            if (!string.IsNullOrEmpty(r.WifiBand) || r.WifiSignalPct >= 0)
            {
                sb.AppendLine(string.Format("  Wi-Fi       : Banda {0} | Sinal: {1}", string.IsNullOrEmpty(r.WifiBand) ? "N/D" : r.WifiBand, r.WifiSignalPct >= 0 ? r.WifiSignalPct + "%" : "N/D"));
            }
            if (!string.IsNullOrEmpty(r.GatewayPingSummary))
            {
                sb.AppendLine("  Ping Roteador: " + r.GatewayPingSummary);
            }
            sb.AppendLine("  Proxy Manual : " + (r.ProxyEnabled ? "Ativado" : "Desativado"));
            sb.AppendLine();

            sb.AppendLine("--- 10. ACHADOS E RECOMENDAÇÕES (SEMÁFORO) ---");
            if (r.Findings.Count == 0)
            {
                sb.AppendLine("  Nenhum gargalo crítico ou alerta relevante encontrado!");
            }
            else
            {
                foreach (Finding f in r.Findings)
                {
                    string tag = f.Severity == Severity.Critical ? "[CRÍTICO]" : (f.Severity == Severity.Warning ? "[ATENÇÃO]" : "[OK]");
                    sb.AppendLine(string.Format("  {0} ({1}) {2}", tag, f.Category, f.Title));
                    sb.AppendLine("      Detalhe     : " + f.Detail);
                    sb.AppendLine("      Recomendação: " + f.Recommendation);
                }
            }
            sb.AppendLine();
            sb.AppendLine("PRD Tech — Tecnologia, Manutenção e Suporte | Instagram: @prd.tech");
            return ApplyPrivacyMask(sb.ToString(), r, anonymize);
        }

        public static string BuildHtml(DiagnosticReport r, bool anonymize)
        {
            string pcName = anonymize ? "PC-ANONIMO" : r.ComputerName;
            string scoreColor = r.OverallSeverity == Severity.Ok ? "#10B981" : (r.OverallSeverity == Severity.Warning ? "#F59E0B" : "#EF4444");
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("<!DOCTYPE html>");
            sb.AppendLine("<html lang=\"pt-BR\">");
            sb.AppendLine("<head>");
            sb.AppendLine("<meta charset=\"UTF-8\">");
            sb.AppendLine("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\">");
            sb.AppendLine("<title>PRD Tech — Relatório de Diagnóstico (" + Esc(pcName) + ")</title>");
            sb.AppendLine("<style>");
            sb.AppendLine(":root{--bg:#0B0B0F;--card:#14141C;--border:#262636;--purple:#8B5CF6;--text:#E5E7EB;--muted:#9CA3AF;--ok:#10B981;--warn:#F59E0B;--crit:#EF4444;}");
            sb.AppendLine("*{box-sizing:border-box;font-family:'Segoe UI',Inter,system-ui,-apple-system,sans-serif;}");
            sb.AppendLine("body{margin:0;background:var(--bg);color:var(--text);line-height:1.5;padding:24px;}");
            sb.AppendLine(".wrap{max-width:1060px;margin:0 auto;}");
            sb.AppendLine(".header{display:flex;justify-content:space-between;align-items:center;flex-wrap:wrap;gap:16px;padding:20px 24px;background:var(--card);border:1px solid var(--border);border-radius:14px;border-top:3px solid var(--purple);}");
            sb.AppendLine(".tag{font-size:11px;color:var(--muted);letter-spacing:2px;text-transform:uppercase;}");
            sb.AppendLine(".pill{display:inline-block;padding:4px 12px;border-radius:999px;font-size:12px;font-weight:700;}");
            sb.AppendLine(".pill-ok{background:#06291E;color:var(--ok);border:1px solid #10B98155;}");
            sb.AppendLine(".pill-warn{background:#2E2105;color:var(--warn);border:1px solid #F59E0B55;}");
            sb.AppendLine(".pill-crit{background:#2D0C0C;color:var(--crit);border:1px solid #EF444455;}");
            sb.AppendLine(".pill-ro{background:#1E1633;color:#C4B5FD;border:1px solid #8B5CF655;}");
            sb.AppendLine(".score-box{display:flex;align-items:center;gap:22px;margin:20px 0;padding:22px 26px;background:var(--card);border:1px solid var(--border);border-radius:14px;}");
            sb.AppendLine(".score-num{min-width:96px;height:96px;border-radius:50%;display:flex;flex-direction:column;align-items:center;justify-content:center;border:4px solid " + scoreColor + ";font-size:32px;font-weight:800;color:" + scoreColor + ";}");
            sb.AppendLine(".score-num small{font-size:11px;color:var(--muted);font-weight:600;}");
            sb.AppendLine(".grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(300px,1fr));gap:14px;margin:18px 0;}");
            sb.AppendLine(".card{background:var(--card);border:1px solid var(--border);border-radius:12px;padding:16px 18px;}");
            sb.AppendLine(".card h3{margin:0 0 6px;font-size:15px;display:flex;justify-content:space-between;align-items:center;}");
            sb.AppendLine(".card .head{font-size:16px;font-weight:700;color:#fff;margin:6px 0 4px;}");
            sb.AppendLine(".card .sub{font-size:13px;color:var(--muted);}");
            sb.AppendLine(".sec-title{margin:28px 0 12px;font-size:17px;font-weight:700;color:#fff;border-left:4px solid var(--purple);padding-left:10px;}");
            sb.AppendLine(".finding{background:var(--card);border:1px solid var(--border);border-radius:10px;padding:14px 16px;margin-bottom:10px;}");
            sb.AppendLine(".finding.crit{border-left:4px solid var(--crit);} .finding.warn{border-left:4px solid var(--warn);} .finding.ok{border-left:4px solid var(--ok);}");
            sb.AppendLine(".finding-title{font-weight:700;font-size:15px;color:#fff;margin-bottom:4px;}");
            sb.AppendLine(".finding-rec{margin-top:6px;font-size:13px;color:#C4B5FD;}");
            sb.AppendLine("table{width:100%;border-collapse:collapse;background:var(--card);border:1px solid var(--border);border-radius:10px;overflow:hidden;font-size:13px;margin-bottom:16px;}");
            sb.AppendLine("th,td{text-align:left;padding:9px 12px;border-bottom:1px solid var(--border);} th{background:#1A1A26;color:#C4B5FD;font-weight:600;}");
            sb.AppendLine(".actions{display:flex;gap:10px;flex-wrap:wrap;margin-top:10px;}");
            sb.AppendLine(".btn{display:inline-block;padding:9px 16px;border-radius:8px;text-decoration:none;font-weight:700;font-size:13px;cursor:pointer;border:none;}");
            sb.AppendLine(".btn-purple{background:var(--purple);color:#fff;} .btn-dark{background:#232334;color:#E5E7EB;border:1px solid var(--border);}");
            sb.AppendLine(".footer{margin-top:32px;padding-top:16px;border-top:1px solid var(--border);text-align:center;color:var(--muted);font-size:12px;}");
            sb.AppendLine("@media print{body{background:#fff;color:#111;padding:0;} .card,.header,.score-box,.finding,table{background:#fff;border-color:#ddd;color:#111;} .card .head,.finding-title,.sec-title{color:#111;} .no-print{display:none!important;}}");
            sb.AppendLine("</style>");
            sb.AppendLine("</head>");
            sb.AppendLine("<body><div class=\"wrap\">");

            string logoDataUri = GetEmbeddedLogoDataUri();
            string brandHtml = !string.IsNullOrEmpty(logoDataUri)
                ? "<img src=\"" + logoDataUri + "\" alt=\"PRD Tech\" style=\"height:34px;display:block;margin-bottom:4px;\">"
                : "<div style=\"font-size:24px;font-weight:800;\">PRD <span style=\"color:#8B5CF6\">TECH</span></div>";

            sb.AppendLine("<div class=\"header\">");
            sb.AppendLine("  <div>" + brandHtml + "<div class=\"tag\">TECNOLOGIA &bull; MANUTENÇÃO &bull; SUPORTE</div></div>");
            sb.AppendLine("  <div style=\"text-align:right\">");
            sb.AppendLine("    <span class=\"pill pill-ro\">100% Somente Leitura</span>");
            if (anonymize) sb.AppendLine("    <span class=\"pill pill-ok\" style=\"margin-left:6px\">Modo Privacidade</span>");
            sb.AppendLine("    <div style=\"font-size:12px;color:#9CA3AF;margin-top:6px\">" + Esc(pcName) + " &bull; " + r.CollectedAt.ToString("dd/MM/yyyy HH:mm") + " &bull; Admin: " + (r.IsAdmin ? "Sim" : "Não") + "</div>");
            sb.AppendLine("  </div>");
            sb.AppendLine("</div>");

            sb.AppendLine("<div class=\"score-box\">");
            sb.AppendLine("  <div class=\"score-num\">" + r.HealthScore + "<small>/100</small></div>");
            sb.AppendLine("  <div style=\"flex:1\">");
            sb.AppendLine("    <div style=\"font-size:20px;font-weight:800;color:#fff\">" + Esc(r.OverallLabel) + "</div>");
            sb.AppendLine("    <div style=\"font-size:13px;color:#9CA3AF;margin-top:4px\">" + Esc(r.OsCaption) + " " + Esc(r.OsDisplayVersion) + " &bull; " + Esc(r.CpuName) + " &bull; " + r.RamTotalGB + " GB RAM</div>");
            sb.AppendLine("    <div class=\"actions no-print\">");
            sb.AppendLine("      <button class=\"btn btn-purple\" onclick=\"window.print()\">Salvar / Imprimir em PDF</button>");
            sb.AppendLine("      <a class=\"btn btn-dark\" href=\"https://instagram.com/prd.tech\" target=\"_blank\">Instagram @prd.tech</a>");
            sb.AppendLine("    </div>");
            sb.AppendLine("  </div>");
            sb.AppendLine("</div>");

            sb.AppendLine("<div class=\"grid\">");
            foreach (CategorySummary c in r.Categories)
            {
                string pillCls = c.Severity == Severity.Ok ? "pill-ok" : (c.Severity == Severity.Warning ? "pill-warn" : "pill-crit");
                string pillTxt = c.Severity == Severity.Ok ? "OK" : (c.Severity == Severity.Warning ? "Atenção" : "Crítico");
                sb.AppendLine("<div class=\"card\">");
                sb.AppendLine("  <h3><span>" + Esc(c.Name) + "</span><span class=\"pill " + pillCls + "\">" + pillTxt + "</span></h3>");
                sb.AppendLine("  <div class=\"head\">" + Esc(c.Headline) + "</div>");
                sb.AppendLine("  <div class=\"sub\">" + Esc(c.Subtext) + "</div>");
                sb.AppendLine("</div>");
            }
            sb.AppendLine("</div>");

            sb.AppendLine("<div class=\"sec-title\">Pontos Encontrados &amp; Recomendações (" + r.Findings.Count + ")</div>");
            if (r.Findings.Count == 0)
            {
                sb.AppendLine("<div class=\"finding ok\"><div class=\"finding-title\">Tudo certo! Nenhum problema ou gargalo relevante foi detectado.</div></div>");
            }
            else
            {
                foreach (Finding f in r.Findings)
                {
                    string cls = f.Severity == Severity.Critical ? "crit" : (f.Severity == Severity.Warning ? "warn" : "ok");
                    string pCls = f.Severity == Severity.Critical ? "pill-crit" : (f.Severity == Severity.Warning ? "pill-warn" : "pill-ok");
                    string pTxt = f.Severity == Severity.Critical ? "Crítico" : (f.Severity == Severity.Warning ? "Atenção" : "OK");
                    sb.AppendLine("<div class=\"finding " + cls + "\">");
                    sb.AppendLine("  <div class=\"finding-title\"><span class=\"pill " + pCls + "\" style=\"margin-right:8px\">" + pTxt + "</span> " + Esc(f.Title) + " <span style=\"color:#9CA3AF;font-size:12px;font-weight:400\">(" + Esc(f.Category) + ")</span></div>");
                    sb.AppendLine("  <div style=\"font-size:13px;color:#D1D5DB\">" + Esc(f.Detail) + "</div>");
                    sb.AppendLine("  <div class=\"finding-rec\"><strong>Recomendação:</strong> " + Esc(f.Recommendation) + "</div>");
                    sb.AppendLine("</div>");
                }
            }

            sb.AppendLine("<div class=\"sec-title\">Raio-X Técnico Completo</div>");
            sb.AppendLine("<table><tr><th>Item</th><th>Detalhes Coletados</th></tr>");
            sb.AppendLine("<tr><td>Sistema Operacional</td><td>" + Esc(r.OsCaption + " " + r.OsDisplayVersion + " (Build " + r.OsBuild + ", " + r.OsArch + ")") + "</td></tr>");
            sb.AppendLine("<tr><td>Placa-Mãe &amp; BIOS</td><td>" + Esc(r.Motherboard + " | BIOS " + r.BiosVersion + " (" + r.BiosDate + ")") + "</td></tr>");
            sb.AppendLine("<tr><td>Firmware &amp; Boot</td><td>" + Esc(string.Format("Modo: {0} | Secure Boot: {1} | TPM: {2} | Inicialização Rápida: {3}", r.BootMode, r.SecureBootState, r.TpmState, r.FastStartupState)) + "</td></tr>");
            sb.AppendLine("<tr><td>Processador</td><td>" + Esc(string.Format("{0} ({1} núcleos / {2} threads, {3} MHz)", r.CpuName, r.CpuCores, r.CpuThreads, r.CpuMaxClockMHz)) + "</td></tr>");
            sb.AppendLine("<tr><td>Memória RAM</td><td>" + Esc(string.Format("{0} GB usados / {1} GB totais ({2}%) — {3} pente(s)", r.RamUsedGB, r.RamTotalGB, r.RamUsedPct, r.RamSticks.Count)) + "</td></tr>");
            if (r.IsLaptop)
            {
                string batInfo = r.BatteryHealthPct >= 0
                    ? string.Format("{0} | Saúde: {1}% ({2} / {3} mWh{4})", r.BatterySummary, r.BatteryHealthPct, r.BatteryFullChargeMWh, r.BatteryDesignMWh, r.BatteryCycleCount > 0 ? ", " + r.BatteryCycleCount + " ciclos" : "")
                    : r.BatterySummary;
                sb.AppendLine("<tr><td>Bateria (Notebook)</td><td>" + Esc(batInfo) + "</td></tr>");
            }
            foreach (GpuInfo g in r.Gpus)
            {
                sb.AppendLine("<tr><td>Placa de Vídeo</td><td>" + Esc(string.Format("{0} | Driver {1} ({2}) | {3}x{4} @ {5} Hz", g.Name, g.DriverVersion, g.DriverDate, g.Width, g.Height, g.RefreshRateHz)) + "</td></tr>");
            }
            if (r.MonitorCurrentHz > 0)
            {
                sb.AppendLine("<tr><td>Monitor (Taxa Real)</td><td>" + Esc(string.Format("{0} @ {1} Hz (Máx. suportado: {2} Hz)", r.MonitorResolution, r.MonitorCurrentHz, r.MonitorMaxSupportedHz)) + "</td></tr>");
            }
            sb.AppendLine("<tr><td>Segurança &amp; Updates</td><td>" + Esc(string.Format("Antivírus: {0} ({1}) | Último Update: {2}", r.AntivirusName, r.AntivirusActive ? "Ativo" : "Verificar", string.IsNullOrEmpty(r.LastWindowsUpdateDate) ? "N/D" : r.LastWindowsUpdateDate)) + "</td></tr>");
            sb.AppendLine("<tr><td>Energia &amp; Jogos</td><td>" + Esc(string.Format("Plano: {0} | Modo Jogo: {1} | GameDVR: {2} | HAGS: {3} | Edge 2º Plano: {4}", r.ActivePowerPlan, r.GameModeState, r.GameDvrState, r.HagsState, r.EdgeBackgroundState)) + "</td></tr>");
            string vfxDesc = string.Format("{0} (Animações: {1} | Transparência: {2} | ClearType: {3})", r.VisualEffectsMode, r.WindowAnimationsEnabled ? "On" : "Off", r.TransparencyState, r.FontSmoothingEnabled ? "On" : "Off");
            if (!string.IsNullOrEmpty(r.VisualEffectsGainNote)) vfxDesc += " — " + r.VisualEffectsGainNote;
            sb.AppendLine("<tr><td>Efeitos Visuais</td><td>" + Esc(vfxDesc) + "</td></tr>");
            string netRow = r.NetworkAdapters.Count > 0
                ? string.Join(" ; ", r.NetworkAdapters.Select(n => string.Format("{0} {1} Mbps (DNS: {2})", n.AdapterKind, n.SpeedMbps, n.DnsProviderHint)).ToArray())
                : "Nenhum adaptador ativo";
            if (!string.IsNullOrEmpty(r.WifiBand)) netRow += " | Wi-Fi: " + r.WifiBand + (r.WifiSignalPct >= 0 ? " (" + r.WifiSignalPct + "%)" : "");
            if (!string.IsNullOrEmpty(r.GatewayPingSummary)) netRow += " | Roteador: " + r.GatewayPingSummary;
            sb.AppendLine("<tr><td>Rede (LAN)</td><td>" + Esc(netRow) + "</td></tr>");
            sb.AppendLine("<tr><td>Estabilidade (30 dias)</td><td>" + Esc(string.Format("BSOD: {0} | WHEA: {1} | Deslig. Inesperados: {2} | Resets GPU: {3} | Erros Disco: {4}", r.BsodCount30d, r.WheaCount30d, r.UnexpectedShutdownCount30d, r.GpuTdrCount30d, r.DiskErrorCount30d)) + "</td></tr>");
            sb.AppendLine("</table>");

            if (r.PhysicalDisks.Count > 0 || r.Volumes.Count > 0)
            {
                sb.AppendLine("<div class=\"sec-title\">Armazenamento &amp; Volumes</div>");
                sb.AppendLine("<table><tr><th>Disco / Volume</th><th>Tipo / FS</th><th>Capacidade / Livre</th><th>Saúde / SMART</th></tr>");
                foreach (PhysicalDiskInfo d in r.PhysicalDisks)
                {
                    string sm = !string.IsNullOrEmpty(d.SmartTempC) ? (d.HealthStatus + " | " + d.SmartTempC + " | " + d.SmartPowerOnHours) : d.HealthStatus;
                    sb.AppendLine("<tr><td>" + Esc(d.Name) + "</td><td>" + Esc(d.MediaType + " " + d.BusType) + "</td><td>" + d.SizeGB + " GB</td><td>" + Esc(sm) + "</td></tr>");
                }
                foreach (VolumeInfo v in r.Volumes)
                {
                    sb.AppendLine("<tr><td>Volume " + Esc(v.DriveLetter + " " + v.Label) + "</td><td>" + Esc(v.FileSystem) + "</td><td>" + v.FreeGB + " GB livres / " + v.TotalGB + " GB (" + v.UsedPct + "% usado)</td><td>Montado</td></tr>");
                }
                sb.AppendLine("</table>");
            }

            if (r.TopProcessesByRam.Count > 0)
            {
                sb.AppendLine("<div class=\"sec-title\">Top Processos Consumindo RAM Agora</div>");
                sb.AppendLine("<table><tr><th>Processo</th><th>Instâncias</th><th>RAM (MB)</th></tr>");
                foreach (ProcessRamInfo p in r.TopProcessesByRam.Take(10))
                {
                    sb.AppendLine("<tr><td>" + Esc(p.Name) + "</td><td>" + p.Count + "</td><td>" + p.RamMB.ToString("F1") + " MB</td></tr>");
                }
                sb.AppendLine("</table>");
            }

            if (r.DetectedBloatApps.Count > 0)
            {
                sb.AppendLine("<div class=\"sec-title\">Apps Pré-instalados / OEM Detectados (Revisão de Debloat — Somente Leitura)</div>");
                sb.AppendLine("<table><tr><th>Aplicativo</th><th>Categoria</th><th>Origem</th></tr>");
                foreach (BloatAppInfo b in r.DetectedBloatApps)
                {
                    sb.AppendLine("<tr><td>" + Esc(b.Name) + "</td><td>" + Esc(b.Category) + "</td><td>" + Esc(b.Source) + "</td></tr>");
                }
                sb.AppendLine("</table>");
            }

            if (r.CleanupTargets.Count > 0)
            {
                sb.AppendLine("<div class=\"sec-title\">Espaço em Temporários e Caches (Medição Somente Leitura)</div>");
                sb.AppendLine("<table><tr><th>Categoria</th><th>Tamanho</th><th>Observação</th></tr>");
                foreach (CleanupTargetInfo c in r.CleanupTargets)
                {
                    sb.AppendLine("<tr><td>" + Esc(c.Label) + "</td><td>" + c.SizeMB.ToString("F1") + " MB</td><td>" + (c.SafeAutoNote ? "Seguro para limpeza" : "Opcional / sob avaliação") + "</td></tr>");
                }
                sb.AppendLine("</table>");
            }

            sb.AppendLine("<div class=\"footer\">PRD Tech &bull; Tecnologia, Manutenção e Suporte &bull; Instagram: @prd.tech<br>Relatório gerado em modo 100% somente leitura — nenhum arquivo ou configuração foi alterado.</div>");
            sb.AppendLine("</div></body></html>");
            return ApplyPrivacyMask(sb.ToString(), r, anonymize);
        }

        public static string BuildMarkdown(DiagnosticReport r, bool anonymize)
        {
            string pcName = anonymize ? "PC-ANONIMO" : r.ComputerName;
            string usrName = anonymize ? "Usuario" : r.UserName;

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# PRD Tech — Relatório de Diagnóstico");
            sb.AppendLine();
            sb.AppendLine("> **100% somente leitura** — nenhum arquivo, registro ou configuração foi alterado.");
            sb.AppendLine();

            sb.AppendLine("| Campo | Valor |");
            sb.AppendLine("| --- | --- |");
            sb.AppendLine(string.Format("| **Versão App** | PRD Tech Diagnóstico v{0} |", EscMd(r.AppVersion)));
            sb.AppendLine(string.Format("| **Data/Hora** | {0} |", r.CollectedAt.ToString("dd/MM/yyyy HH:mm:ss")));
            sb.AppendLine(string.Format("| **Computador** | `{0}` |", EscMdCode(pcName)));
            sb.AppendLine(string.Format("| **Usuário** | `{0}` |", EscMdCode(usrName)));
            sb.AppendLine(string.Format("| **Modo Admin** | {0} |", r.IsAdmin ? "Sim" : "Não"));
            sb.AppendLine(string.Format("| **Modo Privacidade** | {0} |", anonymize ? "Ativado (Oculto)" : "Desativado (Visível)"));
            sb.AppendLine(string.Format("| **Pontuação** | **{0}/100** ({1} — {2}) |", r.HealthScore, FormatSeverityMd(r.OverallSeverity), EscMd(r.OverallLabel)));
            sb.AppendLine();

            if (r.Categories.Count > 0)
            {
                sb.AppendLine("## Resumo por Categoria");
                sb.AppendLine();
                sb.AppendLine("| Categoria | Status | Resumo | Detalhe |");
                sb.AppendLine("| --- | --- | --- | --- |");
                foreach (CategorySummary c in r.Categories)
                {
                    sb.AppendLine(string.Format("| {0} | {1} | {2} | {3} |",
                        EscMd(c.Name), FormatSeverityMd(c.Severity), EscMd(c.Headline), EscMd(c.Subtext)));
                }
                sb.AppendLine();
            }

            sb.AppendLine(string.Format("## Pontos Encontrados & Recomendações ({0})", r.Findings.Count));
            sb.AppendLine();
            if (r.Findings.Count == 0)
            {
                sb.AppendLine("🟢 Nenhum gargalo crítico ou alerta relevante encontrado!");
            }
            else
            {
                foreach (Finding f in r.Findings)
                {
                    sb.AppendLine(string.Format("### {0} — {1} ({2})", FormatSeverityMd(f.Severity), EscMd(f.Title), EscMd(f.Category)));
                    sb.AppendLine();
                    sb.AppendLine("- **Detalhe:** " + EscMd(f.Detail));
                    sb.AppendLine("- **Recomendação:** " + EscMd(f.Recommendation));
                    sb.AppendLine();
                }
            }
            sb.AppendLine();

            sb.AppendLine("## 1. Sistema & Hardware");
            sb.AppendLine();
            string equip = r.IsLaptop ? ("Notebook (" + r.BatterySummary + ")") : "Desktop";
            if (r.IsLaptop && r.BatteryHealthPct >= 0)
            {
                equip += string.Format(" | Saúde da Bateria: {0}% ({1}/{2} mWh{3})", r.BatteryHealthPct, r.BatteryFullChargeMWh, r.BatteryDesignMWh, r.BatteryCycleCount > 0 ? ", " + r.BatteryCycleCount + " ciclos" : "");
            }
            sb.AppendLine("| Item | Detalhes |");
            sb.AppendLine("| --- | --- |");
            sb.AppendLine(string.Format("| **SO** | {0} |", EscMd(string.Format("{0} {1} (Build {2}, {3})", r.OsCaption, r.OsDisplayVersion, r.OsBuild, r.OsArch))));
            sb.AppendLine(string.Format("| **Equipamento / Uptime** | {0} |", EscMd(string.Format("{0} | Uptime: {1}", equip, r.UptimeFormatted))));
            sb.AppendLine(string.Format("| **Placa-Mãe & BIOS** | {0} |", EscMd(string.Format("{0} | BIOS: {1} ({2})", r.Motherboard, r.BiosVersion, r.BiosDate))));
            sb.AppendLine(string.Format("| **Firmware** | {0} |", EscMd(string.Format("{0} | Secure Boot: {1} | TPM: {2}", r.BootMode, r.SecureBootState, r.TpmState))));
            sb.AppendLine(string.Format("| **CPU** | {0} |", EscMd(string.Format("{0} ({1}C/{2}T, {3} MHz, Carga {4}%, Virtualização={5})", r.CpuName, r.CpuCores, r.CpuThreads, r.CpuMaxClockMHz, r.CpuLoadPct, r.VirtualizationEnabled))));
            sb.AppendLine(string.Format("| **RAM** | {0} |", EscMd(string.Format("{0} GB usados / {1} GB totais ({2}% em uso, {3} GB livres)", r.RamUsedGB, r.RamTotalGB, r.RamUsedPct, r.RamFreeGB))));
            if (r.MonitorCurrentHz > 0)
            {
                sb.AppendLine(string.Format("| **Monitor** | {0} |", EscMd(string.Format("{0} @ {1} Hz (Máximo suportado nesta resolução: {2} Hz)", r.MonitorResolution, r.MonitorCurrentHz, r.MonitorMaxSupportedHz))));
            }
            sb.AppendLine();

            if (r.RamSticks.Count > 0)
            {
                sb.AppendLine("### Pentes de RAM");
                sb.AppendLine();
                sb.AppendLine("| Slot | Tipo | Capacidade | Clock Atual | Clock Nominal | Fabricante |");
                sb.AppendLine("| --- | --- | --- | --- | --- | --- |");
                foreach (RamStickInfo st in r.RamSticks)
                {
                    sb.AppendLine(string.Format("| {0} | {1} | {2} GB | {3} MHz | {4} MHz | {5} |",
                        EscMd(st.Slot), EscMd(string.IsNullOrEmpty(st.DdrGeneration) ? "N/D" : st.DdrGeneration), st.CapacityGB, st.ConfiguredClockMHz, st.SpeedMHz, EscMd(st.Manufacturer)));
                }
                sb.AppendLine();
            }

            if (r.Gpus.Count > 0)
            {
                sb.AppendLine("### Placas de Vídeo (GPU)");
                sb.AppendLine();
                sb.AppendLine("| GPU | Driver | Resolução / Hz | Extras |");
                sb.AppendLine("| --- | --- | --- | --- |");
                foreach (GpuInfo g in r.Gpus)
                {
                    string nv = !string.IsNullOrEmpty(g.NvidiaVramTotalMB)
                        ? string.Format("NVIDIA {0}°C, VRAM {1}/{2} MB", g.NvidiaTempC, g.NvidiaVramUsedMB, g.NvidiaVramTotalMB)
                        : "—";
                    sb.AppendLine(string.Format("| {0} | {1} ({2}) | {3}x{4} @ {5} Hz | {6} |",
                        EscMd(g.Name), EscMd(g.DriverVersion), EscMd(g.DriverDate), g.Width, g.Height, g.RefreshRateHz, EscMd(nv)));
                }
                sb.AppendLine();
            }

            sb.AppendLine("## 2. Armazenamento");
            sb.AppendLine();
            string pfTxt = r.PagefileTotalGB < 0 ? "N/D" : (r.PagefileTotalGB == 0 ? "Desativada (0 GB)" : r.PagefileTotalGB + " GB");
            sb.AppendLine(string.Format("- **Disco do Sistema (C:):** {0} | **Hibernação:** {1} | **TRIM SSD:** {2} | **Pagefile:** {3}",
                EscMd(r.SystemDriveMediaType), r.HasHiberfil ? r.HiberfilGB + " GB" : "Desativada", EscMd(r.SsdTrimState), EscMd(pfTxt)));
            sb.AppendLine();
            if (r.PhysicalDisks.Count > 0)
            {
                sb.AppendLine("### Discos Físicos");
                sb.AppendLine();
                sb.AppendLine("| Disco | Tipo / Interface | Capacidade | Saúde | SMART |");
                sb.AppendLine("| --- | --- | --- | --- | --- |");
                foreach (PhysicalDiskInfo d in r.PhysicalDisks)
                {
                    string smart = (!string.IsNullOrEmpty(d.SmartTempC) || !string.IsNullOrEmpty(d.SmartPowerOnHours))
                        ? string.Format("Temp={0}, Wear={1}, ErrosLeit={2}, Horas={3}", d.SmartTempC, d.SmartWearPct, d.SmartReadErrors, d.SmartPowerOnHours)
                        : "—";
                    sb.AppendLine(string.Format("| {0} | {1} {2} | {3} GB | {4} | {5} |",
                        EscMd(d.Name), EscMd(d.MediaType), EscMd(d.BusType), d.SizeGB, EscMd(d.HealthStatus), EscMd(smart)));
                }
                sb.AppendLine();
            }
            if (r.Volumes.Count > 0)
            {
                sb.AppendLine("### Volumes");
                sb.AppendLine();
                sb.AppendLine("| Unidade | Rótulo | Sistema de Arquivos | Livre / Total | Uso |");
                sb.AppendLine("| --- | --- | --- | --- | --- |");
                foreach (VolumeInfo v in r.Volumes)
                {
                    sb.AppendLine(string.Format("| {0} | {1} | {2} | {3} GB / {4} GB | {5}% |",
                        EscMd(v.DriveLetter), EscMd(v.Label), EscMd(v.FileSystem), v.FreeGB, v.TotalGB, v.UsedPct));
                }
                sb.AppendLine();
            }

            sb.AppendLine("## 3. Configurações Windows, Segurança & Jogos");
            sb.AppendLine();
            sb.AppendLine("| Item | Estado |");
            sb.AppendLine("| --- | --- |");
            sb.AppendLine(string.Format("| **Antivírus** | {0} ({1}) |", EscMd(r.AntivirusName), r.AntivirusActive ? "Ativo" : "Verificar"));
            sb.AppendLine(string.Format("| **Último Windows Update** | {0} |", EscMd(string.IsNullOrEmpty(r.LastWindowsUpdateDate) ? "N/D" : r.LastWindowsUpdateDate + " (" + r.DaysSinceLastUpdate + " dias atrás)")));
            sb.AppendLine(string.Format("| **Energia & Inicialização** | Plano: {0} \\| Inicialização Rápida: {1} |", EscMd(r.ActivePowerPlan), EscMd(r.FastStartupState)));
            sb.AppendLine(string.Format("| **Jogos & GPU** | Modo Jogo: {0} \\| GameDVR: {1} \\| HAGS: {2} |", EscMd(r.GameModeState), EscMd(r.GameDvrState), EscMd(r.HagsState)));
            sb.AppendLine(string.Format("| **Edge 2º Plano / Mouse / Sensor Armaz.** | Edge: {0} \\| Mouse Accel: {1} \\| Sensor: {2} |", EscMd(r.EdgeBackgroundState), EscMd(r.MouseAccelState), EscMd(r.StorageSenseState)));
            string vfxText = string.Format("{0} | Animações: {1} | Transparência: {2} | ClearType: {3}", r.VisualEffectsMode, r.WindowAnimationsEnabled ? "Ativas" : "Desativadas", r.TransparencyState, r.FontSmoothingEnabled ? "Ativo" : "Desativado");
            if (!string.IsNullOrEmpty(r.VisualEffectsGainNote)) vfxText += " — " + r.VisualEffectsGainNote;
            sb.AppendLine(string.Format("| **Efeitos Visuais** | {0} |", EscMd(vfxText)));
            sb.AppendLine(string.Format("| **Apps 2º Plano / Sugestões / Telemetria / VBS** | Apps: {0} \\| Sugestões: {1} \\| Telemetria: {2} \\| VBS: {3} |",
                EscMd(r.BackgroundAppsPolicy), EscMd(r.WindowsSuggestionsState), EscMd(r.TelemetryServiceState), EscMd(r.VbsStatus)));
            sb.AppendLine();

            sb.AppendLine("## 4. Saúde, Logs (30 dias) & Dispositivos");
            sb.AppendLine();
            sb.AppendLine("- **Event Log:** " + EscMd(r.EventLogNote));
            sb.AppendLine(string.Format("- **Contadores (30d):** BSOD: **{0}** | WHEA: **{1}** | Deslig. Inesperados: **{2}** | GPU TDR: **{3}** | Erros Disco: **{4}**",
                r.BsodCount30d, r.WheaCount30d, r.UnexpectedShutdownCount30d, r.GpuTdrCount30d, r.DiskErrorCount30d));
            sb.AppendLine(string.Format("- **Minidumps:** {0} (`{1}`)", r.MinidumpCount, EscMdCode(string.IsNullOrEmpty(r.LatestMinidump) ? "Nenhum" : r.LatestMinidump)));
            sb.AppendLine();
            if (r.DeviceErrors.Count == 0)
            {
                sb.AppendLine("- **Dispositivos com erro:** Nenhum (OK)");
            }
            else
            {
                sb.AppendLine("### Dispositivos com Erro");
                sb.AppendLine();
                sb.AppendLine("| Código | Dispositivo | ID |");
                sb.AppendLine("| --- | --- | --- |");
                foreach (DeviceErrorInfo de in r.DeviceErrors)
                {
                    sb.AppendLine(string.Format("| {0} | {1} | `{2}` |", de.ErrorCode, EscMd(de.Name), EscMdCode(de.DeviceId)));
                }
            }
            sb.AppendLine();
            if (r.RecentCriticalEvents.Count > 0)
            {
                sb.AppendLine("### Eventos Críticos Recentes");
                sb.AppendLine();
                sb.AppendLine("| Data/Hora | Origem | Event ID | Mensagem |");
                sb.AppendLine("| --- | --- | --- | --- |");
                foreach (EventIssueInfo ev in r.RecentCriticalEvents)
                {
                    sb.AppendLine(string.Format("| {0} | {1} | {2} | {3} |", EscMd(ev.Time), EscMd(ev.Source), ev.EventId, EscMd(ev.Message)));
                }
                sb.AppendLine();
            }

            sb.AppendLine("## 5. Top Processos por RAM & Hooks");
            sb.AppendLine();
            sb.AppendLine(string.Format("- **Total de processos:** {0}", r.TotalProcessCount));
            sb.AppendLine();
            if (r.TopProcessesByRam.Count > 0)
            {
                sb.AppendLine("| Processo | Instâncias | RAM (MB) |");
                sb.AppendLine("| --- | --- | --- |");
                foreach (ProcessRamInfo p in r.TopProcessesByRam)
                {
                    sb.AppendLine(string.Format("| `{0}` | {1} | {2:F1} MB |", EscMdCode(p.Name), p.Count, p.RamMB));
                }
                sb.AppendLine();
            }
            if (r.DetectedHooks.Count > 0)
            {
                sb.AppendLine("### Apps de Overlay / Hook / 2º Plano Detectados");
                sb.AppendLine();
                sb.AppendLine("| Categoria | RAM (MB) | Processos |");
                sb.AppendLine("| --- | --- | --- |");
                foreach (HookAppInfo h in r.DetectedHooks)
                {
                    sb.AppendLine(string.Format("| {0} | {1:F1} MB | {2} |", EscMd(h.Category), h.RamMB, EscMd(h.Processes)));
                }
                sb.AppendLine();
            }

            sb.AppendLine("## 6. Itens de Inicialização");
            sb.AppendLine();
            if (r.StartupItems.Count == 0)
            {
                sb.AppendLine("Nenhum item de inicialização encontrado.");
            }
            else
            {
                sb.AppendLine("| Status | Nome | Origem | Comando |");
                sb.AppendLine("| --- | --- | --- | --- |");
                foreach (StartupItemInfo si in r.StartupItems)
                {
                    string cmdMd = string.IsNullOrEmpty(si.Command) ? "—" : ("`" + EscMdCode(si.Command) + "`");
                    sb.AppendLine(string.Format("| {0} | {1} | {2} | {3} |",
                        si.Enabled ? "ATIVO" : "Desat.", EscMd(si.Name), EscMd(si.Source), cmdMd));
                }
            }
            sb.AppendLine();

            sb.AppendLine("## 7. Oportunidades de Limpeza (Medição Somente Leitura)");
            sb.AppendLine();
            sb.AppendLine(string.Format("- **Total seguro estimado:** {0:F1} MB ({1:F2} GB)", r.TotalSafeCleanupMB, r.TotalSafeCleanupMB / 1024.0));
            sb.AppendLine();
            if (r.CleanupTargets.Count > 0)
            {
                sb.AppendLine("| Categoria | Tamanho | Caminho | Observação |");
                sb.AppendLine("| --- | --- | --- | --- |");
                foreach (CleanupTargetInfo c in r.CleanupTargets)
                {
                    sb.AppendLine(string.Format("| {0} | {1:F1} MB | `{2}` | {3} |",
                        EscMd(c.Label), c.SizeMB, EscMdCode(c.Path), c.SafeAutoNote ? "Seguro para limpeza" : "Opcional / sob avaliação"));
                }
                sb.AppendLine();
            }

            sb.AppendLine("## 8. Inventário de Debloat (Somente Visualização)");
            sb.AppendLine();
            if (r.DetectedBloatApps.Count == 0)
            {
                sb.AppendLine("Nenhum app OEM/trial pesado conhecido detectado.");
            }
            else
            {
                sb.AppendLine("| Aplicativo | Categoria | Origem |");
                sb.AppendLine("| --- | --- | --- |");
                foreach (BloatAppInfo b in r.DetectedBloatApps)
                {
                    sb.AppendLine(string.Format("| {0} | {1} | {2} |", EscMd(b.Name), EscMd(b.Category), EscMd(b.Source)));
                }
            }
            sb.AppendLine();

            sb.AppendLine("## 9. Rede (100% Local / LAN)");
            sb.AppendLine();
            if (r.NetworkAdapters.Count > 0)
            {
                sb.AppendLine("| Tipo | Adaptador | Descrição | Velocidade | DNS |");
                sb.AppendLine("| --- | --- | --- | --- | --- |");
                foreach (NetworkAdapterInfo n in r.NetworkAdapters)
                {
                    string kind = string.IsNullOrEmpty(n.AdapterKind) ? "Rede" : n.AdapterKind;
                    string dns = n.DnsServers + (string.IsNullOrEmpty(n.DnsProviderHint) ? "" : (" [" + n.DnsProviderHint + "]"));
                    sb.AppendLine(string.Format("| {0} | {1} | {2} | {3} Mbps | {4} |",
                        EscMd(kind), EscMd(n.Name), EscMd(n.Description), n.SpeedMbps, EscMd(dns)));
                }
                sb.AppendLine();
            }
            else
            {
                sb.AppendLine("- Nenhum adaptador ativo.");
            }
            if (!string.IsNullOrEmpty(r.WifiBand) || r.WifiSignalPct >= 0)
            {
                sb.AppendLine(string.Format("- **Wi-Fi:** Banda {0} | Sinal: {1}",
                    EscMd(string.IsNullOrEmpty(r.WifiBand) ? "N/D" : r.WifiBand), r.WifiSignalPct >= 0 ? r.WifiSignalPct + "%" : "N/D"));
            }
            if (!string.IsNullOrEmpty(r.GatewayPingSummary))
            {
                sb.AppendLine("- **Ping Roteador:** " + EscMd(r.GatewayPingSummary));
            }
            sb.AppendLine("- **Proxy Manual:** " + (r.ProxyEnabled ? "Ativado" : "Desativado"));
            sb.AppendLine();

            sb.AppendLine("---");
            sb.AppendLine("PRD Tech — Tecnologia, Manutenção e Suporte | Instagram: [@prd.tech](https://instagram.com/prd.tech)");
            return ApplyPrivacyMask(sb.ToString(), r, anonymize);
        }

        public static string ExportMarkdownFile(DiagnosticReport r, string targetMdPath, bool anonymize)
        {
            File.WriteAllText(targetMdPath, BuildMarkdown(r, anonymize), Encoding.UTF8);
            return targetMdPath;
        }

        public static string SaveHtmlTemp(DiagnosticReport r, bool anonymize)
        {
            string stamp = r.CollectedAt.ToString("yyyyMMdd_HHmm");
            string safePc = anonymize ? "Anonimo" : Sanitize(r.ComputerName);
            string path = Path.Combine(Path.GetTempPath(), string.Format("Relatorio_PRD_Tech_{0}_{1}.html", safePc, stamp));
            File.WriteAllText(path, BuildHtml(r, anonymize), Encoding.UTF8);
            return path;
        }

        public static string ExportZipPackage(DiagnosticReport r, string targetZipPath, bool anonymize)
        {
            string tmpDir = Path.Combine(Path.GetTempPath(), "PRDTech_ZipStage_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmpDir);
            try
            {
                File.WriteAllText(Path.Combine(tmpDir, "Relatorio_Visual_PRD_Tech.html"), BuildHtml(r, anonymize), Encoding.UTF8);
                File.WriteAllText(Path.Combine(tmpDir, "relatorio_tecnico_completo.txt"), BuildPlainText(r, anonymize), Encoding.UTF8);
                File.WriteAllText(Path.Combine(tmpDir, "relatorio_diagnostico.md"), BuildMarkdown(r, anonymize), Encoding.UTF8);
                File.WriteAllText(Path.Combine(tmpDir, "diagnostico_estruturado.json"), BuildJson(r, anonymize), Encoding.UTF8);

                if (File.Exists(targetZipPath)) File.Delete(targetZipPath);
                ZipFile.CreateFromDirectory(tmpDir, targetZipPath, CompressionLevel.Optimal, false);
                return targetZipPath;
            }
            finally
            {
                try { Directory.Delete(tmpDir, true); } catch { }
            }
        }

        internal static string Sanitize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "PC";
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s;
        }

        private static string FormatSeverityMd(Severity sev)
        {
            if (sev == Severity.Critical) return "🔴 Crítico";
            if (sev == Severity.Warning) return "🟡 Atenção";
            return "🟢 OK";
        }

        private static string EscMd(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("\r\n", " ").Replace("\r", " ").Replace("\n", " ").Replace("|", "\\|").Trim();
        }

        private static string EscMdCode(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return EscMd(s).Replace("`", "'");
        }

        private static string Esc(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
        }
    }
}
