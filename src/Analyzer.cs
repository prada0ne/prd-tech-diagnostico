using System;
using System.Collections.Generic;
using System.Linq;

namespace PRDTech.Diagnostico
{
    public static class Analyzer
    {
        public static void Analyze(DiagnosticReport r)
        {
            r.Findings.Clear();
            r.Categories.Clear();
            int score = 100;

            // --- 1. HARDWARE, BATERIA & DRIVERS ---
            Severity hwSev = Severity.Ok;
            int hwIssues = 0;

            if (r.RamSticks.Count == 1 && r.RamTotalGB <= 16)
            {
                AddFinding(r, "Hardware", "Memória RAM em Single Channel (1 pente)",
                    string.Format("Foi detectado apenas 1 pente de {0} GB. Em Dual Channel (2 pentes), o sistema e jogos ganham largura de banda significativa.", r.RamSticks[0].CapacityGB),
                    "Considere adicionar um segundo pente compatível para ativar Dual Channel.", Severity.Warning);
                hwSev = MaxSev(hwSev, Severity.Warning); hwIssues++; score -= 5;
            }

            if (r.RamSticks.Count > 0)
            {
                bool belowRated = r.RamSticks.Any(s => s.ConfiguredClockMHz > 0 && s.SpeedMHz > 0 && s.ConfiguredClockMHz < s.SpeedMHz);
                int minClock = r.RamSticks.Where(s => s.ConfiguredClockMHz > 0).Select(s => s.ConfiguredClockMHz).DefaultIfEmpty(0).Min();
                string ddr = r.RamSticks.Select(s => s.DdrGeneration).FirstOrDefault(g => !string.IsNullOrEmpty(g)) ?? "";
                bool ddr4Base = (ddr == "DDR4" || string.IsNullOrEmpty(ddr)) && minClock > 0 && minClock <= 2400;
                bool ddr5Base = (ddr == "DDR5") && minClock > 0 && minClock <= 4800;

                if (belowRated || ddr4Base || ddr5Base)
                {
                    string ddrLabel = string.IsNullOrEmpty(ddr) ? "RAM" : ddr;
                    AddFinding(r, "Hardware", string.Format("{0} rodando em clock básico ({1} MHz — possível XMP/EXPO desativado)", ddrLabel, minClock),
                        string.Format("Os módulos de memória estão operando em {0} MHz, abaixo do potencial típico de perfis XMP/DOCP/EXPO na BIOS.", minClock),
                        "Verificar na BIOS se o perfil XMP / DOCP / EXPO está disponível (pode melhorar estabilidade de FPS e fluidez em 10–25%).", Severity.Warning);
                    hwSev = MaxSev(hwSev, Severity.Warning); hwIssues++; score -= 4;
                }
            }

            if (r.BootMode == "Legacy (BIOS)")
            {
                AddFinding(r, "Hardware", "Sistema em modo Legacy (BIOS) em vez de UEFI",
                    "O modo Legacy/MBR limita recursos modernos como Windows 11 oficial, Secure Boot, Resizable BAR e inicialização mais rápida.",
                    "Em uma futura manutenção/formatação, recomenda-se migrar para UEFI + GPT.", Severity.Warning);
                hwSev = MaxSev(hwSev, Severity.Warning); hwIssues++; score -= 4;
            }
            else if (r.SecureBootState == "Desativado")
            {
                AddFinding(r, "Hardware", "Secure Boot desativado na BIOS/UEFI",
                    "O Secure Boot protege a inicialização do Windows e hoje é exigido por anti-cheats modernos (Valorant/Vanguard, FACEIT, EA Anticheat).",
                    "Ativar Secure Boot na BIOS se pretende usar Windows 11 ou jogos competitivos com anti-cheat.", Severity.Warning);
                hwSev = MaxSev(hwSev, Severity.Warning); hwIssues++; score -= 2;
            }

            if (r.BiosAgeYears >= 3)
            {
                AddFinding(r, "Hardware", string.Format("BIOS da placa-mãe antiga (~{0} anos — {1})", r.BiosAgeYears, r.BiosDate),
                    string.Format("A BIOS versão {0} é de {1}. Versões antigas podem perder correções de segurança, compatibilidade de RAM e microcode de CPU.", r.BiosVersion, r.BiosDate),
                    "Avaliar atualização da BIOS somente pelo site oficial do fabricante (com nobreak/energia estável).", Severity.Warning);
                hwSev = MaxSev(hwSev, Severity.Warning); hwIssues++; score -= 2;
            }

            GpuInfo primaryGpu = r.Gpus.FirstOrDefault(g => g.Width > 0) ?? r.Gpus.FirstOrDefault();
            if (r.HasBasicDisplayAdapter)
            {
                AddFinding(r, "Hardware", "Driver de vídeo não instalado (Adaptador Básico da Microsoft)",
                    "O Windows está usando o driver genérico básico, o que impede aceleração gráfica, jogos e resolução/Hz corretos.",
                    "Instalar o driver oficial da placa de vídeo (NVIDIA, AMD ou Intel) imediatamente.", Severity.Critical);
                hwSev = MaxSev(hwSev, Severity.Critical); hwIssues++; score -= 15;
            }
            else if (primaryGpu != null && primaryGpu.DriverAgeMonths >= 14)
            {
                AddFinding(r, "Hardware", string.Format("Driver de vídeo antigo ({0})", primaryGpu.DriverDate),
                    string.Format("A GPU {0} está com driver de aproximadamente {1} meses atrás ({2}).", primaryGpu.Name, primaryGpu.DriverAgeMonths, primaryGpu.DriverVersion),
                    "Atualizar o driver de vídeo diretamente pelo site oficial (NVIDIA/AMD/Intel).", Severity.Warning);
                hwSev = MaxSev(hwSev, Severity.Warning); hwIssues++; score -= 6;
            }

            if (r.IsLaptop && r.BatteryHealthPct >= 0)
            {
                string cyc = r.BatteryCycleCount > 0 ? string.Format(" ({0} ciclos)", r.BatteryCycleCount) : "";
                if (r.BatteryHealthPct < 60.0)
                {
                    AddFinding(r, "Hardware", string.Format("Bateria do notebook com desgaste acentuado ({0}% de vida útil)", r.BatteryHealthPct),
                        string.Format("A capacidade máxima atual ({0} mWh) está bem abaixo da capacidade de fábrica ({1} mWh){2}.", r.BatteryFullChargeMWh, r.BatteryDesignMWh, cyc),
                        "Avaliar substituição da bateria se a autonomia fora da tomada estiver muito curta.", Severity.Critical);
                    hwSev = MaxSev(hwSev, Severity.Critical); hwIssues++; score -= 10;
                }
                else if (r.BatteryHealthPct < 80.0)
                {
                    AddFinding(r, "Hardware", string.Format("Bateria do notebook com desgaste moderado ({0}% de vida útil)", r.BatteryHealthPct),
                        string.Format("Capacidade atual de {0} mWh frente aos {1} mWh originais de fábrica{2}.", r.BatteryFullChargeMWh, r.BatteryDesignMWh, cyc),
                        "Desgaste natural de uso; evitar manter o notebook sempre em temperaturas altas ajuda a preservá-la.", Severity.Warning);
                    hwSev = MaxSev(hwSev, Severity.Warning); hwIssues++; score -= 3;
                }
            }

            if (r.DeviceErrors.Count > 0)
            {
                string nomes = string.Join(", ", r.DeviceErrors.Take(3).Select(d => d.Name + " (Cód." + d.ErrorCode + ")").ToArray());
                AddFinding(r, "Hardware", string.Format("{0} dispositivo(s) com erro de driver", r.DeviceErrors.Count),
                    "Foram encontrados dispositivos com alerta no Gerenciador de Dispositivos: " + nomes,
                    "Instalar os drivers oficiais da placa-mãe/chipset para eliminar conflitos.", Severity.Warning);
                hwSev = MaxSev(hwSev, Severity.Warning); hwIssues++; score -= 6;
            }

            string hwHead = !string.IsNullOrEmpty(r.CpuName) ? ShortCpu(r.CpuName) : "Hardware verificado";
            string batTag = (r.IsLaptop && r.BatteryHealthPct >= 0) ? string.Format(" | Bateria {0}%", r.BatteryHealthPct) : "";
            string hwSub = primaryGpu != null
                ? string.Format("{0} | {1} GB RAM{2}", primaryGpu.Name, Math.Round(r.RamTotalGB, 0), batTag)
                : string.Format("{0} GB RAM{1}", Math.Round(r.RamTotalGB, 0), batTag);
            r.Categories.Add(new CategorySummary { Name = "Hardware & Drivers", Icon = "CPU", Headline = hwHead, Subtext = hwSub, Severity = hwSev, IssueCount = hwIssues });

            // --- 2. ARMAZENAMENTO & ESPAÇO ---
            Severity stSev = Severity.Ok;
            int stIssues = 0;

            if (!string.IsNullOrEmpty(r.SystemDriveMediaType) && r.SystemDriveMediaType.IndexOf("HDD", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                AddFinding(r, "Armazenamento", "Windows instalado em HD mecânico (HDD)",
                    "O disco principal do Windows é um HD mecânico, que é o maior gargalo de lentidão para ligar o PC e abrir programas.",
                    "Um upgrade para SSD SATA ou NVMe traz o maior salto de velocidade possível.", Severity.Critical);
                stSev = MaxSev(stSev, Severity.Critical); stIssues++; score -= 18;
            }

            VolumeInfo sysVol = r.Volumes.FirstOrDefault(v => v.DriveLetter.Equals("C:", StringComparison.OrdinalIgnoreCase));
            if (sysVol != null)
            {
                if (sysVol.UsedPct >= 88 || sysVol.FreeGB < 18)
                {
                    AddFinding(r, "Armazenamento", string.Format("Disco C: quase cheio ({0}% usado, {1} GB livres)", sysVol.UsedPct, sysVol.FreeGB),
                        "Pouco espaço livre no disco principal deixa o Windows lento, trava atualizações e prejudica o desempenho do SSD.",
                        "Liberar espaço imediatamente (temporários + revisão de arquivos grandes).", Severity.Critical);
                    stSev = MaxSev(stSev, Severity.Critical); stIssues++; score -= 14;
                }
                else if (sysVol.UsedPct >= 78)
                {
                    AddFinding(r, "Armazenamento", string.Format("Espaço em C: em zona de atenção ({0}% usado)", sysVol.UsedPct),
                        string.Format("Restam {0} GB livres de {1} GB no disco principal.", sysVol.FreeGB, sysVol.TotalGB),
                        "Fazer limpeza segura de temporários e manter pelo menos 20% livres.", Severity.Warning);
                    stSev = MaxSev(stSev, Severity.Warning); stIssues++; score -= 6;
                }
            }

            if (r.TotalSafeCleanupMB >= 1024)
            {
                AddFinding(r, "Armazenamento", string.Format("{0:F1} GB de arquivos temporários acumulando espaço", r.TotalSafeCleanupMB / 1024.0),
                    "Foram detectados arquivos temporários, caches antigos ou relatórios de falha seguros para limpar (sem tocar na pasta Downloads).",
                    "Realizar limpeza segura de temporários e ativar o Sensor de Armazenamento.", Severity.Warning);
                stSev = MaxSev(stSev, Severity.Warning); stIssues++; score -= 4;
            }

            if (r.HasHiberfil && !r.IsLaptop && r.HiberfilGB >= 2.0)
            {
                AddFinding(r, "Armazenamento", string.Format("Arquivo de hibernação ocupando {0} GB em Desktop", r.HiberfilGB),
                    "Em computadores de mesa (Desktop), a hibernação raramente é usada e ocupa vários GB fixos no disco C:.",
                    "Desativar a hibernação libera esse espaço imediatamente com segurança.", Severity.Warning);
                stSev = MaxSev(stSev, Severity.Warning); stIssues++; score -= 2;
            }

            foreach (PhysicalDiskInfo d in r.PhysicalDisks)
            {
                if (d.HealthStatus == "Critico" || d.HealthStatus == "Aviso")
                {
                    AddFinding(r, "Armazenamento", string.Format("Alerta de saúde SMART no disco {0}", d.Name),
                        string.Format("O Windows reportou status '{0}' para este disco físico.", d.HealthStatus),
                        "Fazer backup urgente dos arquivos importantes e avaliar substituição do disco.", Severity.Critical);
                    stSev = MaxSev(stSev, Severity.Critical); stIssues++; score -= 20;
                }
            }

            if (r.SsdTrimState == "Desativado" && !string.IsNullOrEmpty(r.SystemDriveMediaType) && r.SystemDriveMediaType.IndexOf("SSD", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                AddFinding(r, "Armazenamento", "Comando TRIM desativado em SSD",
                    "Sem o TRIM ativo, o SSD perde velocidade de escrita ao longo do tempo e sofre maior desgaste desnecessário.",
                    "Reativar o TRIM do Windows (fsutil behavior set DisableDeleteNotify 0).", Severity.Warning);
                stSev = MaxSev(stSev, Severity.Warning); stIssues++; score -= 5;
            }

            if (r.PagefileTotalGB == 0)
            {
                AddFinding(r, "Armazenamento", "Memória Virtual (Pagefile) desativada",
                    "Desativar completamente o arquivo de paginação pode causar fechamentos súbitos em jogos e programas pesados, mesmo com RAM sobrando.",
                    "Manter o Pagefile gerenciado automaticamente pelo Windows.", Severity.Warning);
                stSev = MaxSev(stSev, Severity.Warning); stIssues++; score -= 5;
            }

            string stHead = sysVol != null ? string.Format("C: {0} GB livres ({1}% livre)", sysVol.FreeGB, Math.Round(100 - sysVol.UsedPct, 0)) : "Armazenamento verificado";
            string stSub = !string.IsNullOrEmpty(r.SystemDriveMediaType) ? "Sistema em " + r.SystemDriveMediaType : string.Format("{0} disco(s) detectado(s)", r.PhysicalDisks.Count);
            r.Categories.Add(new CategorySummary { Name = "Armazenamento", Icon = "SSD", Headline = stHead, Subtext = stSub, Severity = stSev, IssueCount = stIssues });

            // --- 3. MEMÓRIA RAM & PROCESSOS ---
            Severity ramSev = Severity.Ok;
            int ramIssues = 0;

            if (r.RamUsedPct >= 82)
            {
                AddFinding(r, "Memória & Processos", string.Format("Uso de RAM muito alto ({0}% — {1} de {2} GB)", r.RamUsedPct, r.RamUsedGB, r.RamTotalGB),
                    "Quando a memória chega perto do limite, o Windows usa o disco como memória extra (paginação), causando travadas e lentidão.",
                    "Fechar apps pesados em segundo plano, enxugar inicialização e avaliar upgrade de RAM se o uso for constante.", Severity.Critical);
                ramSev = MaxSev(ramSev, Severity.Critical); ramIssues++; score -= 14;
            }
            else if (r.RamUsedPct >= 68)
            {
                AddFinding(r, "Memória & Processos", string.Format("Uso de RAM moderado/elevado ({0}%)", r.RamUsedPct),
                    string.Format("Estão sendo usados {0} GB de {1} GB com {2} processos ativos.", r.RamUsedGB, r.RamTotalGB, r.TotalProcessCount),
                    "Reduzir programas rodando escondidos em segundo plano libera folga para trabalho e jogos.", Severity.Warning);
                ramSev = MaxSev(ramSev, Severity.Warning); ramIssues++; score -= 5;
            }

            if (r.UptimeHours >= 168)
            {
                AddFinding(r, "Memória & Processos", string.Format("PC sem reinício limpo há {0}", r.UptimeFormatted),
                    "A 'Inicialização Rápida' do Windows mantém a sessão ativa ao desligar, acumulando processos e vazamentos de memória ao longo das semanas.",
                    "Usar a opção 'Reiniciar' periodicamente limpa a memória e aplica atualizações.", Severity.Warning);
                ramSev = MaxSev(ramSev, Severity.Warning); ramIssues++; score -= 4;
            }

            r.Categories.Add(new CategorySummary
            {
                Name = "Memória & Processos",
                Icon = "RAM",
                Headline = string.Format("{0} / {1} GB ({2}%)", r.RamUsedGB, r.RamTotalGB, r.RamUsedPct),
                Subtext = string.Format("{0} processos ativos | Uptime {1}", r.TotalProcessCount, string.IsNullOrEmpty(r.UptimeFormatted) ? "N/D" : r.UptimeFormatted),
                Severity = ramSev,
                IssueCount = ramIssues
            });

            // --- 4. SAÚDE, LOGS & SEGURANÇA ---
            Severity hlSev = Severity.Ok;
            int hlIssues = 0;

            if (r.BsodCount30d > 0 || r.MinidumpCount > 0)
            {
                AddFinding(r, "Saúde & Logs", string.Format("Telas Azuis (BSOD) registradas ({0} nos últimos 30 dias)", Math.Max(r.BsodCount30d, r.MinidumpCount)),
                    string.Format("Foram detectados registros de erro crítico do Windows. Último dump: {0}", string.IsNullOrEmpty(r.LatestMinidump) ? "Registrado no Event Viewer" : r.LatestMinidump),
                    "Exporte o pacote .ZIP para análise técnica detalhada do driver ou hardware causador.", Severity.Critical);
                hlSev = MaxSev(hlSev, Severity.Critical); hlIssues++; score -= 18;
            }

            if (r.WheaCount30d > 0)
            {
                AddFinding(r, "Saúde & Logs", string.Format("{0} erro(s) de hardware WHEA-Logger (30 dias)", r.WheaCount30d),
                    "Eventos WHEA indicam erro de hardware ou instabilidade elétrica/térmica em CPU, memória ou barramento PCIe.",
                    "Investigar temperaturas, fonte de alimentação, XMP/overclock e saúde dos componentes.", Severity.Critical);
                hlSev = MaxSev(hlSev, Severity.Critical); hlIssues++; score -= 15;
            }

            if (r.DiskErrorCount30d > 0)
            {
                AddFinding(r, "Saúde & Logs", string.Format("{0} erro(s) críticos de Disco/NTFS no log", r.DiskErrorCount30d),
                    "O Windows registrou falhas de leitura/escrita ou corrupção de sistema de arquivos nos últimos 30 dias.",
                    "Fazer backup imediatamente e realizar verificação completa de disco e SMART.", Severity.Critical);
                hlSev = MaxSev(hlSev, Severity.Critical); hlIssues++; score -= 15;
            }

            if (r.GpuTdrCount30d > 0)
            {
                AddFinding(r, "Saúde & Logs", string.Format("{0} alerta(s)/reset(s) de driver de vídeo (TDR)", r.GpuTdrCount30d),
                    "O driver da placa de vídeo parou de responder e precisou ser reiniciado pelo Windows.",
                    "Fazer limpeza completa de driver (DDU) e verificar temperaturas da GPU.", Severity.Warning);
                hlSev = MaxSev(hlSev, Severity.Warning); hlIssues++; score -= 8;
            }

            if (r.UnexpectedShutdownCount30d >= 2)
            {
                AddFinding(r, "Saúde & Logs", string.Format("{0} desligamentos inesperados (30 dias)", r.UnexpectedShutdownCount30d),
                    "O sistema foi desligado ou reiniciado abruptamente várias vezes (Kernel-Power 41 / EventLog 6008).",
                    "Checar quedas de energia, fonte de alimentação e superaquecimento.", Severity.Warning);
                hlSev = MaxSev(hlSev, Severity.Warning); hlIssues++; score -= 6;
            }

            if (!r.AntivirusActive && r.AntivirusName != "Não identificado")
            {
                AddFinding(r, "Saúde & Logs", "Nenhum antivírus em tempo real detectado ativo",
                    "O Windows Security Center reportou: " + r.AntivirusName + ".",
                    "Verificar a Segurança do Windows (Windows Defender) para garantir proteção ativa.", Severity.Warning);
                hlSev = MaxSev(hlSev, Severity.Warning); hlIssues++; score -= 6;
            }

            if (r.DaysSinceLastUpdate >= 90)
            {
                AddFinding(r, "Saúde & Logs", string.Format("Windows sem atualizações há {0} dias (última: {1})", r.DaysSinceLastUpdate, r.LastWindowsUpdateDate),
                    "Manter o sistema muito tempo sem atualizações de segurança pode causar vulnerabilidades e incompatibilidades.",
                    "Verificar o Windows Update para instalar correções de segurança pendentes.", Severity.Warning);
                hlSev = MaxSev(hlSev, Severity.Warning); hlIssues++; score -= 4;
            }

            if (!r.EventLogAccessible)
            {
                AddFinding(r, "Saúde & Logs", "Logs completos exigem modo Administrador",
                    "Sem permissão de Administrador, o Windows restringe a leitura detalhada do Event Viewer e sensores SMART.",
                    "Clique em 'Reabrir como Admin' no topo da janela para uma varredura profunda.", Severity.Warning);
                hlSev = MaxSev(hlSev, Severity.Warning); hlIssues++;
            }

            string hlHead = (r.BsodCount30d == 0 && r.WheaCount30d == 0 && r.DiskErrorCount30d == 0)
                ? (r.EventLogAccessible ? "Sem erros críticos (30d)" : "Leitura básica (use Admin)")
                : string.Format("{0} BSOD | {1} WHEA | {2} Disco", r.BsodCount30d, r.WheaCount30d, r.DiskErrorCount30d);
            string avTxt = r.AntivirusActive ? ("AV: " + ShortStr(r.AntivirusName, 22)) : "AV: Verificar";
            string updTxt = !string.IsNullOrEmpty(r.LastWindowsUpdateDate) ? ("Update: " + r.LastWindowsUpdateDate) : "Update: N/D";
            r.Categories.Add(new CategorySummary { Name = "Saúde, Logs & Seg.", Icon = "LOG", Headline = hlHead, Subtext = avTxt + " | " + updTxt, Severity = hlSev, IssueCount = hlIssues });

            // --- 5. INICIALIZAÇÃO & SISTEMA ---
            Severity sysSev = Severity.Ok;
            int sysIssues = 0;
            int enabledBoot = r.StartupItems.Count(s => s.Enabled);

            if (enabledBoot >= 8)
            {
                AddFinding(r, "Inicialização & Sistema", string.Format("{0} programas iniciando automaticamente com o Windows", enabledBoot),
                    "Muitos aplicativos no boot deixam o PC lento ao ligar e consomem RAM o dia todo sem necessidade.",
                    "Desativar programas não essenciais da inicialização (continuam funcionando quando você abrir).", Severity.Warning);
                sysSev = MaxSev(sysSev, Severity.Warning); sysIssues++; score -= 6;
            }

            if (r.EdgeBackgroundState.StartsWith("Ativado", StringComparison.OrdinalIgnoreCase))
            {
                AddFinding(r, "Inicialização & Sistema", "Microsoft Edge liberado para rodar em segundo plano",
                    "Por padrão, o Edge mantém processos escondidos na memória mesmo quando fechado.",
                    "Desativar Inicialização Rápida e Segundo Plano do Edge libera memória sem afetar o Windows.", Severity.Warning);
                sysSev = MaxSev(sysSev, Severity.Warning); sysIssues++; score -= 3;
            }

            if (r.StorageSenseState == "Desativado")
            {
                AddFinding(r, "Inicialização & Sistema", "Sensor de Armazenamento desativado",
                    "Sem ele, arquivos temporários do Windows se acumulam indefinidamente no disco.",
                    "Ativar limpeza automática segura pelo Sensor de Armazenamento.", Severity.Warning);
                sysSev = MaxSev(sysSev, Severity.Warning); sysIssues++; score -= 2;
            }

            if (r.FastStartupState == "Ativado" && r.UptimeHours >= 72)
            {
                AddFinding(r, "Inicialização & Sistema", string.Format("Inicialização Rápida acumulando {0} sem reinício limpo", r.UptimeFormatted),
                    "Com a Inicialização Rápida ativa, desligar o PC hiberna o kernel do Windows em vez de zerá-lo, acumulando bugs de driver e consumo de RAM.",
                    "Usar 'Reiniciar' periodicamente ou desativar a Inicialização Rápida (especialmente em PCs com SSD).", Severity.Warning);
                sysSev = MaxSev(sysSev, Severity.Warning); sysIssues++; score -= 2;
            }

            // Avaliacao honesta de Efeitos Visuais conforme o hardware do PC
            bool hasDedicatedGpu = primaryGpu != null &&
                (primaryGpu.Name.IndexOf("RTX", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 primaryGpu.Name.IndexOf("GTX", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 primaryGpu.Name.IndexOf("Radeon RX", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 primaryGpu.Name.IndexOf("Intel Arc", StringComparison.OrdinalIgnoreCase) >= 0);
            bool isBasicHardware = (r.RamTotalGB > 0 && r.RamTotalGB <= 8.5) ||
                (!string.IsNullOrEmpty(r.SystemDriveMediaType) && r.SystemDriveMediaType.IndexOf("HDD", StringComparison.OrdinalIgnoreCase) >= 0) ||
                (!hasDedicatedGpu && r.RamTotalGB > 0 && r.RamTotalGB <= 12.0);

            if (isBasicHardware)
            {
                r.VisualEffectsGainNote = "PC com RAM limitada/vídeo integrado: reduzir animações e transparência traz melhora perceptível de fluidez na área de trabalho (o visual fica mais simples; mantenha ClearType ativo).";
                if (r.WindowAnimationsEnabled && r.TransparencyState == "Ativada")
                {
                    AddFinding(r, "Inicialização & Sistema", "Efeitos visuais completos ativos em hardware básico",
                        "Animações de janela e transparência consomem RAM e vídeo integrado. Atenção: desativá-los deixa o visual do Windows mais simples/reto, porém mais ágil no dia a dia.",
                        "Em 'Ajustar a aparência e o desempenho do Windows', desative animações/transparência mantendo 'Usar fontes de tela com cantos arredondados' (ClearType).", Severity.Warning);
                    sysSev = MaxSev(sysSev, Severity.Warning); sysIssues++; score -= 2;
                }
            }
            else
            {
                r.VisualEffectsGainNote = "Hardware intermediário/gamer: desativar efeitos visuais quase não altera FPS em jogos (0–1%), apenas faz janelas abrirem instantaneamente (deixa o visual mais simples; mantenha ClearType ativo).";
            }

            if (!r.FontSmoothingEnabled)
            {
                AddFinding(r, "Inicialização & Sistema", "Suavização de fontes (ClearType) desativada",
                    "As letras do Windows podem parecer serrilhadas ou feias, e desligar esse recurso não traz ganho real de desempenho.",
                    "Reativar 'Usar fontes de tela com cantos arredondados' nas opções de desempenho visual.", Severity.Warning);
                sysSev = MaxSev(sysSev, Severity.Warning); sysIssues++; score -= 1;
            }

            // Debloat (somente visualizacao)
            bool hasTrialAv = r.DetectedBloatApps.Any(b => b.Category == "Antivírus Trial / OEM");
            if (hasTrialAv || r.DetectedBloatApps.Count >= 3)
            {
                string bloatList = string.Join(", ", r.DetectedBloatApps.Take(5).Select(b => b.Name).ToArray());
                if (r.DetectedBloatApps.Count > 5) bloatList += string.Format(" (+{0} outros)", r.DetectedBloatApps.Count - 5);
                AddFinding(r, "Inicialização & Sistema", string.Format("{0} app(s) pré-instalado(s) / OEM detectado(s) para revisão", r.DetectedBloatApps.Count),
                    "Detectados: " + bloatList + ". Muitos desses programas consomem memória em segundo plano ou exibem alertas sem necessidade (nenhum foi removido automaticamente).",
                    "Revisar a lista no relatório completo e desinstalar apenas o que você não utiliza.", Severity.Warning);
                sysSev = MaxSev(sysSev, Severity.Warning); sysIssues++; score -= 3;
            }

            r.Categories.Add(new CategorySummary
            {
                Name = "Boot, Visual & Debloat",
                Icon = "SYS",
                Headline = string.Format("{0} apps no boot | {1} bloat", enabledBoot, r.DetectedBloatApps.Count),
                Subtext = string.Format("Energia: {0} | Visual: {1}", ShortStr(r.ActivePowerPlan, 18), ShortStr(r.VisualEffectsMode, 18)),
                Severity = sysSev,
                IssueCount = sysIssues
            });

            // --- 6. JOGOS, MONITOR & REDE ---
            Severity gmSev = Severity.Ok;
            int gmIssues = 0;

            if (r.GameDvrState == "Ativado")
            {
                AddFinding(r, "Jogos & Fluidez", "Gravação em 2º plano (Xbox Game DVR) ativa",
                    "O recurso de gravação contínua consome GPU/RAM e pode reduzir a estabilidade de FPS (1% lows).",
                    "Desativar Game DVR se você não grava clipes pela Xbox Game Bar.", Severity.Warning);
                gmSev = MaxSev(gmSev, Severity.Warning); gmIssues++; score -= 3;
            }

            List<HookAppInfo> conflictHooks = r.DetectedHooks.Where(h =>
                h.Category.IndexOf("DisplayFusion", StringComparison.OrdinalIgnoreCase) >= 0 ||
                h.Category.IndexOf("TaskBarHero", StringComparison.OrdinalIgnoreCase) >= 0 ||
                h.Category.IndexOf("RGB", StringComparison.OrdinalIgnoreCase) >= 0 ||
                h.Category.IndexOf("Overwolf", StringComparison.OrdinalIgnoreCase) >= 0).ToList();

            if (conflictHooks.Count > 0)
            {
                string hookNames = string.Join(", ", conflictHooks.Select(h => h.Category).ToArray());
                AddFinding(r, "Jogos & Fluidez", string.Format("{0} app(s) de overlay/hook/RGB detectado(s)", conflictHooks.Count),
                    "Detectados ativos agora: " + hookNames + ". Softwares que injetam hooks ou controlam RGB frequentemente causam micro-travamentos (stuttering) em jogos.",
                    "Testar jogos com esses apps pausados ou configurar exclusão de hooks.", Severity.Warning);
                gmSev = MaxSev(gmSev, Severity.Warning); gmIssues++; score -= 4;
            }

            // Monitor Hz real (API EnumDisplaySettings) com fallback heuristico
            if (r.MonitorMaxSupportedHz >= 100 && r.MonitorCurrentHz > 0 && r.MonitorCurrentHz < r.MonitorMaxSupportedHz)
            {
                AddFinding(r, "Jogos & Fluidez", string.Format("Monitor {0} Hz rodando limitado em {1} Hz", r.MonitorMaxSupportedHz, r.MonitorCurrentHz),
                    string.Format("Sua tela ({0}) suporta até {1} Hz, mas o Windows está enviando apenas {2} Hz — perdendo grande parte da fluidez real.", r.MonitorResolution, r.MonitorMaxSupportedHz, r.MonitorCurrentHz),
                    string.Format("Alterar para {0} Hz em Configurações → Sistema → Tela → Exibição Avançada.", r.MonitorMaxSupportedHz), Severity.Warning);
                gmSev = MaxSev(gmSev, Severity.Warning); gmIssues++; score -= 4;
            }
            else if (r.MonitorMaxSupportedHz == 0 && primaryGpu != null && primaryGpu.RefreshRateHz == 60 &&
                (primaryGpu.Name.IndexOf("RTX", StringComparison.OrdinalIgnoreCase) >= 0 || primaryGpu.Name.IndexOf("RX 6", StringComparison.OrdinalIgnoreCase) >= 0 || primaryGpu.Name.IndexOf("RX 7", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                AddFinding(r, "Jogos & Fluidez", "Monitor configurado em 60 Hz com placa gamer",
                    string.Format("A {0} está enviando sinal a 60 Hz ({1}x{2}). Se seu monitor for 120/144/165/240 Hz, ele não está entregando a fluidez máxima.", primaryGpu.Name, primaryGpu.Width, primaryGpu.Height),
                    "Conferir em Configurações → Tela → Exibição Avançada a taxa máxima do monitor.", Severity.Warning);
                gmSev = MaxSev(gmSev, Severity.Warning); gmIssues++; score -= 3;
            }

            // Checagens de Rede (100% local/LAN)
            NetworkAdapterInfo cappedEth = r.NetworkAdapters.FirstOrDefault(n => n.AdapterKind == "Ethernet" && n.SpeedMbps > 0 && n.SpeedMbps <= 100);
            if (cappedEth != null)
            {
                AddFinding(r, "Rede", string.Format("Cabo Ethernet limitado a {0} Mbps ({1})", cappedEth.SpeedMbps, cappedEth.Name),
                    "A placa de rede cabeada negociou apenas 100 Mbps (Fast Ethernet). Em planos acima de 100 Mega, isso capa a velocidade máxima da internet.",
                    "Testar outro cabo Cat5e/Cat6, checar a crimpagem do conector RJ45 ou confirmar se a porta do roteador é Gigabit (1000 Mbps).", Severity.Warning);
                gmSev = MaxSev(gmSev, Severity.Warning); gmIssues++; score -= 4;
            }

            if (!string.IsNullOrEmpty(r.WifiBand) && r.WifiBand.StartsWith("2.4"))
            {
                AddFinding(r, "Rede", string.Format("Wi-Fi conectado na banda 2.4 GHz ({0})", r.WifiBand),
                    "A faixa de 2.4 GHz sofre mais interferência, tem menor velocidade e maior oscilação de ping em jogos online.",
                    "Se estiver próximo do roteador, prefira conectar na rede Wi-Fi 5 GHz (ou cabo Ethernet).", Severity.Warning);
                gmSev = MaxSev(gmSev, Severity.Warning); gmIssues++; score -= 2;
            }

            if (r.WifiSignalPct >= 0 && r.WifiSignalPct < 55)
            {
                AddFinding(r, "Rede", string.Format("Sinal Wi-Fi fraco ({0}%)", r.WifiSignalPct),
                    "Sinal abaixo de 55% costuma causar quedas, perda de pacotes e lentidão na navegação/jogos.",
                    "Aproximar o equipamento do roteador, usar repetidor/mesh ou cabo de rede.", Severity.Warning);
                gmSev = MaxSev(gmSev, Severity.Warning); gmIssues++; score -= 3;
            }

            if (r.GatewayPingLossPct >= 25 || (r.GatewayPingAvgMs >= 15 && r.GatewayPingLossPct >= 0))
            {
                AddFinding(r, "Rede", string.Format("Instabilidade na rede local até o roteador ({0})", r.GatewayPingSummary),
                    "A comunicação interna entre seu PC e o próprio roteador apresentou latência elevada ou perda de pacotes.",
                    "Verificar qualidade do sinal Wi-Fi, cabo de rede ou reiniciar o roteador.", Severity.Warning);
                gmSev = MaxSev(gmSev, Severity.Warning); gmIssues++; score -= 3;
            }

            if (r.ProxyEnabled)
            {
                AddFinding(r, "Rede", "Proxy manual ativo nas configurações do Windows",
                    "Um proxy esquecido ou configurado incorretamente pode deixar a navegação lenta ou bloquear sites/jogos.",
                    "Conferir em Configurações → Rede e Internet → Proxy se o uso é intencional.", Severity.Warning);
                gmSev = MaxSev(gmSev, Severity.Warning); gmIssues++; score -= 2;
            }

            string netShort = "Rede OK";
            NetworkAdapterInfo firstNet = r.NetworkAdapters.FirstOrDefault();
            if (firstNet != null)
            {
                netShort = firstNet.AdapterKind == "Wi-Fi" && r.WifiSignalPct >= 0
                    ? string.Format("Wi-Fi {0}%", r.WifiSignalPct)
                    : string.Format("{0} {1} Mbps", firstNet.AdapterKind, firstNet.SpeedMbps);
            }
            string hzShort = r.MonitorCurrentHz > 0 ? string.Format("{0} Hz", r.MonitorCurrentHz) : "Tela OK";
            string gmHead = gmIssues == 0 ? "Jogos, Tela & Rede OK" : string.Format("{0} ponto(s) de melhoria", gmIssues);
            string gmSub = string.Format("Monitor: {0} | {1} | GameDVR: {2}", hzShort, netShort, r.GameDvrState);
            r.Categories.Add(new CategorySummary { Name = "Jogos, Tela & Rede", Icon = "NET", Headline = gmHead, Subtext = gmSub, Severity = gmSev, IssueCount = gmIssues });

            // Nota final
            if (score < 15) score = 15;
            if (score > 100) score = 100;
            r.HealthScore = score;

            bool hasCritical = r.Findings.Any(f => f.Severity == Severity.Critical);
            if (score >= 85 && !hasCritical)
            {
                r.OverallSeverity = Severity.Ok;
                r.OverallLabel = "Sistema Saudável (Ótimo Estado)";
            }
            else if (score >= 65)
            {
                r.OverallSeverity = Severity.Warning;
                r.OverallLabel = "Atenção Recomendada (Há Otimizações Úteis)";
            }
            else
            {
                r.OverallSeverity = Severity.Critical;
                r.OverallLabel = "Otimização / Revisão Prioritária";
            }

            r.Findings = r.Findings.OrderByDescending(f => (int)f.Severity).ThenBy(f => f.Category).ToList();
        }

        private static void AddFinding(DiagnosticReport r, string cat, string title, string detail, string rec, Severity sev)
        {
            r.Findings.Add(new Finding { Category = cat, Title = title, Detail = detail, Recommendation = rec, Severity = sev });
        }

        private static Severity MaxSev(Severity a, Severity b) { return (int)a >= (int)b ? a : b; }

        private static string ShortCpu(string cpu)
        {
            string s = cpu.Replace("(R)", "").Replace("(TM)", "").Replace("CPU", "").Replace("Processor", "").Replace("with Radeon Graphics", "").Trim();
            while (s.Contains("  ")) s = s.Replace("  ", " ");
            return ShortStr(s, 34);
        }

        private static string ShortStr(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Length > max ? s.Substring(0, max - 3) + "..." : s;
        }
    }
}
