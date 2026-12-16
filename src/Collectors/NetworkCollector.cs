using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace PRDTech.Diagnostico
{
    public static partial class Collectors
    {
        private static void CollectNetwork(DiagnosticReport r)
        {
            bool hasWifiUp = false;
            string primaryGateway = "";

            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus == OperationalStatus.Up &&
                        ni.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                        ni.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                    {
                        string descLower = (ni.Description ?? "").ToLowerInvariant();
                        if (descLower.Contains("virtual") || descLower.Contains("hyper-v") || descLower.Contains("vmware") || descLower.Contains("wsl") || descLower.Contains("bluetooth"))
                        {
                            continue;
                        }

                        IPInterfaceProperties props = ni.GetIPProperties();
                        List<string> dns = new List<string>();
                        foreach (IPAddress addr in props.DnsAddresses)
                        {
                            if (addr.AddressFamily == AddressFamily.InterNetwork)
                            {
                                dns.Add(addr.ToString());
                            }
                        }

                        string gwIp = "";
                        foreach (GatewayIPAddressInformation gw in props.GatewayAddresses)
                        {
                            if (gw.Address != null && gw.Address.AddressFamily == AddressFamily.InterNetwork && !gw.Address.Equals(IPAddress.Any))
                            {
                                gwIp = gw.Address.ToString();
                                if (string.IsNullOrEmpty(primaryGateway)) primaryGateway = gwIp;
                                break;
                            }
                        }

                        string kind = ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211
                            ? "Wi-Fi"
                            : (ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet ? "Ethernet" : "Outro");
                        if (kind == "Wi-Fi") hasWifiUp = true;

                        r.NetworkAdapters.Add(new NetworkAdapterInfo
                        {
                            Name = ni.Name,
                            Description = ni.Description,
                            AdapterKind = kind,
                            SpeedMbps = Math.Round(ni.Speed / 1000000.0, 0),
                            DnsServers = dns.Count > 0 ? string.Join(", ", dns.ToArray()) : "Automático",
                            DnsProviderHint = IdentifyDnsProvider(dns),
                            GatewayIp = gwIp
                        });
                    }
                }
            }
            catch { }

            // Proxy manual do Windows
            int? proxyOn = ReadRegInt(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Internet Settings", "ProxyEnable");
            r.ProxyEnabled = (proxyOn.HasValue && proxyOn.Value == 1);

            // Detalhes de Wi-Fi (somente local via netsh wlan show interfaces)
            if (hasWifiUp)
            {
                CollectWifiDetails(r);
            }

            // Ping local (LAN) apenas no roteador/gateway privado — ZERO trafego para a internet
            if (!string.IsNullOrEmpty(primaryGateway) && IsPrivateIpv4(primaryGateway))
            {
                CollectLocalGatewayPing(r, primaryGateway);
            }
        }

        private static string IdentifyDnsProvider(List<string> dnsList)
        {
            if (dnsList == null || dnsList.Count == 0) return "Automático (Roteador/ISP)";
            foreach (string ip in dnsList)
            {
                if (ip == "1.1.1.1" || ip == "1.0.0.1") return "Cloudflare";
                if (ip == "8.8.8.8" || ip == "8.8.4.4") return "Google";
                if (ip == "9.9.9.9" || ip == "149.112.112.112") return "Quad9";
                if (ip == "208.67.222.222" || ip == "208.67.220.220") return "OpenDNS";
                if (ip == "94.140.14.14" || ip == "94.140.15.15") return "AdGuard";
            }
            return "Provedor / Roteador";
        }

        private static void CollectWifiDetails(DiagnosticReport r)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("netsh", "wlan show interfaces");
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.StandardOutputEncoding = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage);
                psi.CreateNoWindow = true;
                using (Process p = Process.Start(psi))
                {
                    if (p != null && p.WaitForExit(2500))
                    {
                        string output = p.StandardOutput.ReadToEnd();
                        string radio = "";
                        int channel = 0;

                        Match mSig = Regex.Match(output, @"(?:Signal|Sinal)\s*:\s*(\d+)\s*%", RegexOptions.IgnoreCase);
                        if (mSig.Success)
                        {
                            int sig;
                            if (int.TryParse(mSig.Groups[1].Value, out sig)) r.WifiSignalPct = sig;
                        }

                        Match mRadio = Regex.Match(output, @"(?:Radio type|Tipo de r.dio)\s*:\s*([^\r\n]+)", RegexOptions.IgnoreCase);
                        if (mRadio.Success) radio = mRadio.Groups[1].Value.Trim();

                        Match mChan = Regex.Match(output, @"(?:Channel|Canal)\s*:\s*(\d+)", RegexOptions.IgnoreCase);
                        if (mChan.Success) int.TryParse(mChan.Groups[1].Value, out channel);

                        if (channel > 0)
                        {
                            string band = channel <= 14 ? "2.4 GHz" : "5 GHz / 6 GHz";
                            r.WifiBand = string.IsNullOrEmpty(radio) ? band : string.Format("{0} ({1})", band, radio);
                        }
                        else if (!string.IsNullOrEmpty(radio))
                        {
                            r.WifiBand = radio;
                        }
                    }
                }
            }
            catch { }
        }

        private static bool IsPrivateIpv4(string ipStr)
        {
            IPAddress ip;
            if (!IPAddress.TryParse(ipStr, out ip) || ip.AddressFamily != AddressFamily.InterNetwork) return false;
            byte[] b = ip.GetAddressBytes();
            if (b[0] == 10) return true;
            if (b[0] == 192 && b[1] == 168) return true;
            if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return true;
            return false;
        }

        private static void CollectLocalGatewayPing(DiagnosticReport r, string gatewayIp)
        {
            try
            {
                int sent = 4;
                int ok = 0;
                long sumMs = 0;
                using (Ping ping = new Ping())
                {
                    for (int i = 0; i < sent; i++)
                    {
                        try
                        {
                            PingReply rep = ping.Send(gatewayIp, 500);
                            if (rep != null && rep.Status == IPStatus.Success)
                            {
                                ok++;
                                sumMs += rep.RoundtripTime;
                            }
                        }
                        catch { }
                    }
                }

                int lossPct = (int)Math.Round(((double)(sent - ok) / (double)sent) * 100.0);
                r.GatewayPingLossPct = lossPct;
                if (ok > 0)
                {
                    r.GatewayPingAvgMs = Math.Round((double)sumMs / (double)ok, 1);
                    r.GatewayPingSummary = string.Format("{0} ms ({1}% perda — LAN)", r.GatewayPingAvgMs, lossPct);
                }
                else
                {
                    r.GatewayPingSummary = "Sem resposta ICMP do roteador";
                }
            }
            catch { }
        }
    }
}
