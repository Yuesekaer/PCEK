using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace EmergencyKey
{
    internal sealed class Session
    {
        private readonly TcpClient client;
        private readonly NetworkStream stream;
        private readonly byte[] token;
        private readonly object sync = new object();
        private readonly KeyboardState keyboard = new KeyboardState();
        private int closed;

        public event Action<string> Log;
        public event Action<bool> Connected;
        public event Action Closed;
        public event Action<ReceiverWarning, string> Warning;

        public Session(TcpClient client, string token)
        {
            this.client = client;
            this.stream = client.GetStream();
            try { client.NoDelay = true; } catch { }
            this.token = Encoding.UTF8.GetBytes(token ?? "");
        }

        public void RunServer()
        {
            try
            {
                stream.ReadTimeout = 6000;
                string line = ReadLine(stream, 256);
                if (line == null) throw new IOException("缺少握手");
                string remoteVersion;
                bool legacy = line.StartsWith("EK1 ", StringComparison.Ordinal);
                if (!line.StartsWith("EK2 ", StringComparison.Ordinal) && !legacy)
                {
                    WriteAscii("ERR proto\n");
                    throw new IOException("协议不匹配");
                }
                string rest = line.Substring(4).Trim();
                int split = rest.IndexOf(' ');
                remoteVersion = legacy ? "2.0.0" : (split >= 0 ? rest.Substring(0, split) : rest);
                string got = legacy ? rest : (split >= 0 ? rest.Substring(split + 1) : "");
                string expect = Encoding.UTF8.GetString(token);
                if (got.Length > 0 && got != expect)
                {
                    WriteAscii("ERR token\n");
                    Warn(ReceiverWarning.TokenMismatch, "会话结束：配对令牌不一致，请修改手机端令牌后重试");
                    return;
                }
                // Empty phone token is the first-install state: adopt the receiver token
                // and echo it, so both sides HMAC with the same key.
                WriteAscii("OK 2 " + AppInfo.Version + " " + expect + "\n");
                stream.ReadTimeout = Timeout.Infinite;
                EmitLog(got.Length == 0 && expect.Length > 0
                    ? "手机未填令牌，已采用接收器令牌"
                    : "握手成功" + (expect.Length > 0 ? "（令牌校验通过）" : "（未设置令牌）"));
                BeginInput(remoteVersion);
            }
            catch (Exception ex)
            {
                EmitLog("会话结束：" + ex.Message);
            }
            finally
            {
                Close();
            }
        }

        public void RunClient()
        {
            try
            {
                string tokenText = Encoding.UTF8.GetString(token);
                WriteAscii("EK2 " + AppInfo.Version + " " + tokenText + "\n");
                stream.ReadTimeout = 6000;
                string line = ReadLine(stream, 128);
                if (line == null)
                {
                    throw new IOException("手机无响应：请确认手机已开始键盘、ADB 已转发；若仍失败，请把手机端配对令牌改成接收器窗口的 " +
                        (tokenText.Length > 0 ? tokenText : "6 位令牌") + "，或清空手机令牌");
                }
                if (!line.StartsWith("OK", StringComparison.Ordinal))
                {
                    if (line.Trim().IndexOf("ERR token", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        Warn(ReceiverWarning.TokenMismatch, "ADB 会话结束：配对令牌不一致，请修改或清空手机端令牌");
                        return;
                    }
                    throw new IOException("手机拒绝连接：" + line.Trim());
                }
                string ack = line.Trim();
                string remoteVersion = "2.0.0";
                if (ack.StartsWith("OK 2 ", StringComparison.Ordinal))
                {
                    string rest = ack.Substring(5);
                    int split = rest.IndexOf(' ');
                    remoteVersion = split >= 0 ? rest.Substring(0, split) : rest;
                }
                stream.ReadTimeout = Timeout.Infinite;
                EmitLog("手机握手成功");
                BeginInput(remoteVersion);
            }
            catch (Exception ex)
            {
                EmitLog("ADB 会话结束：" + ex.Message);
            }
            finally
            {
                Close();
            }
        }

        private void Warn(ReceiverWarning kind, string message)
        {
            EmitLog(message);
            Warning?.Invoke(kind, message);
        }

        private void BeginInput(string remoteVersion)
        {
            if (!remoteVersion.Equals(AppInfo.Version, StringComparison.Ordinal))
            {
                Warn(ReceiverWarning.VersionMismatch,
                    "版本不一致：手机 v" + remoteVersion + "，接收器 v" + AppInfo.Version +
                    "（可以继续使用，建议更新）");
            }
            Connected?.Invoke(true);
            ReadLoop();
        }

        private void ReadLoop()
        {
            byte[] frame = new byte[Protocol.FrameLength];
            while (Volatile.Read(ref closed) == 0)
            {
                if (!ReadExact(frame, frame.Length)) break;
                HandleFrame(frame);
            }
        }

        private void HandleFrame(byte[] frame)
        {
            if (frame[0] != (byte)'E' || frame[1] != (byte)'K' || frame[2] != 1)
            {
                EmitLog("丢弃非法帧");
                return;
            }
            if (!Protocol.Verify(frame, token))
            {
                EmitLog("丢弃 HMAC 校验失败的帧");
                return;
            }
            int type = frame[3];
            int seq = Protocol.GetInt(frame, 4);
            int mods = frame[8];
            int count = frame[9];
            if (count > 6) return;
            int[] usages = new int[count];
            for (int i = 0; i < count; i++) usages[i] = frame[10 + i];

            switch (type)
            {
                case Protocol.TypeKey:
                    keyboard.Apply(mods, usages, EmitLog);
                    break;
                case Protocol.TypeRelease:
                    keyboard.ReleaseAll();
                    EmitLog("收到释放全部按键");
                    break;
                case Protocol.TypePing:
                    SendControl(Protocol.TypePong, seq);
                    break;
            }
        }

        private void SendControl(int type, int seq)
        {
            byte[] f = Protocol.ControlFrame(type, seq, token);
            lock (sync)
            {
                try
                {
                    stream.Write(f, 0, f.Length);
                }
                catch { }
            }
        }

        public void ReleaseAll()
        {
            keyboard.ReleaseAll();
            SendControl(Protocol.TypeRelease, 0);
        }

        public void Close()
        {
            if (Interlocked.Exchange(ref closed, 1) != 0) return;
            try { keyboard.Dispose(); }
            finally
            {
                client.Close();
                Closed?.Invoke();
            }
        }

        private bool ReadExact(byte[] buf, int len)
        {
            int off = 0;
            while (off < len)
            {
                int n;
                try { n = stream.Read(buf, off, len - off); }
                catch { return false; }
                if (n <= 0) return false;
                off += n;
            }
            return true;
        }

        private void WriteAscii(string s)
        {
            byte[] b = Encoding.UTF8.GetBytes(s);
            lock (sync)
            {
                stream.Write(b, 0, b.Length);
                stream.Flush();
            }
        }

        private static string ReadLine(Stream s, int max)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < max; i++)
            {
                int c = s.ReadByte();
                if (c < 0) return null;
                if (c == '\n') return sb.ToString();
                sb.Append((char)c);
            }
            return null;
        }

        private void EmitLog(string s)
        {
            var h = Log;
            if (h != null) h(s);
        }
    }
}
