using System;

namespace EmergencyKey
{
    internal abstract class Link
    {
        public event Action<string> Log;
        public event Action<bool, string> Status;

        public event Action<ReceiverWarning, string> Warning;

        protected void Attach(Session session)
        {
            session.Log += EmitLog;
            session.Warning += (kind, detail) => Warning?.Invoke(kind, detail);
        }

        protected void EmitLog(string s)
        {
            var h = Log;
            if (h != null) h(s);
        }

        protected void EmitStatus(bool connected, string s)
        {
            var h = Status;
            if (h != null) h(connected, s);
        }

        public abstract void Start();
        public abstract void Stop();
        public abstract void ReleaseAll();
    }
}
