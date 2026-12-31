using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace WeatherAlert
{
    /// <summary>深色侧栏：品牌、导航（规则/提醒记录/流量/设置）、底部监视状态卡与暂停按钮。</summary>
    public class SideBar : Control
    {
        public event Action<int> NavClicked;
        public event Action PauseClicked;

        int active;
        string statusKind = "start";
        bool paused;
        DateTime lastUpdated = DateTime.MinValue, nextCheckAt = DateTime.MinValue;
        int rulesTotal, rulesEnabled, historyCount, pollMinutes = 10;
        int hoverNav = -1;
        bool hoverPause;

        static readonly string[] NavNames = { "规则", "提醒记录", "流量", "设置" };
        static readonly string[] NavIcons = { "list", "clock", "bars", "sliders" };
        static readonly Font FNav = new Font("Microsoft YaHei UI", 9.5f);
        static readonly Font FNavB = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
        static readonly Font FBrand = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold);
        static readonly Font FTag = new Font("Segoe UI", 6.5f, FontStyle.Bold);
        static readonly Font FState = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);

        public SideBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Width = 184;
            TabStop = false;
        }

        public int ActiveIndex { get { return active; } set { if (active != value) { active = value; Invalidate(); } } }

        public void SetState(int activeIdx, string kind, bool isPaused, DateTime lastUpd, DateTime nextChk,
            int rTotal, int rEnabled, int histCount, int pollMin)
        {
            active = activeIdx; statusKind = kind; paused = isPaused;
            lastUpdated = lastUpd; nextCheckAt = nextChk;
            rulesTotal = rTotal; rulesEnabled = rEnabled; historyCount = histCount; pollMinutes = pollMin;
            Invalidate();
        }

        static Rectangle NavRect(int i) { return new Rectangle(10, 96 + i * 44, 164, 40); }
        Rectangle MonitorRect() { return new Rectangle(12, Height - 134, 160, 120); }
        Rectangle PauseRect() { return new Rectangle(24, Height - 54, 136, 28); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (LinearGradientBrush bg = new LinearGradientBrush(new Rectangle(0, 0, Width, Height + 1), Theme.SideTop, Theme.SideBottom, 90f))
                g.FillRectangle(bg, 0, 0, Width, Height);

            // 品牌
            RectangleF bi = new RectangleF(18, 18, 30, 30);
            using (LinearGradientBrush lb = new LinearGradientBrush(new RectangleF(16, 16, 34, 34), Color.FromArgb(129, 140, 248), Color.FromArgb(79, 70, 229), 55f))
                UiKit.FillRound(g, bi, 9f, lb);
            Icons.Draw(g, "cloud_rain", new RectangleF(23, 22.5f, 20, 21), Color.White);
            UiKit.Text(g, "天气提醒", FBrand, Color.FromArgb(248, 250, 252), 57, 17);
            UiKit.Text(g, "WEATHER ALERT", FTag, Color.FromArgb(100, 116, 139), 58, 37);

            UiKit.Text(g, "导航", Theme.FSmall, Theme.SideMuted, 20, 72);
            for (int i = 0; i < 4; i++) DrawNav(g, i);
            DrawMonitor(g);
        }

        void DrawNav(Graphics g, int i)
        {
            Rectangle r = NavRect(i);
            bool on = i == active;
            bool hv = i == hoverNav;
            if (on)
            {
                UiKit.FillRound(g, r, 10f, Color.FromArgb(44, 99, 102, 241));
                UiKit.FillRound(g, new RectangleF(4, r.Y + 10, 3, 20), 1.5f, Theme.SideGlow);
            }
            else if (hv) UiKit.FillRound(g, r, 10f, Color.FromArgb(20, 255, 255, 255));

            Color fg = on ? Theme.SideTextOn : (hv ? Color.FromArgb(203, 213, 225) : Theme.SideText);
            Icons.Draw(g, NavIcons[i], new RectangleF(r.X + 12, r.Y + 11, 18, 18), fg);
            UiKit.Text(g, NavNames[i], on ? FNavB : FNav, fg, r.X + 40, r.Y + 10);

            int count = i == 0 ? rulesTotal : (i == 1 ? historyCount : -1);
            if (count >= 0)
            {
                string cs = count.ToString();
                Size ms = UiKit.Measure(cs, Theme.FSmallB);
                int bw = Math.Max(22, ms.Width + 12);
                RectangleF br = new RectangleF(r.Right - 10 - bw, r.Y + 10, bw, 20);
                UiKit.FillRound(g, br, 10f, on ? Color.FromArgb(96, 129, 140, 248) : Color.FromArgb(28, 148, 163, 184));
                UiKit.TextCenter(g, cs, Theme.FSmallB, on ? Theme.SideTextOn : Theme.SideText, new Rectangle((int)br.X, (int)br.Y - 1, (int)br.Width, (int)br.Height));
            }
        }

        void DrawMonitor(Graphics g)
        {
            RectangleF card = MonitorRect();
            UiKit.FillRound(g, card, 12f, Color.FromArgb(18, 255, 255, 255));
            UiKit.DrawRound(g, card, 12f, Color.FromArgb(26, 255, 255, 255), 1f);
            float x = card.X + 12, y = card.Y + 14;

            Color dotC; string st; Color stC;
            if (statusKind == "ok") { dotC = Color.FromArgb(74, 222, 128); st = "监视中"; stC = Color.FromArgb(134, 239, 172); }
            else if (statusKind == "paused") { dotC = Color.FromArgb(251, 191, 36); st = "已暂停提醒"; stC = Color.FromArgb(253, 230, 138); }
            else if (statusKind == "err") { dotC = Color.FromArgb(248, 113, 113); st = "更新失败"; stC = Color.FromArgb(252, 165, 165); }
            else { dotC = Color.FromArgb(148, 163, 184); st = "启动中"; stC = Color.FromArgb(203, 213, 225); }

            using (SolidBrush glow = new SolidBrush(Color.FromArgb(44, dotC))) g.FillEllipse(glow, x - 3, y - 1, 13, 13);
            using (SolidBrush db = new SolidBrush(dotC)) g.FillEllipse(db, x + 1.5f, y + 2.5f, 7, 7);
            UiKit.Text(g, st, FState, stC, x + 17, y - 1);

            string l1 = lastUpdated == DateTime.MinValue ? "—" : lastUpdated.ToString("HH:mm:ss");
            UiKit.Text(g, l1, Theme.FSmallB, Color.FromArgb(203, 213, 225), x, y + 26);
            UiKit.Text(g, " 上次更新", Theme.FSmall, Color.FromArgb(138, 156, 180), x + UiKit.MeasureW(l1, Theme.FSmallB), y + 26);

            string l2time = nextCheckAt > DateTime.Now ? nextCheckAt.ToString("HH:mm") : "—";
            if (statusKind == "paused")
            {
                UiKit.Text(g, "已暂停 · 点下方恢复", Theme.FSmall, Color.FromArgb(138, 156, 180), x, y + 45);
            }
            else if (statusKind == "err")
            {
                UiKit.Text(g, "失败将自动重试", Theme.FSmall, Color.FromArgb(138, 156, 180), x, y + 45);
            }
            else
            {
                string pre = "下次 ";
                UiKit.Text(g, pre, Theme.FSmall, Color.FromArgb(138, 156, 180), x, y + 45);
                float px2 = x + UiKit.MeasureW(pre, Theme.FSmall);
                UiKit.Text(g, l2time, Theme.FSmallB, Color.FromArgb(203, 213, 225), px2, y + 45);
                UiKit.Text(g, " · 每 " + pollMinutes + " 分", Theme.FSmall, Color.FromArgb(138, 156, 180), px2 + UiKit.MeasureW(l2time, Theme.FSmallB), y + 45);
            }

            Rectangle pr = PauseRect();
            UiKit.FillRound(g, pr, 8f, hoverPause ? Color.FromArgb(36, 255, 255, 255) : Color.FromArgb(18, 255, 255, 255));
            UiKit.DrawRound(g, new RectangleF(pr.X + 0.5f, pr.Y + 0.5f, pr.Width - 1, pr.Height - 1), 8f, Color.FromArgb(36, 255, 255, 255), 1f);
            UiKit.TextCenter(g, paused ? "恢复提醒" : "暂停提醒", Theme.FSmallB, Color.FromArgb(226, 232, 240), pr);
        }

        int NavAt(Point p)
        {
            for (int i = 0; i < 4; i++) if (NavRect(i).Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int hn = NavAt(e.Location);
            bool hp = PauseRect().Contains(e.Location);
            if (hn != hoverNav || hp != hoverPause)
            {
                hoverNav = hn; hoverPause = hp;
                Cursor = (hn >= 0 || hp) ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (hoverNav != -1 || hoverPause) { hoverNav = -1; hoverPause = false; Invalidate(); }
            base.OnMouseLeave(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                int n = NavAt(e.Location);
                if (n >= 0)
                {
                    Action<int> h = NavClicked;
                    if (h != null) h(n);
                }
                else if (PauseRect().Contains(e.Location))
                {
                    Action h2 = PauseClicked;
                    if (h2 != null) h2();
                }
            }
            base.OnMouseClick(e);
        }
    }
}
