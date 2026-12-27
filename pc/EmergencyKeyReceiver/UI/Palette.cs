using System;
using System.Drawing;

namespace EmergencyKey
{
    internal static class Palette
    {
        public static bool Dark;
        public static Color Ink;
        public static Color Surface;
        public static Color Raised;
        public static Color Hairline;
        public static Color Text;
        public static Color Muted;
        public static Color Dim;
        public static Color Accent;
        public static Color AccentInk;
        public static Color Mint;
        public static Color Amber;
        public static Color Error;
        public static Color LogBg;
        public static Color LogText;

        public static Color ActionText
        {
            get { return Dark ? Color.FromArgb(130, 180, 255) : Color.FromArgb(25, 98, 207); }
        }

        public static Color Blend(Color a, Color b, float amount)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * amount),
                                  (int)(a.G + (b.G - a.G) * amount),
                                  (int)(a.B + (b.B - a.B) * amount));
        }

        public static Color ActionFill(bool danger, bool pressed)
        {
            Color surface = danger
                ? (Dark ? Color.FromArgb(64, 36, 42) : Color.FromArgb(255, 238, 238))
                : (Dark ? Color.FromArgb(35, 54, 79) : Color.FromArgb(234, 242, 255));
            return pressed ? Blend(surface, danger ? Error : ActionText, .13f) : surface;
        }

        static Palette() { ApplyTheme(false); }

        public static void ApplyTheme(bool dark)
        {
            Dark = dark;
            if (dark)
            {
                Ink = Color.FromArgb(17, 19, 24);
                Surface = Color.FromArgb(27, 29, 35);
                Raised = Color.FromArgb(37, 40, 48);
                Hairline = Color.FromArgb(51, 55, 65);
                Text = Color.FromArgb(243, 244, 246);
                Muted = Color.FromArgb(161, 167, 179);
                Dim = Color.FromArgb(154, 164, 180);
                Accent = Color.FromArgb(91, 155, 255);
                AccentInk = Color.FromArgb(8, 16, 28);
                Mint = Color.FromArgb(52, 211, 153);
                Amber = Color.FromArgb(251, 191, 36);
                Error = Color.FromArgb(248, 113, 113);
                LogBg = Color.FromArgb(21, 23, 28);
                LogText = Color.FromArgb(201, 209, 217);
            }
            else
            {
                Ink = Color.FromArgb(244, 245, 247);
                Surface = Color.White;
                Raised = Color.FromArgb(242, 243, 245);
                Hairline = Color.FromArgb(229, 231, 235);
                Text = Color.FromArgb(17, 19, 24);
                Muted = Color.FromArgb(107, 114, 128);
                Dim = Color.FromArgb(99, 108, 122);
                Accent = Color.FromArgb(59, 130, 246);
                AccentInk = Color.White;
                Mint = Color.FromArgb(16, 185, 129);
                Amber = Color.FromArgb(217, 119, 6);
                Error = Color.FromArgb(220, 38, 38);
                LogBg = Color.FromArgb(247, 248, 250);
                LogText = Color.FromArgb(75, 85, 99);
            }
        }
    }
}
