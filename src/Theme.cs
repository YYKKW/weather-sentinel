using System;
using System.Drawing;
using System.Drawing.Text;

namespace WeatherAlert
{
    /// <summary>方案 B（侧栏仪表盘）设计令牌：颜色与字体。</summary>
    public static class Theme
    {
        // 主区
        public static readonly Color MainBg = Color.FromArgb(245, 246, 250);
        public static readonly Color Card = Color.White;
        public static readonly Color CardBorder = Color.FromArgb(230, 234, 242);
        public static readonly Color Divider = Color.FromArgb(238, 241, 246);
        public static readonly Color HoverBg = Color.FromArgb(246, 248, 252);
        public static readonly Color SelBg = Color.FromArgb(243, 245, 255);
        public static readonly Color Text = Color.FromArgb(15, 23, 42);
        public static readonly Color Text2 = Color.FromArgb(100, 116, 139);
        public static readonly Color Text3 = Color.FromArgb(148, 163, 184);
        public static readonly Color TextBody = Color.FromArgb(30, 41, 59);
        // 强调色（靛蓝）
        public static readonly Color Accent = Color.FromArgb(79, 70, 229);
        public static readonly Color AccentLite = Color.FromArgb(99, 102, 241);
        public static readonly Color AccentSoft = Color.FromArgb(232, 240, 255);
        public static readonly Color IndigoSoft = Color.FromArgb(236, 235, 255);
        public static readonly Color TealSoft = Color.FromArgb(221, 245, 241);
        public static readonly Color Teal = Color.FromArgb(14, 165, 160);
        public static readonly Color OrangeSoft = Color.FromArgb(255, 238, 221);
        public static readonly Color Orange = Color.FromArgb(234, 122, 21);
        public static readonly Color Blue = Color.FromArgb(59, 130, 246);
        // 状态
        public static readonly Color Ok = Color.FromArgb(16, 185, 129);
        public static readonly Color OkDark = Color.FromArgb(4, 120, 87);
        public static readonly Color OkSoft = Color.FromArgb(236, 253, 243);
        public static readonly Color OkBorder = Color.FromArgb(201, 241, 220);
        public static readonly Color Warn = Color.FromArgb(180, 83, 9);
        public static readonly Color WarnSoft = Color.FromArgb(255, 247, 237);
        public static readonly Color WarnBorder = Color.FromArgb(253, 230, 180);
        public static readonly Color Err = Color.FromArgb(220, 38, 38);
        public static readonly Color ErrSoft = Color.FromArgb(254, 242, 242);
        public static readonly Color ErrBorder = Color.FromArgb(254, 215, 215);
        // 侧栏
        public static readonly Color SideTop = Color.FromArgb(17, 30, 51);
        public static readonly Color SideBottom = Color.FromArgb(12, 22, 38);
        public static readonly Color SideText = Color.FromArgb(159, 176, 199);
        public static readonly Color SideTextOn = Color.FromArgb(224, 231, 255);
        public static readonly Color SideMuted = Color.FromArgb(91, 107, 130);
        public static readonly Color SideGlow = Color.FromArgb(129, 140, 248);
        public static readonly Color SideCard = Color.FromArgb(29, 43, 66);
        public static readonly Color SideBorder = Color.FromArgb(44, 60, 86);

        static string numFamily = Pick(new string[] { "Segoe UI Variable Display", "Segoe UI Light", "Segoe UI", "Microsoft YaHei UI" });
        static string uiFamily = Pick(new string[] { "Microsoft YaHei UI", "Microsoft YaHei", "Segoe UI" });

        static string Pick(string[] names)
        {
            try
            {
                using (InstalledFontCollection fc = new InstalledFontCollection())
                {
                    foreach (string n in names)
                        foreach (FontFamily f in fc.Families)
                            if (f.Name == n) return n;
                }
            }
            catch { }
            return names[names.Length - 1];
        }

        // 正文
        public static readonly Font FBase = new Font(uiFamily, 9f);
        public static readonly Font FBold = new Font(uiFamily, 9f, FontStyle.Bold);
        public static readonly Font FSub = new Font(uiFamily, 8.5f);
        public static readonly Font FSmall = new Font(uiFamily, 8f);
        public static readonly Font FSmallB = new Font(uiFamily, 8f, FontStyle.Bold);
        public static readonly Font FTiny = new Font(uiFamily, 7.5f);
        public static readonly Font FBtn = new Font(uiFamily, 9.5f, FontStyle.Bold);
        public static readonly Font FName = new Font(uiFamily, 10.5f, FontStyle.Bold);
        public static readonly Font FSec = new Font(uiFamily, 10f, FontStyle.Bold);
        public static readonly Font FPageTitle = new Font(uiFamily, 15f, FontStyle.Bold);
        public static readonly Font FStat = new Font(uiFamily, 17f, FontStyle.Bold);
        public static readonly Font FCardTitle = new Font(uiFamily, 9.5f, FontStyle.Bold);
        public static readonly Font FNumBig = new Font(numFamily, 31f, FontStyle.Regular);
        public static readonly Font FNumUnit = new Font(numFamily, 15f, FontStyle.Regular);
        // 仅用于自动换行的段落（弹窗/说明）
        public static readonly Font FBody = new Font(uiFamily, 9.5f);
    }
}
