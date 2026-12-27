using System;

namespace EmergencyKey
{
    internal enum ReceiverState { Stopped, Waiting, Connected, Failed }

    internal sealed class ReceiverController : IDisposable
    {
        private readonly Config cfg;
        private readonly Action<Action> dispatch;
        private Link link;
        private DiscoveryService discovery;

        public bool AdbMode { get; private set; }
        public string AdbPath { get; private set; }
        public ReceiverState State { get; private set; }
        public bool Running => State == ReceiverState.Waiting || State == ReceiverState.Connected;

        public event Action<string> Log;
        public event Action<ReceiverState, string> Status;
        public event Action<ReceiverWarning, string> Warning;

        // Commands run on the owner thread. Ignore notifications queued by a previous link.
        public ReceiverController(Config cfg, bool adbMode, string adbPath, Action<Action> dispatch)
        {
            this.cfg = cfg;
            this.dispatch = dispatch;
            AdbMode = adbMode;
            AdbPath = string.IsNullOrEmpty(adbPath) ? cfg.AdbPath : adbPath;
            if (string.IsNullOrEmpty(AdbPath)) AdbPath = AdbService.FindAdb();
        }

        private void Forward(Link source, Action notify)
        {
            dispatch(() =>
            {
                if (source == link) notify();
            });
        }

        private void SetState(ReceiverState state, string text)
        {
            State = state;
            Status?.Invoke(state, text);
        }

        public void Start()
        {
            if (Running) return;
            var source = AdbMode
                ? (Link)new AdbClientLink(cfg, AdbPath)
                : new TcpServerLink(cfg);
            link = source;
            source.Log += text => Forward(source, () => Log?.Invoke(text));
            source.Warning += (kind, detail) => Forward(source, () => Warning?.Invoke(kind, detail));
            source.Status += (connected, text) => Forward(source, () =>
                SetState(connected ? ReceiverState.Connected : ReceiverState.Waiting, text));

            try
            {
                source.Start();
            }
            catch (Exception ex)
            {
                Log?.Invoke("启动失败：" + ex.Message);
                Detach();
                SetState(ReceiverState.Failed, "启动失败，请查看日志");
                return;
            }

            if (AdbMode)
            {
                SetState(ReceiverState.Waiting, "ADB 等待手机");
                Log?.Invoke("ADB 模式：手机端口 " + cfg.AdbPort + "，自动选择空闲本地端口" +
                    (string.IsNullOrEmpty(AdbPath) ? "（未找到 adb，请确认 platform-tools 与接收器同目录）"
                        : "（adb: " + AdbPath + "）"));
                return;
            }

            string ip = NetworkService.LocalIPv4();
            SetState(ReceiverState.Waiting, string.IsNullOrEmpty(ip)
                ? "监听中 · 端口 " + cfg.Port : "监听中 · " + ip + ":" + cfg.Port);
            Log?.Invoke("局域网模式：电脑地址 " + (string.IsNullOrEmpty(ip)
                ? "未检测到 IPv4（请连接 Wi‑Fi 或网线）" : ip + "，端口 " + cfg.Port) +
                "；手机选「局域网」填电脑 IP、端口和配对令牌。UDP 发现端口 9092");
            try { discovery = new DiscoveryService(cfg); }
            catch (Exception ex) { Log?.Invoke("UDP 发现启动失败：" + ex.Message); }
        }

        private void Detach()
        {
            var previous = link;
            link = null;
            discovery?.Dispose();
            discovery = null;
            previous?.Stop();
        }

        public void Stop()
        {
            Detach();
            SetState(ReceiverState.Stopped, "已停止");
        }

        public void Restart(bool adbMode)
        {
            Stop();
            AdbMode = adbMode;
            Start();
        }

        public void SelectAdb(string path)
        {
            cfg.AdbPath = AdbPath = path;
            cfg.Save();
            if (AdbMode && Running) Restart(true);
        }

        public void ReleaseAll() => link?.ReleaseAll();

        public void Dispose() => Stop();
    }
}
