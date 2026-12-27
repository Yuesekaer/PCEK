using System;
using System.Security.Cryptography;

namespace EmergencyKey
{
    internal static class Protocol
    {
        public const int FrameLength = 22;
        public const int TypeHello = 1;
        public const int TypeKey = 3;
        public const int TypeRelease = 4;
        public const int TypePing = 5;
        public const int TypePong = 6;

        public static byte[] ControlFrame(int type, int seq, byte[] token)
        {
            return KeyFrame(type, seq, 0, new int[0], token);
        }

        public static byte[] KeyFrame(int type, int seq, int mods, int[] usages, byte[] token)
        {
            byte[] b = new byte[FrameLength];
            b[0] = (byte)'E';
            b[1] = (byte)'K';
            b[2] = 1;
            b[3] = (byte)type;
            PutInt(b, 4, seq);
            b[8] = (byte)mods;
            int n = Math.Min(usages.Length, 6);
            b[9] = (byte)n;
            for (int i = 0; i < n; i++) b[10 + i] = (byte)usages[i];
            byte[] mac = Hmac(token, b, 0, 16);
            Array.Copy(mac, 0, b, 16, 6);
            return b;
        }

        public static bool Verify(byte[] frame, byte[] token)
        {
            byte[] mac = Hmac(token, frame, 0, 16);
            int diff = 0;
            for (int i = 0; i < 6; i++) diff |= mac[i] ^ frame[16 + i];
            return diff == 0;
        }

        private static byte[] Hmac(byte[] key, byte[] data, int off, int len)
        {
            byte[] k = key.Length == 0 ? new byte[] { 0x50, 0x4B } : key;
            using (var h = new HMACSHA256(k))
            {
                byte[] full = h.ComputeHash(data, off, len);
                byte[] r = new byte[6];
                Array.Copy(full, 0, r, 0, 6);
                return r;
            }
        }

        public static int GetInt(byte[] b, int off)
        {
            return (b[off] << 24) | (b[off + 1] << 16) | (b[off + 2] << 8) | b[off + 3];
        }

        private static void PutInt(byte[] b, int off, int v)
        {
            b[off] = (byte)(v >> 24);
            b[off + 1] = (byte)(v >> 16);
            b[off + 2] = (byte)(v >> 8);
            b[off + 3] = (byte)v;
        }
    }
}
