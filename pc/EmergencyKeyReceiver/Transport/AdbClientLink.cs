using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace EmergencyKey
{
    internal sealed class AdbClientLink : Link
    {
        private readonly Config cfg;
        private readonly string adbPath;
        private Thread thread;
        private volatile bool running;
        private volatile Session current;
        private bool adbWarned;
        private bool connectWarned;
        private int localPort;
        private bool forwardReady;

        public AdbClientLink(Config cfg, string adbPath)
        {
            this.cfg = cfg;
            this.adbPath = adbPath;
        }

        public override void Start()
        {
            running = true;
            // Only the worker touches its port mapping, including cleanup after Stop.
            thread = new Thread(() =>
            {
                try { Loop(); }
                finally { RemoveForward(); }
            }) { IsBackground = true };
            thread.Start();
        }

        private void Loop()
        {
            while (running)
            {
                if (!forwardReady)
                {
                    RunForward();
                    if (!running) return;
                    if (!forwardReady)
                    {
                        for (int i = 0; i < 30 && running; i++) Thread.Sleep(100);
                        continue;
                    }
                }
                int port = localPort > 0 ? localPort : cfg.AdbPort;
                TcpClient c = null;
                try
                {
                    c = new TcpClient();
                    c.NoDelay = true;
                    c.Connect(IPAddress.Loopback, port);
                    EmitLog("已连接手机 ADB 端口 127.0.0.1:" + port);
                    var s = new Session(c, cfg.Token);
                    Attach(s);
                    s.Connected += delegate
                    {
                        connectWarned = false;
                        EmitStatus(true, "ADB 已连接");
                    };
                    s.Closed += delegate { EmitStatus(false, "ADB 等待手机"); };
                    current = s;
                    if (!running) s.Close();
                    else s.RunClient();
                }
                catch (Exception ex)
                {
                    EmitStatus(false, "ADB 等待手机");
                    if (!connectWarned)
                    {
                        connectWarned = true;
                        EmitLog("ADB 连接失败：" + ex.Message +
                                "（请确认手机已点“开始键盘”、USB 调试已授权、端口一致）");
                    }
                    // Re-run adb forward on the next tick. Without this, a USB
                    // unplug/replug leaves forwardReady=true and the loop keeps
                    // dialing a dead forwarded port forever.
                    forwardReady = false;
                    if (c != null) c.Close();
                }
                current = null;
                for (int i = 0; i < 30 && running; i++) Thread.Sleep(100);
            }
        }

        private string ResolveAdb()
        {
            string adb = adbPath;
            if (string.IsNullOrEmpty(adb)) adb = AdbService.FindAdb();
            return adb;
        }

        private void RunForward()
        {
            string adb = ResolveAdb();
            if (string.IsNullOrEmpty(adb))
            {
                if (!adbWarned)
                {
                    adbWarned = true;
                    EmitLog("未找到 adb.exe。请安装 platform-tools 并将其加入 PATH，或用 --adb-path 指定。");
                }
                return;
            }
            try
            {
                if (!AdbService.HasAuthorizedDevice(adb))
                {
                    forwardReady = false;
                    if (!adbWarned)
                    {
                        adbWarned = true;
                        EmitLog("未检测到已授权的 USB 设备。请解锁手机并允许 USB 调试。");
                    }
                    return;
                }

                // Do NOT use "tcp:0": on some adb/device combinations it reports
                // an assigned port but never tunnels data. Pick an explicit free
                // local port instead.
                RemoveForward();
                int chosen = 0;
                for (int candidate = 58401; running && candidate <= 58410; candidate++)
                {
                    if (AdbService.TryForward(adb, candidate, cfg.AdbPort))
                    {
                        chosen = candidate;
                        break;
                    }
                }
                if (chosen > 0)
                {
                    localPort = chosen;
                    forwardReady = true;
                    adbWarned = false;
                    EmitLog("adb forward 本地端口 " + chosen + " → 手机 " + cfg.AdbPort);
                }
                else
                {
                    localPort = 0; // Direct fallback has no mapping to remove.
                    forwardReady = true;
                    if (!adbWarned)
                    {
                        adbWarned = true;
                        EmitLog("adb forward 失败。请确认手机已授权 USB 调试，且手机端已点“开始键盘”。");
                    }
                }
            }
            catch (Exception ex)
            {
                forwardReady = false;
                if (!adbWarned)
                {
                    adbWarned = true;
                    EmitLog("执行 adb 失败：" + ex.Message);
                }
            }
        }

        private void RemoveForward()
        {
            if (localPort <= 0) return;
            string adb = ResolveAdb();
            if (!string.IsNullOrEmpty(adb))
            {
                AdbService.RemoveForward(adb, localPort);
            }
            localPort = 0;
            forwardReady = false;
        }

        public override void Stop()
        {
            running = false;
            Session s = current;
            if (s != null) s.Close();
            current = null;
            // Give the worker a bounded opportunity to remove its mapping on app exit.
            if (thread != null && thread.IsAlive) thread.Join(500);
        }

        public override void ReleaseAll()
        {
            Session s = current;
            if (s != null) s.ReleaseAll();
        }
    }
}
