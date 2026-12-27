using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace EmergencyKey
{
    internal static class NetworkService
    {
        internal static string LocalIPv4()
        {
            var list = LocalIPv4Candidates();
            if (list.Count == 0) return "";
            return list[0].Split('|')[0];
        }

        private static List<string> LocalIPv4Candidates()
        {
            var preferred = new List<string>();
            var rest = new List<string>();
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    bool gateway = false;
                    foreach (var g in ni.GetIPProperties().GatewayAddresses)
                    {
                        if (g.Address != null && !g.Address.Equals(IPAddress.Any))
                        {
                            gateway = true;
                            break;
                        }
                    }
                    bool wired = ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet
                        || ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        if (IPAddress.IsLoopback(ua.Address)) continue;
                        string ip = ua.Address.ToString();
                        if (ip.StartsWith("169.254.")) continue;
                        string entry = ip + "|" + ni.Name;
                        if (gateway && wired) preferred.Add(entry);
                        else rest.Add(entry);
                    }
                }
            }
            catch { }
            return preferred.Concat(rest).Distinct().ToList();
        }

        internal static IEnumerable<IPAddress> BroadcastAddresses()
        {
            var list = new List<IPAddress>();
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        byte[] ip = ua.Address.GetAddressBytes();
                        byte[] mask = ua.IPv4Mask.GetAddressBytes();
                        if (mask.Length != 4) continue;
                        var bc = new byte[4];
                        for (int i = 0; i < 4; i++) bc[i] = (byte)(ip[i] | (mask[i] ^ 255));
                        list.Add(new IPAddress(bc));
                    }
                }
            }
            catch { }
            return list;
        }
    }
}
