using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace WeatherAlert
{
    /// <summary>右下角提醒卡片（方案 B 风格）：白底圆角卡 + 靛蓝图标徽章，整卡自绘，点击任意处关闭，N 秒自动消失。</summary>
    public class PopupForm : Form
    {
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        readonly string title, body;
        readonly int bodyW, bodyH, bodyTopCss;
        static readonly Font FTitle = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
        static readonly Font FBody = new Font("Microsoft YaHei UI", 10f);
        static readonly Font FHint = new Font("Microsoft YaHei UI", 8f);

        public PopupForm(string title, string body, int seconds)
        {
            this.title = title;
            this.body = body;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = Color.White;
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.None;
            Text = "天气提醒";
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            const int w = 384, pad = 16;
            const int textX = 70;
            bodyW = w - textX - pad;
            Size bs = TextRenderer.MeasureText(body, FBody, new Size(bodyW, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            bodyH = Math.Max(22, bs.Height + 2);
            bodyTopCss = 36;
            int contentBottom = Math.Max(pad + 42, bodyTopCss + bodyH);
            int h = contentBottom + 30;
            ClientSize = new Size(w, h);

            using (GraphicsPath gp = UiKit.Round(new RectangleF(0, 0, w, h), 16f))
                Region = new Region(gp);

            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(wa.Right - w - 18, wa.Bottom - h - 18);

            timer.Interval = Math.Max(2, seconds) * 1000;
            timer.Tick += delegate { timer.Stop(); Close(); };
            timer.Start();
            Click += delegate { Close(); };
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000 | 0x00000080 | 0x00000008; // NOACTIVATE | TOOLWINDOW | TOPMOST
                cp.ClassStyle |= 0x00020000; // CS_DROPSHADOW
                return cp;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.White);
            RectangleF card = new RectangleF(0.5f, 0.5f, ClientSize.Width - 1.5f, ClientSize.Height - 1.5f);
            UiKit.DrawRound(g, card, 16f, Color.FromArgb(224, 230, 240), 1f);

            // 应用图标徽章
            RectangleF badge = new RectangleF(16, 16, 40, 40);
            using (LinearGradientBrush lb = new LinearGradientBrush(new RectangleF(14, 14, 44, 44), Color.FromArgb(129, 140, 248), Color.FromArgb(79, 70, 229), 55f))
                UiKit.FillRound(g, badge, 11f, lb);
            Icons.Draw(g, "cloud_rain", new RectangleF(23, 22, 26, 27), Color.White);

            UiKit.Text(g, title, FTitle, Theme.Text, 70, 13);
            UiKit.TextRight(g, "现在", Theme.FSmall, Theme.Text3, new Rectangle(ClientSize.Width - 70, 14, 54, 16));
            TextRenderer.DrawText(g, body, FBody, new Rectangle(70, bodyTopCss, bodyW, bodyH + 8), Color.FromArgb(30, 41, 59),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            UiKit.TextRight(g, "点击关闭", FHint, Theme.Text3, new Rectangle(ClientSize.Width - 110, ClientSize.Height - 24, 94, 16));
        }
    }
}
