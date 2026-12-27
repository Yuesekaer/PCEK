using System;
using System.IO;
using System.Security.Cryptography;

namespace EmergencyKey
{
    internal sealed class Config
    {
        public int Port = 9090;
        public int AdbPort = 58400;
        public string Token = "";
        public string AdbPath = "";
        public bool DarkTheme = false;

        private static string PathFile
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PCEK.ini"); }
        }

        public static Config Load()
        {
            var c = new Config();
            try
            {
                if (File.Exists(PathFile))
                {
                    foreach (string raw in File.ReadAllLines(PathFile))
                    {
                        string line = raw.Trim();
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;
                        string k = line.Substring(0, eq).Trim().ToLowerInvariant();
                        string v = line.Substring(eq + 1).Trim();
                        if (k == "port") int.TryParse(v, out c.Port);
                        else if (k == "adbport") int.TryParse(v, out c.AdbPort);
                        else if (k == "token") c.Token = v;
                        else if (k == "adbpath") c.AdbPath = v;
                        else if (k == "theme") c.DarkTheme = v.Equals("dark", StringComparison.OrdinalIgnoreCase);
                    }
                }
            }
            catch { }
            if (c.Port <= 0 || c.Port > 65535) c.Port = 9090;
            if (c.AdbPort <= 0 || c.AdbPort > 65535) c.AdbPort = 58400;
            return c;
        }

        public void Save()
        {
            try
            {
                File.WriteAllText(PathFile,
                    "port=" + Port + "\r\nadbport=" + AdbPort + "\r\ntoken=" + Token +
                    "\r\nadbpath=" + AdbPath + "\r\ntheme=" + (DarkTheme ? "dark" : "light") + "\r\n");
            }
            catch { }
        }

        public static string NewToken()
        {
            var bytes = new byte[4];
            using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(bytes);
            int v = (int)(BitConverter.ToUInt32(bytes, 0) % 1000000);
            return v.ToString("D6");
        }
    }
}
