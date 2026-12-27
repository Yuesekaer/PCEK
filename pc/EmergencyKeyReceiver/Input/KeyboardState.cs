using System;
using System.Linq;

namespace EmergencyKey
{
    internal sealed class KeyboardState : IDisposable
    {
        // Frames, manual release and timer callbacks may arrive on different threads.
        private readonly object sync = new object();
        private bool closed;
        private int lastMods;
        private int[] lastUsages = new int[0];
        private System.Threading.Timer repeatTimer;
        private int repeatUsage;
        private int generation;

        // The decoder allocates a fresh usage array for each frame.
        public void Apply(int mods, int[] usages, Action<string> log)
        {
            lock (sync)
            {
                if (closed) return;
                Injector.Apply(mods, usages, lastMods, lastUsages, log);
                bool changed = !usages.SequenceEqual(lastUsages);
                lastMods = mods;
                lastUsages = usages;

                int candidate = 0;
                foreach (int u in usages)
                    if (u >= 0x04 && u <= 0xE7) candidate = u;
                if (!changed && repeatUsage == candidate) return;
                StopRepeat();
                if (candidate != 0) StartRepeat(candidate);
            }
        }

        private void StartRepeat(int usage)
        {
            repeatUsage = usage;
            int current = generation;
            repeatTimer = new System.Threading.Timer(delegate
            {
                lock (sync)
                {
                    // Dispose does not cancel callbacks already queued on the thread pool.
                    if (current == generation) Injector.Repeat(usage);
                }
            }, null, 480, 45);
        }

        private void StopRepeat()
        {
            generation++;
            repeatUsage = 0;
            repeatTimer?.Dispose();
            repeatTimer = null;
        }

        public void ReleaseAll()
        {
            lock (sync) ReleaseHeldKeys();
        }

        private void ReleaseHeldKeys()
        {
            StopRepeat();
            Injector.ReleaseAll(lastMods, lastUsages);
            lastMods = 0;
            lastUsages = new int[0];
        }

        public void Dispose()
        {
            lock (sync)
            {
                if (closed) return;
                closed = true;
                ReleaseHeldKeys();
            }
        }
    }
}
