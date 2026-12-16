using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Net.NetworkInformation;

namespace PRDTech.Diagnostico
{
    public static partial class Collectors
    {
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
                            DnsServers = dns.Count > 0 ? string.Join(", ", dns.ToArray()) : "Automático"
                        });
                    }
                }
            }
            catch { }
        }
    }
}
