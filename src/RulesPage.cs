using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace WeatherAlert
{
    // ============ 顶部天气卡 ============

    public class WeatherCard : Control
    {
        string city = "北京";
        Snapshot snap;
        DateTime lastUpdated = DateTime.MinValue;
        int pollMinutes = 10, aqiEvery = 30;
        bool aqiOn = true;

        public WeatherCard()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.MainBg;
            TabStop = false;
        }

        public void SetData(string cityName, Snapshot s, DateTime lastUpd, int pollMin, int aqiMin, bool aqiEnabled)
        {
            city = cityName; snap = s; lastUpdated = lastUpd; pollMinutes = pollMin; aqiEvery = aqiMin; aqiOn = aqiEnabled;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.MainBg);
            RectangleF card = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (LinearGradientBrush bg = new LinearGradientBrush(new Rectangle(0, 0, Width, Height + 1), Color.White, Color.FromArgb(233, 241, 255), 20f))
                UiKit.FillRound(g, card, 14f, bg);
            UiKit.DrawRound(g, card, 14f, Color.FromArgb(226, 233, 246), 1f);

            // 标题行
            UiKit.Text(g, city, Theme.FName, Theme.Text, 18, 14);
            float cxp = 18 + UiKit.MeasureW(city, Theme.FName) + 10;
            UiKit.Text(g, "当前天气", Theme.FBase, Theme.Text2, cxp, 15);
            cxp += UiKit.MeasureW("当前天气", Theme.FBase) + 8;
            string tag = snap != null ? snap.Text : "—";
            UiKit.Pill(g, tag, Theme.FSmallB, Theme.AccentSoft, Color.FromArgb(37, 99, 235), Color.FromArgb(0, 0, 0, 0), cxp, 12.5f, 8, 20);

            // 天气图标
            RectangleF ic = new RectangleF(Width - 18 - 70, 24, 70, 70);
            Icons.DrawWeather(g, ic, snap != null ? snap.Cat : 0, snap != null && snap.Wet);

            // 温度 + 指标
            if (snap != null)
            {
                string ts = snap.Temp.ToString("0.#");
                UiKit.Text(g, ts, Theme.FNumBig, Theme.Text, 16, 46);
                float tw = UiKit.MeasureW(ts, Theme.FNumBig);
                UiKit.Text(g, "℃", Theme.FNumUnit, Color.FromArgb(51, 65, 85), 16 + tw + 3, 60);

                float mx = 16 + tw + UiKit.MeasureW("℃", Theme.FNumUnit) + 16;
                string[] labels = { "体感", "湿度", "风速", "AQI" };
                string[] values = {
                    snap.Feels.ToString("0.#") + "℃",
                    snap.Humidity.ToString("0") + "%",
                    snap.Wind.ToString("0.#") + " km/h",
                    snap.Aqi.HasValue ? snap.Aqi.Value.ToString("0") : "—"
                };
                float col0 = Math.Max(UiKit.MeasureW(values[0], Theme.FBold), UiKit.MeasureW(values[1], Theme.FBold));
                float col1 = Math.Max(UiKit.MeasureW(values[2], Theme.FBold), UiKit.MeasureW(values[3], Theme.FBold));
                float maxX = ic.X - 8;
                bool twoCols = mx + col0 + 14 + col1 <= maxX;
                if (twoCols)
                {
                    Cell(g, mx, 52, labels[0], values[0]);
                    Cell(g, mx, 84, labels[1], values[1]);
                    Cell(g, mx + col0 + 16, 52, labels[2], values[2]);
                    Cell(g, mx + col0 + 16, 84, labels[3], values[3]);
                }
                else
                {
                    Cell(g, mx, 52, labels[0], values[0]);
                    Cell(g, mx, 84, labels[2], values[2]);
                    Cell(g, mx + col0 + 14, 52, labels[1], values[1]);
                    Cell(g, mx + col0 + 14, 84, labels[3], values[3]);
                }
            }
            else
            {
                UiKit.Text(g, "--", Theme.FNumBig, Theme.Text, 16, 46);
                UiKit.Text(g, "等待首次更新", Theme.FBase, Theme.Text2, 16 + UiKit.MeasureW("--", Theme.FNumBig) + 10, 66);
            }

            // 底部信息行
            string foot;
            if (lastUpdated == DateTime.MinValue) foot = "尚未更新 · 正在获取天气…";
            else foot = lastUpdated.ToString("HH:mm:ss") + " 更新 · 每 " + pollMinutes + " 分钟轮询" + (aqiOn ? " · 空气每 " + aqiEvery + " 分钟" : " · 空气监测已关闭");
            UiKit.Text(g, foot, Theme.FSmall, Color.FromArgb(148, 163, 184), 18, Height - 26);
        }

        static void Cell(Graphics g, float x, float y, string label, string value)
        {
            UiKit.Text(g, label, Theme.FSmall, Theme.Text3, x, y);
            UiKit.Text(g, value, Theme.FBold, Color.FromArgb(30, 41, 59), x, y + 15);
        }
    }

    // ============ 未来两小时降水卡 ============

    public class RainCard : Control
    {
        double[] next = new double[0];
        double threshold = 0.1;
        bool hasData;

        public RainCard()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.MainBg;
            TabStop = false;
        }

        public void SetData(double[] nextPrecip, double thresholdMm, bool has)
        {
            next = nextPrecip ?? new double[0];
            threshold = thresholdMm > 0 ? thresholdMm : 0.1;
            hasData = has;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.MainBg);
            RectangleF card = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            UiKit.FillRound(g, card, 14f, Color.White);
            UiKit.DrawRound(g, card, 14f, Theme.CardBorder, 1f);

            UiKit.Text(g, "未来两小时降水", Theme.FCardTitle, Theme.Text, 16, 15);

            double mx = 0;
            for (int i = 0; i < next.Length; i++) if (next[i] > mx) mx = next[i];
            string bt; Color bbg, bfg, bbd;
            if (!hasData) { bt = "等待数据"; bbg = Color.FromArgb(241, 245, 249); bfg = Theme.Text2; bbd = Color.FromArgb(226, 232, 240); }
            else if (mx >= threshold) { bt = "预计有降水"; bbg = Theme.WarnSoft; bfg = Color.FromArgb(194, 65, 12); bbd = Color.FromArgb(253, 226, 196); }
            else { bt = "暂无降水"; bbg = Theme.OkSoft; bfg = Theme.OkDark; bbd = Theme.OkBorder; }
            int bw = (int)Math.Ceiling(UiKit.MeasureW(bt, Theme.FSmallB)) + 20;
            UiKit.Pill(g, bt, Theme.FSmallB, bbg, bfg, bbd, Width - 16 - bw, 12, 10, 20);

            float areaX = 22, areaR = Width - 22;
            float slotW = (areaR - areaX) / 8f;
            float barW = Math.Min(15f, slotW * 0.46f);
            float baseY = Height - 48;
            using (Pen dash = new Pen(Color.FromArgb(219, 225, 234), 1f))
            {
                dash.DashStyle = DashStyle.Dash;
                g.DrawLine(dash, areaX, baseY, areaR, baseY);
            }
            double scale = Math.Max(threshold, mx > 0 ? mx : threshold);
            for (int i = 0; i < 8; i++)
            {
                double v = i < next.Length ? next[i] : 0;
                float h = 5f;
                if (v > 0) h = 5f + (float)Math.Min(1.0, v / scale) * 38f;
                bool hot = hasData && v > 0 && v >= threshold;
                Color c = hot ? Color.FromArgb(99, 102, 241) : Color.FromArgb(199, 210, 254);
                float bx = areaX + i * slotW + (slotW - barW) / 2f;
                UiKit.FillRound(g, new RectangleF(bx, baseY - h, barW, h), 3f, c);
                string lbl = i == 0 ? "现在" : (i * 15) + "′";
                UiKit.TextCenter(g, lbl, Theme.FTiny, Theme.Text3, new Rectangle((int)(areaX + i * slotW), (int)baseY + 6, (int)Math.Ceiling(slotW), 14));
            }
            string note = "每 15 分钟一格，单位 mm · 即将下雨阈值 " + threshold.ToString("0.##") + " mm";
            UiKit.Text(g, note, Theme.FTiny, Theme.Text3, 16, Height - 24);
        }
    }

    // ============ 规则列表（自绘 + 自带滚动） ============

    public class RulesPanel : Control
    {
        public event Action<Rule, bool> ToggleRequested;
        public event Action<Rule> EditRequested;
        public event Action<Rule> DeleteRequested;

        List<Rule> rules = new List<Rule>();
        public int RowHeight = 66;
        int scrollY, hoverIdx = -1, selIdx = -1;
        bool dragThumb, thumbHover;
        int dragOffset;
        Rectangle thumbRect;
        ContextMenuStrip menu;

        public RulesPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.MainBg;
            TabStop = false;
        }

        public void SetRules(List<Rule> list)
        {
            rules = list ?? new List<Rule>();
            if (selIdx >= rules.Count) selIdx = -1;
            ClampScroll();
            Invalidate();
        }

        // ---- 几何 ----
        Rectangle Inner() { return new Rectangle(1, 1, Width - 2, Height - 2); }
        int ContentH() { return rules.Count * RowHeight; }
        int ViewH() { return Height - 2; }
        int MaxScroll() { return Math.Max(0, ContentH() - ViewH()); }
        bool NeedScroll() { return MaxScroll() > 0; }
        void ClampScroll() { if (scrollY > MaxScroll()) scrollY = MaxScroll(); if (scrollY < 0) scrollY = 0; }
        int RowY(int i) { return 1 + i * RowHeight - scrollY; }
        int RowAt(Point p)
        {
            if (!Inner().Contains(p)) return -1;
            int i = (p.Y - 1 + scrollY) / RowHeight;
            if (i < 0 || i >= rules.Count) return -1;
            return i;
        }
        Rectangle SwitchRect(int i) { return new Rectangle(Width - 18 - 42, RowY(i) + (RowHeight - 24) / 2, 42, 24); }

        static void IconOf(string type, out Color bg, out Color fg, out string kind)
        {
            switch (type)
            {
                case "rain_soon": bg = Theme.AccentSoft; fg = Color.FromArgb(59, 130, 246); kind = "cloud_rain"; return;
                case "rain_start": bg = Theme.IndigoSoft; fg = Theme.AccentLite; kind = "umbrella"; return;
                case "rain_stop": bg = Theme.TealSoft; fg = Theme.Teal; kind = "sun_cloud"; return;
                case "temp_rise":
                case "temp_fall":
                case "temp_above":
                case "temp_below": bg = Theme.OrangeSoft; fg = Theme.Orange; kind = "thermo"; return;
                case "wind_above":
                case "wind_rise": bg = Theme.TealSoft; fg = Theme.Teal; kind = "wind"; return;
                case "aqi_above":
                case "aqi_rise": bg = Theme.IndigoSoft; fg = Theme.AccentLite; kind = "gauge"; return;
                case "weather_change": bg = Theme.AccentSoft; fg = Color.FromArgb(59, 130, 246); kind = "sun_cloud"; return;
                default: bg = Color.FromArgb(238, 241, 245); fg = Color.FromArgb(100, 116, 139); kind = "calendar"; return;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.MainBg);
            RectangleF card = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            UiKit.FillRound(g, card, 14f, Color.White);

            Region old = g.Clip;
            using (GraphicsPath cp = UiKit.Round(new RectangleF(1.5f, 1.5f, Width - 3.5f, Height - 3.5f), 13f))
                g.SetClip(cp, CombineMode.Intersect);
            for (int i = 0; i < rules.Count; i++)
            {
                int y = RowY(i);
                if (y + RowHeight < 0 || y > Height) continue;
                DrawRow(g, i, y);
            }
            g.Clip = old;

            UiKit.DrawRound(g, card, 14f, Theme.CardBorder, 1f);

            if (rules.Count == 0)
                UiKit.TextCenter(g, "还没有规则，点右上角「＋ 新建规则」添加一条", Theme.FBase, Theme.Text3, new Rectangle(0, 0, Width, Height));

            if (NeedScroll())
            {
                int viewH = ViewH();
                int trackY = 4, trackH = Height - 8;
                int thumbH = Math.Max(28, (int)((float)trackH * viewH / ContentH()));
                int ty = trackY + (int)((float)(trackH - thumbH) * scrollY / MaxScroll());
                thumbRect = new Rectangle(Width - 8, ty, 4, thumbH);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(dragThumb || thumbHover ? 165 : 200, 203, 213, 225)))
                    UiKit.FillRound(g, new RectangleF(thumbRect.X, thumbRect.Y, 4, thumbRect.Height), 2f, b);
            }
            else thumbRect = Rectangle.Empty;
        }

        void DrawRow(Graphics g, int i, int y)
        {
            Rule r = rules[i];
            bool hv = i == hoverIdx;
            bool sel = i == selIdx;
            if (sel)
            {
                using (SolidBrush b = new SolidBrush(Theme.SelBg)) g.FillRectangle(b, 2, y, Width - 4, RowHeight);
            }
            else if (hv)
            {
                using (SolidBrush b = new SolidBrush(Theme.HoverBg)) g.FillRectangle(b, 2, y, Width - 4, RowHeight);
            }

            Color bg, fg; string kind;
            IconOf(r.Type, out bg, out fg, out kind);
            RectangleF badge = new RectangleF(16, y + 16, 34, 34);
            if (r.Enabled) UiKit.FillRound(g, badge, 10f, bg);
            else UiKit.FillRound(g, badge, 10f, Color.FromArgb(240, 242, 246));
            Icons.Draw(g, kind, new RectangleF(23, y + 23, 20, 20), r.Enabled ? fg : Color.FromArgb(148, 163, 184));

            // 名称 + 徽标
            Color nameC = r.Enabled ? Theme.Text : Color.FromArgb(123, 135, 148);
            UiKit.Text(g, r.Name, Theme.FName, nameC, 62, y + 12);
            float nx = 62 + UiKit.MeasureW(r.Name, Theme.FName) + 8;
            if (!r.Enabled) UiKit.Pill(g, "已停用", Theme.FSmall, Color.FromArgb(238, 241, 245), Color.FromArgb(132, 146, 166), Color.FromArgb(0, 0, 0, 0), nx, y + 12, 7, 19);
            else if (r.Urgent) UiKit.Pill(g, "紧急", Theme.FSmall, Color.FromArgb(254, 242, 242), Theme.Err, Color.FromArgb(0, 0, 0, 0), nx, y + 12, 7, 19);

            // 摘要
            UiKit.Text(g, RuleTypes.Summary(r), Theme.FBase, r.Enabled ? Theme.Text2 : Color.FromArgb(163, 175, 191), 62, y + 36);

            // 右侧标签（从右往左排）
            float swX = Width - 18 - 42;
            float tx = swX - 12;
            string t1 = r.CooldownMin <= 0 ? "冷却 不限" : "冷却 " + r.CooldownMin + " 分钟";
            string t2 = r.LastFired.HasValue ? "上次 " + r.LastFired.Value.ToLocalTime().ToString("MM-dd HH:mm") : "上次 —";
            tx = DrawTag(g, t2, tx, y + 21);
            tx -= 6;
            tx = DrawTag(g, t1, tx, y + 21);

            DrawSwitch(g, swX, y + 21, r.Enabled, i == hoverIdx);

            if (i < rules.Count - 1)
                using (Pen p = new Pen(Theme.Divider)) g.DrawLine(p, 16, y + RowHeight - 1, Width - 16, y + RowHeight - 1);
        }

        static float DrawTag(Graphics g, string text, float rightX, float y)
        {
            int tw = (int)Math.Ceiling(UiKit.MeasureW(text, Theme.FSmall));
            float w = tw + 16;
            RectangleF r = new RectangleF(rightX - w, y, w, 24);
            UiKit.FillRound(g, r, 7f, Color.FromArgb(244, 246, 250));
            UiKit.DrawRound(g, new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), 7f, Color.FromArgb(236, 239, 245), 1f);
            UiKit.TextCenter(g, text, Theme.FSmall, Color.FromArgb(71, 85, 105), new Rectangle((int)r.X, (int)r.Y - 1, (int)r.Width, (int)r.Height));
            return r.X;
        }

        static void DrawSwitch(Graphics g, float x, float y, bool on, bool hover)
        {
            RectangleF track = new RectangleF(x, y, 42, 24);
            if (on)
            {
                using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(x, y, 42, 25), Color.FromArgb(99, 102, 241), Color.FromArgb(79, 70, 229), 90f))
                    UiKit.FillRound(g, track, 12f, b);
            }
            else UiKit.FillRound(g, track, 12f, hover ? Color.FromArgb(202, 210, 222) : Color.FromArgb(214, 220, 230));
            float kx = on ? x + 42 - 2.5f - 19f : x + 2.5f;
            using (SolidBrush sh = new SolidBrush(Color.FromArgb(30, 15, 23, 42))) g.FillEllipse(sh, kx, y + 3.5f, 19f, 19f);
            using (SolidBrush wb = new SolidBrush(Color.White)) g.FillEllipse(wb, kx, y + 2.5f, 19f, 19f);
        }

        // ---- 交互 ----
        protected override void OnMouseMove(MouseEventArgs e)
        {
            int hi = RowAt(e.Location);
            bool th = thumbRect.Contains(e.Location);
            bool overSwitch = hi >= 0 && SwitchRect(hi).Contains(e.Location);
            if (hi != hoverIdx || th != thumbHover) { hoverIdx = hi; thumbHover = th; Invalidate(); }
            if (dragThumb && NeedScroll())
            {
                int trackY = 4, trackH = Height - 8;
                int thumbH = Math.Max(28, (int)((float)trackH * ViewH() / ContentH()));
                int ty = e.Y - dragOffset;
                int minY = trackY, maxY = trackY + trackH - thumbH;
                if (ty < minY) ty = minY; if (ty > maxY) ty = maxY;
                int span = Math.Max(1, trackH - thumbH);
                scrollY = (int)Math.Round((double)(ty - minY) * MaxScroll() / span);
                ClampScroll();
                Invalidate();
            }
            Cursor = (overSwitch || dragThumb || th) ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (hoverIdx != -1 || thumbHover) { hoverIdx = -1; thumbHover = false; Invalidate(); }
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && NeedScroll() && thumbRect.Contains(e.Location))
            {
                dragThumb = true; dragOffset = e.Y - thumbRect.Y; Invalidate();
                return;
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (dragThumb) { dragThumb = false; Invalidate(); return; }
            int i = RowAt(e.Location);
            if (e.Button == MouseButtons.Left && i >= 0)
            {
                Rule r = rules[i];
                if (SwitchRect(i).Contains(e.Location))
                {
                    Action<Rule, bool> h = ToggleRequested;
                    if (h != null) h(r, !r.Enabled);
                    return;
                }
                selIdx = i; Invalidate();
            }
            else if (e.Button == MouseButtons.Right && i >= 0)
            {
                ShowMenu(rules[i], PointToScreen(e.Location));
            }
            base.OnMouseUp(e);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            int i = RowAt(e.Location);
            if (e.Button == MouseButtons.Left && i >= 0 && !SwitchRect(i).Contains(e.Location))
            {
                Action<Rule> h = EditRequested;
                if (h != null) h(rules[i]);
            }
            base.OnMouseDoubleClick(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (NeedScroll())
            {
                scrollY -= Math.Sign(e.Delta) * 44;
                ClampScroll();
                Invalidate();
            }
            base.OnMouseWheel(e);
        }

        void ShowMenu(Rule r, Point screenPt)
        {
            if (menu == null) { menu = new ContextMenuStrip(); menu.Font = Theme.FBase; }
            menu.Items.Clear();
            ToolStripMenuItem miEdit = new ToolStripMenuItem("编辑规则…");
            miEdit.Click += delegate { Action<Rule> h = EditRequested; if (h != null) h(r); };
            ToolStripMenuItem miDel = new ToolStripMenuItem("删除规则");
            miDel.Click += delegate { Action<Rule> h = DeleteRequested; if (h != null) h(r); };
            menu.Items.Add(miEdit);
            menu.Items.Add(miDel);
            menu.Show(screenPt);
        }
    }

    // ============ 规则页 ============

    public class RulesPage : Control
    {
        readonly TrayApp app;
        public WeatherCard Weather;
        public RainCard Rain;
        public RulesPanel Panel;
        UiButton btnNew;

        string subtitle = "";
        string statusKind = "start";
        bool paused;
        double threshold = 0.1;

        public RulesPage(TrayApp a)
        {
            app = a;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.MainBg;
            Weather = new WeatherCard();
            Rain = new RainCard();
            Panel = new RulesPanel();
            btnNew = new UiButton();
            btnNew.Text = "＋ 新建规则";
            btnNew.Kind = BtnKind.Primary;
            btnNew.Radius = 10;
            btnNew.BgFill = Theme.MainBg;
            btnNew.Font = Theme.FBtn;
            btnNew.Click += delegate { NewRule(); };
            Controls.Add(Weather);
            Controls.Add(Rain);
            Controls.Add(Panel);
            Controls.Add(btnNew);
            Panel.ToggleRequested += OnToggle;
            Panel.EditRequested += delegate(Rule r) { EditRule(r); };
            Panel.DeleteRequested += delegate(Rule r) { DeleteRule(r); };
            LayoutChildren();
        }

        protected override void OnResize(EventArgs e) { LayoutChildren(); base.OnResize(e); }

        void LayoutChildren()
        {
            if (Weather == null) return;
            btnNew.SetBounds(Width - 24 - 118, 22, 118, 36);
            int wW = (int)((Width - 48 - 12) * 0.62);
            Weather.SetBounds(24, 84, wW, 154);
            Rain.SetBounds(24 + wW + 12, 84, Width - 48 - 12 - wW, 154);
            Panel.SetBounds(24, 276, Width - 48, Height - 276 - 16);
        }

        public void RefreshData()
        {
            City city; int poll, aqiEvery; bool aqiOn; List<Rule> list = new List<Rule>(); int enabled = 0;
            lock (app.CfgLock)
            {
                city = new City(); city.Name = app.Cfg.City.Name;
                poll = app.Cfg.PollMinutes; aqiEvery = app.Cfg.AqiEveryMinutes; aqiOn = app.Cfg.AqiEnabled;
                foreach (Rule r in app.Cfg.Rules)
                {
                    list.Add(r);
                    if (r.Enabled)
                    {
                        enabled++;
                        if (r.Type == "rain_soon") threshold = r.Get("threshold", 0.1);
                    }
                }
            }
            statusKind = app.StatusKind; paused = app.Paused;
            subtitle = enabled + " 条启用 · 共 " + list.Count + " 条 · 勾选开关立即生效，双击行编辑，右键更多";
            Weather.SetData(city.Name, app.LastSnap, app.LastUpdated, poll, aqiEvery, aqiOn);
            Rain.SetData(app.LastSnap != null ? app.LastSnap.Next : null, threshold, app.LastSnap != null);
            Panel.SetRules(list);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.MainBg);
            UiKit.Text(g, "提醒规则", Theme.FPageTitle, Theme.Text, 24, 16);
            UiKit.Text(g, subtitle, Theme.FSub, Theme.Text2, 25, 48);

            // 右上状态胶囊
            string st; Color bbg, bfg, bbd, dot;
            if (statusKind == "ok") { st = "监视中"; bbg = Theme.OkSoft; bfg = Theme.OkDark; bbd = Theme.OkBorder; dot = Theme.Ok; }
            else if (statusKind == "paused") { st = "已暂停提醒"; bbg = Theme.WarnSoft; bfg = Color.FromArgb(180, 83, 9); bbd = Theme.WarnBorder; dot = Color.FromArgb(245, 158, 11); }
            else if (statusKind == "err") { st = "更新失败"; bbg = Theme.ErrSoft; bfg = Theme.Err; bbd = Theme.ErrBorder; dot = Theme.Err; }
            else { st = "启动中"; bbg = Color.FromArgb(241, 245, 249); bfg = Theme.Text2; bbd = Color.FromArgb(226, 232, 240); dot = Theme.Text3; }
            int tw = (int)Math.Ceiling(UiKit.MeasureW(st, Theme.FSmallB));
            int pw = tw + 30;
            int px = btnNew.Left - 10 - pw, py = 27;
            UiKit.FillRound(g, new RectangleF(px, py, pw, 27), 13.5f, bbg);
            UiKit.DrawRound(g, new RectangleF(px + 0.5f, py + 0.5f, pw - 1, 26), 13.5f, bbd, 1f);
            using (SolidBrush db = new SolidBrush(dot)) g.FillEllipse(db, px + 12, py + 10.5f, 7, 7);
            UiKit.TextVCenter(g, st, Theme.FSmallB, bfg, px + 23, new Rectangle(0, py - 1, 0, 27));

            // 分区标题
            UiKit.Text(g, "规则列表", Theme.FSec, Color.FromArgb(30, 41, 59), 24, 249);
            string hint = "冷却期内不会重复提醒 · 双击或右键编辑";
            int hw = (int)Math.Ceiling(UiKit.MeasureW(hint, Theme.FSub));
            UiKit.Text(g, hint, Theme.FSub, Theme.Text3, Width - 24 - hw, 251);
        }

        // ---- 规则操作 ----
        void OnToggle(Rule r, bool on)
        {
            lock (app.CfgLock) { r.Enabled = on; }
            app.RefreshUiLight();
        }

        void NewRule()
        {
            Rule proto = new Rule();
            proto.Type = "rain_soon";
            foreach (ParamSpec sp in RuleTypes.Params(proto.Type)) proto.P[sp.Key] = sp.Def;
            proto.Name = RuleTypes.NameOf(proto.Type);
            proto.Template = RuleTypes.TemplateFor(proto.Type);
            using (RuleEditForm dlg = new RuleEditForm(proto, true))
            {
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    lock (app.CfgLock) { app.Cfg.Rules.Add(dlg.Result); }
                    app.RefreshUiLight();
                }
            }
        }

        void EditRule(Rule r)
        {
            if (r == null) return;
            using (RuleEditForm dlg = new RuleEditForm(r, false))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                lock (app.CfgLock)
                {
                    int idx = app.Cfg.Rules.IndexOf(r);
                    if (idx >= 0) app.Cfg.Rules[idx] = dlg.Result;
                }
                app.RefreshUiLight();
            }
        }

        void DeleteRule(Rule r)
        {
            if (r == null) return;
            if (MessageBox.Show(FindForm(), "确定删除规则「" + r.Name + "」？", "天气提醒", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            lock (app.CfgLock) { app.Cfg.Rules.Remove(r); }
            app.RefreshUiLight();
        }
    }
}
