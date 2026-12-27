using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace EmergencyKey
{
    internal sealed class TcpServerLink : Link
    {
        private readonly Config cfg;
        private TcpListener listener;
        private Thread thread;
        private volatile bool running;
        private volatile Session current;

        public TcpServerLink(Config cfg)
        {
            this.cfg = cfg;
        }

        public override void Start()
        {
            listener = new TcpListener(IPAddress.Any, cfg.Port);
            try { listener.Start(); }
            catch (SocketException ex)
            {
                throw new InvalidOperationException("监听失败：" + ex.Message + "（端口可能被占用）", ex);
            }
            running = true;
            thread = new Thread(AcceptLoop) { IsBackground = true };
            thread.Start();
            EmitLog("TCP 监听 0.0.0.0:" + cfg.Port);
        }

        private void AcceptLoop()
        {
            while (running)
            {
                try
                {
                    TcpClient c = listener.AcceptTcpClient();
                    c.NoDelay = true;
                    EmitLog("手机已连接：" + c.Client.RemoteEndPoint);
                    var s = new Session(c, cfg.Token);
                    Attach(s);
                    s.Closed += delegate
                    {
                        if (current == s) current = null;
                        EmitStatus(false, "监听中 · 等待手机");
                    };
                    s.Connected += delegate { EmitStatus(true, "已连接"); };
                    current = s;
                    if (!running) s.Close();
                    else s.RunServer();
                }
                catch (Exception ex)
                {
                    if (running) EmitLog("接受连接失败：" + ex.Message);
                    if (running) Thread.Sleep(300);
                }
            }
        }

        public override void Stop()
        {
            running = false;
            try { if (listener != null) listener.Stop(); } catch { }
            current?.Close();
            current = null;
        }

        public override void ReleaseAll()
        {
            current?.ReleaseAll();
        }
    }
}
