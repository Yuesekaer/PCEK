using System;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace EmergencyKey
{
    internal sealed class DiscoveryService : IDisposable
    {
        private readonly Config cfg;
        private readonly object sync = new object();
        private readonly System.Threading.Timer timer;
        private UdpClient udp;

        public DiscoveryService(Config cfg)
        {
            this.cfg = cfg;
            udp = new UdpClient { EnableBroadcast = true };
            timer = new System.Threading.Timer(Broadcast, null, 0, 2000);
        }

        public void Dispose()
        {
            timer.Dispose();
            lock (sync)
            {
                udp?.Close();
                udp = null;
            }
        }

        private void Broadcast(object state)
        {
            lock (sync)
            {
                if (udp == null) return;
                BroadcastPresence();
            }
        }

        private void BroadcastPresence()
        {
            string name = Environment.MachineName.Replace("\\", "").Replace("\"", "");
            string json = "EKDISC {\"port\":" + cfg.Port + ",\"name\":\"" + name +
                          "\",\"token\":" + (cfg.Token.Length > 0 ? "true" : "false") + "}";
            byte[] data = Encoding.UTF8.GetBytes(json);
            try
            {
                udp.Send(data, data.Length, new IPEndPoint(IPAddress.Broadcast, 9092));
                foreach (IPAddress b in NetworkService.BroadcastAddresses())
                {
                    try { udp.Send(data, data.Length, new IPEndPoint(b, 9092)); }
                    catch { }
                }
            }
            catch { }
        }
    }
}
