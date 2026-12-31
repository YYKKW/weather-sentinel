using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace WeatherAlert
{
    /// <summary>自绘控件通用工具。</summary>
    public static class UiKit
    {
        public static GraphicsPath Round(RectangleF r, float rad)
        {
            GraphicsPath p = new GraphicsPath();
            float d = rad * 2f;
            if (d <= 0.5f) { p.AddRectangle(r); return p; }
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRound(Graphics g, RectangleF r, float rad, Color c)
        {
            using (GraphicsPath p = Round(r, rad)) using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, p);
        }

        public static void FillRound(Graphics g, RectangleF r, float rad, Brush b)
        {
            using (GraphicsPath p = Round(r, rad)) g.FillPath(b, p);
        }

        public static void DrawRound(Graphics g, RectangleF r, float rad, Color c, float w)
        {
            using (GraphicsPath p = Round(r, rad)) using (Pen pen = new Pen(c, w)) g.DrawPath(pen, p);
        }

        /// <summary>左对齐单行文字（NoPadding，坐标即文字左上角）。</summary>
        public static void Text(Graphics g, string s, Font f, Color c, float x, float y)
        {
            TextRenderer.DrawText(g, s, f, new Point((int)Math.Round(x), (int)Math.Round(y)), c,
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        public static void Text(Graphics g, string s, Font f, Color c, Point pt)
        {
            TextRenderer.DrawText(g, s, f, pt, c, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        public static Size Measure(string s, Font f)
        {
            return TextRenderer.MeasureText(s, f, new Size(4000, 400), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        public static float MeasureW(string s, Font f)
        {
            return TextRenderer.MeasureText(s, f, new Size(4000, 400), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
        }

        public static void TextCenter(Graphics g, string s, Font f, Color c, Rectangle r)
        {
            TextRenderer.DrawText(g, s, f, r, c, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        public static void TextRight(Graphics g, string s, Font f, Color c, Rectangle r)
        {
            TextRenderer.DrawText(g, s, f, r, c, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        public static void TextVCenter(Graphics g, string s, Font f, Color c, float x, Rectangle r)
        {
            TextRenderer.DrawText(g, s, f, new Rectangle((int)x, r.Y, 3000, r.Height), c, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        /// <summary>绘制胶囊标签，返回宽度。x,y 为左上角。</summary>
        public static int Pill(Graphics g, string text, Font f, Color bg, Color fg, Color border, float x, float y, float padX, float h)
        {
            Size sz = Measure(text, f);
            float w = sz.Width + padX * 2;
            RectangleF r = new RectangleF(x, y, w, h);
            FillRound(g, r, h / 2f, bg);
            if (border.A > 0) DrawRound(g, new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1f, r.Height - 1f), h / 2f, border, 1f);
            TextCenter(g, text, f, fg, new Rectangle((int)x, (int)Math.Round(y) - 1, (int)Math.Round(w), (int)Math.Round(h)));
            return (int)Math.Round(w);
        }

        public static Color Blend(Color a, Color b, float t)
        {
            if (t < 0) t = 0; if (t > 1) t = 1;
            return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }
    }

    public enum BtnKind { Primary, Secondary, Ghost }

    /// <summary>圆角按钮（自绘）：Primary=靛蓝渐变、Secondary=白底描边、Ghost=文字按钮。</summary>
    public class UiButton : Control
    {
        public BtnKind Kind = BtnKind.Primary;
        public int Radius = 10;
        public bool Pill = false;
        public Color BgFill = Theme.MainBg;
        bool hover, down;

        public UiButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Font = Theme.FBtn;
            Cursor = Cursors.Hand;
            TabStop = false;
            Size = new Size(100, 34);
        }

        public void SetKind(BtnKind k, Color bg) { Kind = k; BgFill = bg; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BgFill);
            float rad = Pill ? Height / 2f : Radius;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Rectangle textRect = new Rectangle(0, down ? 1 : 0, Width, Height);
            if (!Enabled)
            {
                UiKit.FillRound(g, r, rad, Color.FromArgb(233, 237, 243));
                UiKit.TextCenter(g, Text, Font, Color.FromArgb(148, 163, 184), textRect);
                return;
            }
            if (Kind == BtnKind.Primary)
            {
                Color c1 = hover ? Color.FromArgb(112, 114, 246) : Color.FromArgb(99, 102, 241);
                Color c2 = hover ? Color.FromArgb(94, 86, 236) : Color.FromArgb(79, 70, 229);
                if (down) { c1 = Color.FromArgb(86, 78, 225); c2 = Color.FromArgb(72, 64, 215); }
                using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(0, 0, Width, Height + 1), c1, c2, 90f))
                    UiKit.FillRound(g, r, rad, b);
                UiKit.TextCenter(g, Text, Font, Color.White, textRect);
            }
            else if (Kind == BtnKind.Secondary)
            {
                Color bg = down ? Color.FromArgb(237, 240, 246) : (hover ? Color.FromArgb(245, 247, 251) : Color.White);
                UiKit.FillRound(g, r, rad, bg);
                UiKit.DrawRound(g, r, rad, Color.FromArgb(220, 226, 236), 1f);
                UiKit.TextCenter(g, Text, Font, Color.FromArgb(51, 65, 85), textRect);
            }
            else
            {
                if (hover || down) UiKit.FillRound(g, r, rad, Color.FromArgb(232, 236, 252));
                UiKit.TextCenter(g, Text, Font, Theme.Accent, textRect);
            }
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
    }

    /// <summary>开关（自绘）：开启靛蓝渐变，关闭灰色。</summary>
    public class ToggleSwitch : Control
    {
        bool check, hover;
        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return check; }
            set
            {
                if (check == value) return;
                check = value;
                Invalidate();
                EventHandler h = CheckedChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        public ToggleSwitch()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(42, 24);
            Cursor = Cursors.Hand;
            TabStop = false;
            BackColor = Color.White;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            if (Enabled) g.Clear(BackColor);
            RectangleF track = new RectangleF(1f, 1f, Width - 2f, Height - 2f);
            float rad = track.Height / 2f;
            if (!Enabled) UiKit.FillRound(g, track, rad, Color.FromArgb(224, 229, 238));
            else if (check)
            {
                using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(0, 0, Width, Height + 1), Color.FromArgb(99, 102, 241), Color.FromArgb(79, 70, 229), 90f))
                    UiKit.FillRound(g, track, rad, b);
            }
            else UiKit.FillRound(g, track, rad, hover ? Color.FromArgb(202, 210, 222) : Color.FromArgb(214, 220, 230));
            float d = Height - 7f;
            float kx = check ? Width - 3.5f - d : 3.5f;
            using (SolidBrush sh = new SolidBrush(Color.FromArgb(26, 15, 23, 42))) g.FillEllipse(sh, kx, 4.6f, d, d);
            using (SolidBrush wb = new SolidBrush(Color.White)) g.FillEllipse(wb, kx, 3.5f, d, d);
        }

        protected override void OnClick(EventArgs e)
        {
            if (Enabled) Checked = !Checked;
            base.OnClick(e);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnBackColorChanged(EventArgs e) { Invalidate(); base.OnBackColorChanged(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    }

    /// <summary>线性图标与小图形（GDI+ 矢量绘制，24 网格设计）。</summary>
    public static class Icons
    {
        // ---------- 24 网格描边/填充图标 ----------
        public static void Draw(Graphics g, string kind, RectangleF r, Color c)
        {
            float s = (float)Math.Min(r.Width, r.Height) / 24f;
            float ox = r.X + (r.Width - 24f * s) / 2f;
            float oy = r.Y + (r.Height - 24f * s) / 2f;
            GraphicsState st = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(ox, oy);
            g.ScaleTransform(s, s);
            using (SolidBrush br = new SolidBrush(c))
            using (Pen pen = new Pen(c, 1.9f))
            {
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
                switch (kind)
                {
                    case "cloud_rain":
                        Cloud(g, br, 12f, 10.2f, 0.92f);
                        Drop(g, pen, 8.6f, 17.6f);
                        Drop(g, pen, 12f, 17.6f);
                        Drop(g, pen, 15.4f, 17.6f);
                        break;
                    case "umbrella":
                        g.FillPie(br, 3.6f, 3.6f, 16.8f, 16.8f, 180f, 180f);
                        g.FillRectangle(br, 11.1f, 11.4f, 1.8f, 6.4f);
                        using (Pen hp = new Pen(c, 1.9f)) { hp.StartCap = LineCap.Round; hp.EndCap = LineCap.Round; g.DrawArc(hp, 12.0f, 15.6f, 4.6f, 4.4f, 0f, 180f); }
                        break;
                    case "sun_cloud":
                        g.FillEllipse(br, 14.6f, 3.2f, 6.4f, 6.4f);
                        Cloud(g, br, 10.2f, 14.2f, 0.78f);
                        break;
                    case "thermo":
                        UiKit.FillRound(g, new RectangleF(9.6f, 3.2f, 4.8f, 14f), 2.4f, c);
                        g.FillEllipse(br, 7.9f, 13.4f, 8.2f, 8.2f);
                        using (Pen wp = new Pen(Color.White, 1.5f)) { wp.StartCap = LineCap.Round; wp.EndCap = LineCap.Round; g.DrawLine(wp, 12f, 8.4f, 12f, 16f); }
                        break;
                    case "wind":
                        {
                            Pen p2 = new Pen(c, 1.9f); p2.StartCap = LineCap.Round; p2.EndCap = LineCap.Round;
                            g.DrawLine(p2, 3.6f, 8.4f, 13.8f, 8.4f);
                            g.DrawArc(p2, 13.4f, 5.6f, 5.6f, 5.6f, 270f, 190f);
                            g.DrawLine(p2, 3.6f, 12.6f, 16.6f, 12.6f);
                            g.DrawArc(p2, 15.2f, 12.4f, 5.2f, 5.2f, 270f, 170f);
                            g.DrawLine(p2, 5.2f, 16.8f, 11.2f, 16.8f);
                            g.DrawArc(p2, 9.4f, 14.6f, 4.4f, 4.4f, 270f, 150f);
                            p2.Dispose();
                        }
                        break;
                    case "gauge":
                        {
                            Pen p2 = new Pen(c, 2.3f); p2.StartCap = LineCap.Round; p2.EndCap = LineCap.Round;
                            g.DrawArc(p2, 3.8f, 5.2f, 16.4f, 16.4f, 180f, 180f);
                            g.DrawLine(p2, 12f, 14.2f, 15.8f, 9.4f);
                            g.FillEllipse(br, 10.1f, 12.3f, 3.8f, 3.8f);
                            p2.Dispose();
                        }
                        break;
                    case "calendar":
                        {
                            Pen p2 = new Pen(c, 1.8f); p2.LineJoin = LineJoin.Round;
                            using (GraphicsPath p = UiKit.Round(new RectangleF(3.8f, 5.4f, 16.4f, 14.6f), 2.6f)) g.DrawPath(p2, p);
                            g.DrawLine(p2, 3.8f, 10.2f, 20.2f, 10.2f);
                            g.DrawLine(p2, 8.2f, 3.4f, 8.2f, 7f);
                            g.DrawLine(p2, 15.8f, 3.4f, 15.8f, 7f);
                            g.FillEllipse(br, 10.1f, 12.8f, 3.8f, 3.8f);
                            p2.Dispose();
                        }
                        break;
                    case "drop":
                        using (GraphicsPath p = new GraphicsPath())
                        {
                            p.AddEllipse(7f, 10.2f, 10f, 10f);
                            p.AddPolygon(new PointF[] { new PointF(12f, 2.8f), new PointF(7.4f, 12.6f), new PointF(16.6f, 12.6f) });
                            g.FillPath(br, p);
                        }
                        break;
                    case "bars":
                        UiKit.FillRound(g, new RectangleF(4f, 12.5f, 4.2f, 8f), 1.4f, c);
                        UiKit.FillRound(g, new RectangleF(9.9f, 7.5f, 4.2f, 13f), 1.4f, c);
                        UiKit.FillRound(g, new RectangleF(15.8f, 10f, 4.2f, 10.5f), 1.4f, c);
                        break;
                    case "clock":
                        {
                            Pen p2 = new Pen(c, 1.9f); p2.StartCap = LineCap.Round; p2.EndCap = LineCap.Round;
                            g.DrawEllipse(p2, 4f, 4f, 16f, 16f);
                            g.DrawLine(p2, 12f, 8f, 12f, 12.4f);
                            g.DrawLine(p2, 12f, 12.4f, 15.4f, 14.4f);
                            p2.Dispose();
                        }
                        break;
                    case "sliders":
                        {
                            Pen p2 = new Pen(c, 1.9f); p2.StartCap = LineCap.Round; p2.EndCap = LineCap.Round;
                            g.DrawLine(p2, 4f, 7.4f, 20f, 7.4f);
                            g.DrawLine(p2, 4f, 12f, 20f, 12f);
                            g.DrawLine(p2, 4f, 16.6f, 20f, 16.6f);
                            g.FillEllipse(new SolidBrush(Theme.SideTop), 12.6f, 5.2f, 4.4f, 4.4f);
                            g.FillEllipse(new SolidBrush(Theme.SideTop), 6.4f, 9.8f, 4.4f, 4.4f);
                            g.FillEllipse(new SolidBrush(Theme.SideTop), 13.4f, 14.4f, 4.4f, 4.4f);
                            using (Pen kp = new Pen(c, 1.7f)) { g.DrawEllipse(kp, 12.6f, 5.2f, 4.4f, 4.4f); g.DrawEllipse(kp, 6.4f, 9.8f, 4.4f, 4.4f); g.DrawEllipse(kp, 13.4f, 14.4f, 4.4f, 4.4f); }
                            p2.Dispose();
                        }
                        break;
                    case "list":
                        {
                            Pen p2 = new Pen(c, 1.9f); p2.StartCap = LineCap.Round; p2.EndCap = LineCap.Round;
                            g.DrawLine(p2, 4.4f, 7f, 19.6f, 7f);
                            g.DrawLine(p2, 4.4f, 12f, 19.6f, 12f);
                            g.DrawLine(p2, 4.4f, 17f, 13f, 17f);
                            p2.Dispose();
                            g.FillEllipse(br, 15.2f, 14.6f, 4.8f, 4.8f);
                        }
                        break;
                    default:
                        g.FillEllipse(br, 5, 5, 14, 14);
                        break;
                }
            }
            g.Restore(st);
        }

        static void Drop(Graphics g, Pen pen, float x, float y)
        {
            g.DrawLine(pen, x, y, x - 0.9f, y + 2.8f);
        }

        /// <summary>云朵剪影（局部坐标，中心 cx,cy，缩放 k）。</summary>
        public static void Cloud(Graphics g, Brush b, float cx, float cy, float k)
        {
            GraphicsState st = g.Save();
            g.TranslateTransform(cx, cy);
            g.ScaleTransform(k, k);
            g.FillEllipse(b, -6.8f, -2.2f, 6.8f, 6.8f);   // 左
            g.FillEllipse(b, -3.8f, -5.1f, 8.8f, 8.8f);   // 中上
            g.FillEllipse(b, 1.0f, -1.8f, 6.4f, 6.4f);    // 右
            UiKit.FillRound(g, new RectangleF(-3.4f, 0.4f, 7.6f, 4.4f), 2.2f, b);
            g.Restore(st);
        }

        public static void Sun(Graphics g, float cx, float cy, float rad, Color c)
        {
            using (SolidBrush b = new SolidBrush(c))
            using (Pen p = new Pen(c, Math.Max(1.6f, rad * 0.2f)))
            {
                p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                g.FillEllipse(b, cx - rad, cy - rad, rad * 2f, rad * 2f);
                float r1 = rad * 1.5f, r2 = rad * 2.05f;
                for (int i = 0; i < 8; i++)
                {
                    double a = Math.PI / 4.0 * i;
                    g.DrawLine(p, cx + (float)Math.Cos(a) * r1, cy + (float)Math.Sin(a) * r1,
                                  cx + (float)Math.Cos(a) * r2, cy + (float)Math.Sin(a) * r2);
                }
            }
        }

        /// <summary>天气卡右侧圆形图标：浅蓝渐变圆底 + 天气图形。</summary>
        public static void DrawWeather(Graphics g, RectangleF circle, int cat, bool wet)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath gp = new GraphicsPath())
            {
                gp.AddEllipse(circle);
                using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(circle.X - 2, circle.Y - 2, circle.Width + 4, circle.Height + 4),
                    Color.FromArgb(255, 255, 255), Color.FromArgb(191, 219, 254), 55f))
                    g.FillPath(b, gp);
                using (Pen ring = new Pen(Color.FromArgb(219, 234, 254), 1.4f)) g.DrawPath(ring, gp);
            }
            float cx = circle.X + circle.Width / 2f, cy = circle.Y + circle.Height / 2f;
            float k = circle.Width / 74f;
            Color blue = Color.FromArgb(37, 99, 235);
            Color sky = Color.FromArgb(59, 130, 246);
            if (wet || cat == 4 || cat == 5 || cat == 7)
            {
                using (SolidBrush b = new SolidBrush(blue))
                {
                    Cloud(g, b, cx - 2 * k, cy - 4 * k, 1.28f * k);
                    using (Pen p = new Pen(sky, 2.3f * k)) { p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                        g.DrawLine(p, cx - 10 * k, cy + 15 * k, cx - 12 * k, cy + 21 * k);
                        g.DrawLine(p, cx - 1 * k, cy + 15 * k, cx - 3 * k, cy + 21 * k);
                        g.DrawLine(p, cx + 8 * k, cy + 15 * k, cx + 6 * k, cy + 21 * k);
                    }
                }
            }
            else if (cat == 6)
            {
                using (SolidBrush b = new SolidBrush(blue))
                {
                    Cloud(g, b, cx - 2 * k, cy - 4 * k, 1.28f * k);
                    for (int i = 0; i < 3; i++)
                        g.FillEllipse(b, cx - 13 * k + i * 9 * k, cy + 17 * k, 4.2f * k, 4.2f * k);
                }
            }
            else if (cat == 2 || cat == 3)
            {
                using (SolidBrush b = new SolidBrush(blue)) Cloud(g, b, cx, cy - 1 * k, 1.42f * k);
            }
            else if (cat == 1)
            {
                Sun(g, cx + 8 * k, cy - 7 * k, 6.5f * k, sky);
                using (SolidBrush b = new SolidBrush(blue)) Cloud(g, b, cx - 5 * k, cy + 3 * k, 1.22f * k);
            }
            else
            {
                Sun(g, cx, cy, 9.5f * k, sky);
            }
        }
    }
}
