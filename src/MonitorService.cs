using System;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace FlClashKillSwitch
{
    public class HealthSnapshot
    {
        public bool CoreRunning { get; set; }
        public bool HelperRunning { get; set; }
        public bool TunUp { get; set; }
        public string DetectedTunName { get; set; }
        public string DetectedTunIPv4 { get; set; }
        public string DetectedTunIPv6 { get; set; }

        public bool IsHealthy
        {
            get { return CoreRunning && TunUp; }
        }
    }

    public static class MonitorService
    {
        private static readonly Regex TunNameRegex = new Regex("FlClash|Mihomo|Clash|wintun|utun|Meta Tunnel", RegexOptions.IgnoreCase);

        public static HealthSnapshot Check(AppConfig cfg)
        {
            var snap = new HealthSnapshot
            {
                CoreRunning = IsProcessRunning("FlClashCore"),
                HelperRunning = IsProcessRunning("FlClashHelperService"),
                TunUp = false,
                DetectedTunName = "",
                DetectedTunIPv4 = "",
                DetectedTunIPv6 = ""
            };

            try
            {
                string expectedIp = (cfg != null && !string.IsNullOrWhiteSpace(cfg.TunIPv4))
                    ? cfg.TunIPv4.Trim()
                    : "";

                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up)
                        continue;

                    bool nameMatches = TunNameRegex.IsMatch(ni.Name) || TunNameRegex.IsMatch(ni.Description);
                    var props = ni.GetIPProperties();
                    string foundV4 = null;
                    string foundV6 = null;
                    bool ipMatches = false;

                    foreach (var ua in props.UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            string ip = ua.Address.ToString();
                            if (foundV4 == null) foundV4 = ip;
                            if (!string.IsNullOrEmpty(expectedIp) && string.Equals(ip, expectedIp, StringComparison.OrdinalIgnoreCase))
                            {
                                ipMatches = true;
                                foundV4 = ip;
                            }
                        }
                        else if (ua.Address.AddressFamily == AddressFamily.InterNetworkV6 && !ua.Address.IsIPv6LinkLocal)
                        {
                            if (foundV6 == null) foundV6 = ua.Address.ToString();
                        }
                    }

                    if (ipMatches || (nameMatches && !string.IsNullOrEmpty(foundV4)))
                    {
                        snap.TunUp = string.IsNullOrEmpty(expectedIp) || ipMatches;
                        snap.DetectedTunName = ni.Name;
                        snap.DetectedTunIPv4 = foundV4 ?? "";
                        snap.DetectedTunIPv6 = foundV6 ?? "";
                        if (snap.TunUp)
                            break;
                    }
                }
            }
            catch
            {
                snap.TunUp = false;
            }

            return snap;
        }

        private static bool IsProcessRunning(string processName)
        {
            try
            {
                var procs = Process.GetProcessesByName(processName);
                bool running = procs != null && procs.Length > 0;
                if (procs != null)
                {
                    foreach (var p in procs) p.Dispose();
                }
                return running;
            }
            catch
            {
                return false;
            }
        }
    }
}
