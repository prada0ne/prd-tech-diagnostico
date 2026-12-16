using System;
using System.Security.Principal;
using Microsoft.Win32;

namespace PRDTech.Diagnostico
{
    public static partial class Collectors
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

            ReportProgress(onProgress, 20, "Identificando placa-mãe, BIOS/UEFI, CPU, RAM, GPU e monitor...");
            CollectHardware(r);

            ReportProgress(onProgress, 35, "Verificando discos físicos, SMART, TRIM e espaço livre...");
            CollectStorage(r);

            ReportProgress(onProgress, 48, "Analisando configurações do Windows, efeitos visuais e jogos...");
            CollectSettings(r);

            ReportProgress(onProgress, 60, "Verificando processos ativos, inicialização e apps pré-instalados...");
            CollectProcessesStartupAndHooks(r);
            CollectDebloatInventory(r);

            ReportProgress(onProgress, 72, "Medindo arquivos temporários e caches (somente leitura)...");
            CollectCleanupOpportunities(r);

            ReportProgress(onProgress, 82, "Lendo logs do Windows (BSOD, WHEA, drivers, antivírus e updates)...");
            CollectHealthAndLogs(r);
            CollectSecurityAndUpdates(r);

            ReportProgress(onProgress, 92, "Verificando rede (Ethernet/Wi-Fi, DNS e ping local no roteador)...");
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
