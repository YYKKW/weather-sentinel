using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace WeatherAlert
{
    /// <summary>流量页顶部统计卡（自绘）。</summary>
    public class StatCard : Control
    {
        public string Title = "", Value = "", Sub = "";
        public StatCard()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.MainBg;
            TabStop = false;
        }
        public void Set(string title, string value, string sub)
        {
            Title = title; Value = value; Sub = sub; Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.MainBg);
            RectangleF card = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            UiKit.FillRound(g, card, 14f, Color.White);
            UiKit.DrawRound(g, card, 14f, Theme.CardBorder, 1f);
            UiKit.Text(g, Title, Theme.FSmall, Theme.Text2, 16, 12);
            UiKit.Text(g, Value, Theme.FStat, Theme.Text, 16, 30);
            UiKit.Text(g, Sub, Theme.FSmall, Theme.Text3, 16, 66);
        }
    }

    /// <summary>流量柱状图卡：按天/按周切换、网格线、悬停提示（全部自绘）。</summary>
    public class TrafficChartCard : Control
    {
        public event Action ModeChanged;
        public int Mode = 0; // 0 = 按天（30 天），1 = 按周（最近 5 周）
        List<TrafficBucket> daily = new List<TrafficBucket>();
        List<TrafficWeek> weekly = new List<TrafficWeek>();
        int hoverIdx = -1;
        Rectangle segDay, segWeek;
        const int PlotL = 68, PlotR = 20, PlotT = 56, BottomPad = 40;

        public TrafficChartCard()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.MainBg;
            TabStop = false;
        }

        public void SetData(List<TrafficBucket> d, List<TrafficWeek> w)
        {
            daily = d ?? new List<TrafficBucket>();
            weekly = w ?? new List<TrafficWeek>();
            hoverIdx = -1;
            Invalidate();
        }

        int Count { get { return Mode == 0 ? daily.Count : weekly.Count; } }
        long BytesOf(int i) { return Mode == 0 ? daily[i].Bytes : weekly[i].Bytes; }
        int ReqOf(int i) { return Mode == 0 ? daily[i].Requests : weekly[i].Requests; }

        static long NiceMax(long max)
        {
            if (max <= 0) return 1024;
            double exp = Math.Floor(Math.Log10(max));
            double b = Math.Pow(10, exp);
            double[] m = { 1, 2, 2.5, 5, 10 };
            for (int i = 0; i < m.Length; i++)
                if (b * m[i] >= max) return (long)Math.Ceiling(b * m[i]);
            return (long)Math.Ceiling(b * 10);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.MainBg);
            RectangleF card = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            UiKit.FillRound(g, card, 14f, Color.White);
            UiKit.DrawRound(g, card, 14f, Theme.CardBorder, 1f);

            string title = Mode == 0 ? "最近 30 天 · 每日流量" : "最近 5 周 · 每周流量";
            UiKit.Text(g, title, Theme.FCardTitle, Theme.Text, 18, 15);

            // 分段切换
            segDay = new Rectangle(Width - 18 - 112, 10, 56, 28);
            segWeek = new Rectangle(Width - 18 - 56, 10, 56, 28);
            UiKit.FillRound(g, new RectangleF(Width - 18 - 112, 10, 112, 28), 9f, Color.FromArgb(238, 241, 246));
            Rectangle active = Mode == 0 ? segDay : segWeek;
            UiKit.FillRound(g, new RectangleF(active.X + 1, active.Y + 1, active.Width - 2, active.Height - 2), 8f, Color.White);
            UiKit.DrawRound(g, new RectangleF(active.X + 1.5f, active.Y + 1.5f, active.Width - 3, active.Height - 3), 8f, Color.FromArgb(226, 232, 240), 1f);
            UiKit.TextCenter(g, "按天", Theme.FSmallB, Mode == 0 ? Theme.Text : Theme.Text2, segDay);
            UiKit.TextCenter(g, "按周", Theme.FSmallB, Mode == 1 ? Theme.Text : Theme.Text2, segWeek);

            int n = Count;
            if (n == 0) return;
            float plotL = PlotL, plotR = Width - PlotR, plotT = PlotT, plotB = Height - BottomPad;
            float plotH = plotB - plotT;
            long maxB = 0;
            for (int i = 0; i < n; i++) if (BytesOf(i) > maxB) maxB = BytesOf(i);
            long axis = NiceMax(maxB);

            // 网格与刻度
            using (Pen grid = new Pen(Color.FromArgb(232, 236, 243), 1f))
            {
                grid.DashStyle = DashStyle.Dash;
                for (int k = 0; k <= 2; k++)
                {
                    float yv = plotB - plotH * k / 2f;
                    if (k > 0)
                    {
                        using (Pen p = new Pen(Color.FromArgb(232, 236, 243), 1f)) { p.DashStyle = DashStyle.Dash; g.DrawLine(p, plotL, yv, plotR, yv); }
                    }
                    string lab = TrafficStore.FormatBytes((long)(axis * k / 2.0));
                    UiKit.TextRight(g, lab, Theme.FTiny, Theme.Text3, new Rectangle((int)plotL - 64, (int)yv - 8, 56, 16));
                }
            }
            using (Pen basePen = new Pen(Color.FromArgb(219, 225, 234), 1f)) g.DrawLine(basePen, plotL, plotB, plotR, plotB);

            float slotW = (plotR - plotL) / n;
            float barW = Mode == 0 ? Math.Min(14f, slotW * 0.58f) : Math.Min(30f, slotW * 0.42f);
            Font fAxis = Theme.FTiny;
            for (int i = 0; i < n; i++)
            {
                long v = BytesOf(i);
                float slotX = plotL + i * slotW;
                float bx = slotX + (slotW - barW) / 2f;
                float h = 0;
                if (v > 0) h = Math.Max(3f, (float)((double)v / axis) * plotH);
                bool hot = i == hoverIdx;
                if (h > 0)
                {
                    Color c1 = hot ? Color.FromArgb(99, 102, 241) : Color.FromArgb(129, 140, 248);
                    Color c2 = hot ? Color.FromArgb(67, 56, 202) : Color.FromArgb(99, 102, 241);
                    using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(bx, plotB - h, barW, h + 1), c1, c2, 90f))
                        UiKit.FillRound(g, new RectangleF(bx, plotB - h, barW, h), Math.Min(3.5f, h / 2f), b);
                }
                // X 轴标签
                string xl = null;
                if (Mode == 0)
                {
                    if (i % 5 == 0 || i == n - 1) xl = daily[i].Date.Substring(5);
                }
                else
                {
                    DateTime st;
                    TrafficStore.TryParseDate(TrafficStore.DateKey(weekly[i].Start), out st);
                    xl = weekly[i].Start.ToString("MM-dd") + " 周";
                }
                if (xl != null)
                {
                    float cxm = slotX + slotW / 2f;
                    UiKit.TextCenter(g, xl, fAxis, hot ? Theme.Text2 : Theme.Text3, new Rectangle((int)(cxm - 26), (int)plotB + 7, 52, 13));
                }
            }

            // 悬停提示
            if (hoverIdx >= 0 && hoverIdx < n && (BytesOf(hoverIdx) > 0 || ReqOf(hoverIdx) > 0))
            {
                string l1, l2;
                if (Mode == 0)
                {
                    DateTime dt;
                    TrafficStore.TryParseDate(daily[hoverIdx].Date, out dt);
                    l1 = daily[hoverIdx].Date + " " + WeekName(dt);
                }
                else
                {
                    l1 = weekly[hoverIdx].Start.ToString("MM-dd") + " – " + weekly[hoverIdx].End.ToString("MM-dd") + (weekly[hoverIdx].IsCurrent ? "（本周）" : "");
                }
                l2 = ReqOf(hoverIdx) + " 次请求 · " + TrafficStore.FormatBytes(BytesOf(hoverIdx));
                int w1 = (int)UiKit.MeasureW(l1, Theme.FSmallB), w2 = (int)UiKit.MeasureW(l2, Theme.FSmall);
                int bw = Math.Max(w1, w2) + 20, bh = 42;
                float slotX = plotL + hoverIdx * slotW;
                float bx2 = slotX + slotW / 2f - bw / 2f;
                if (bx2 < plotL - 8) bx2 = plotL - 8;
                if (bx2 + bw > Width - 8) bx2 = Width - 8 - bw;
                float by2 = plotT - 4;
                UiKit.FillRound(g, new RectangleF(bx2, by2, bw, bh), 8f, Color.FromArgb(240, 15, 23, 42));
                UiKit.Text(g, l1, Theme.FSmallB, Color.White, bx2 + 10, by2 + 5);
                UiKit.Text(g, l2, Theme.FSmall, Color.FromArgb(203, 213, 225), bx2 + 10, by2 + 21);
            }
        }

        public static string WeekName(DateTime d)
        {
            string[] n = { "周日", "周一", "周二", "周三", "周四", "周五", "周六" };
            return n[(int)d.DayOfWeek];
        }

        int IndexAt(int x)
        {
            int n = Count;
            if (n == 0) return -1;
            float plotL = PlotL, plotR = Width - PlotR;
            if (x < plotL || x > plotR) return -1;
            int i = (int)((x - plotL) / ((plotR - plotL) / n));
            if (i < 0) i = 0;
            if (i >= n) i = n - 1;
            return i;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int hi = e.Y >= 46 && e.Y <= Height - 6 ? IndexAt(e.X) : -1;
            if (hi != hoverIdx) { hoverIdx = hi; Invalidate(); }
            Cursor = (segDay.Contains(e.Location) || segWeek.Contains(e.Location)) ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (hoverIdx != -1) { hoverIdx = -1; Invalidate(); }
            base.OnMouseLeave(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (segDay.Contains(e.Location) && Mode != 0) { Mode = 0; hoverIdx = -1; Invalidate(); Action h = ModeChanged; if (h != null) h(); }
                else if (segWeek.Contains(e.Location) && Mode != 1) { Mode = 1; hoverIdx = -1; Invalidate(); Action h2 = ModeChanged; if (h2 != null) h2(); }
            }
            base.OnMouseClick(e);
        }
    }

    /// <summary>流量统计页：累计/近 30 天/今日 三张统计卡 + 柱状图卡（按天/按周）+ 明细列表。</summary>
    public class TrafficPage : Control
    {
        readonly TrayApp app;
        StatCard cardTotal, card30, cardToday;
        public TrafficChartCard Chart;
        ListView list;
        Rectangle listCard;
        int totalReq30, totalReqAll;
        long todayBytes, sum30;
        int todayReq;
        string since = "";
        List<TrafficBucket> daily = new List<TrafficBucket>();
        List<TrafficWeek> weekly = new List<TrafficWeek>();
        bool hasAny;

        public TrafficPage(TrayApp a)
        {
            app = a;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.MainBg;
            cardTotal = new StatCard(); card30 = new StatCard(); cardToday = new StatCard();
            Chart = new TrafficChartCard();
            Chart.ModeChanged += delegate { FillList(); Invalidate(); };

            list = new ListView();
            list.View = View.Details;
            list.HeaderStyle = ColumnHeaderStyle.None;
            list.FullRowSelect = true;
            list.HideSelection = false;
            list.MultiSelect = false;
            list.BorderStyle = BorderStyle.None;
            list.BackColor = Color.White;
            list.Font = Theme.FBase;
            list.Columns.Add("日期", 186);
            list.Columns.Add("请求次数", 120);
            list.Columns.Add("流量", 130);
            list.Columns.Add("占近 30 天", 130);
            try
            {
                ImageList il = new ImageList();
                il.ImageSize = new Size(1, 32);
                il.ColorDepth = ColorDepth.Depth32Bit;
                il.Images.Add(new Bitmap(1, 32));
                list.SmallImageList = il;
            }
            catch { }

            Controls.Add(cardTotal);
            Controls.Add(card30);
            Controls.Add(cardToday);
            Controls.Add(Chart);
            Controls.Add(list);
            LayoutChildren();
        }

        protected override void OnResize(EventArgs e) { LayoutChildren(); base.OnResize(e); }

        void LayoutChildren()
        {
            if (list == null) return;
            int w = Width - 48, gap = 11;
            int cw = (w - gap * 2) / 3;
            cardTotal.SetBounds(24, 84, cw, 92);
            card30.SetBounds(24 + cw + gap, 84, cw, 92);
            cardToday.SetBounds(24 + 2 * (cw + gap), 84, w - 2 * (cw + gap), 92);
            Chart.SetBounds(24, 186, w, 214);
            listCard = new Rectangle(24, 410, w, Height - 410 - 16);
            list.SetBounds(listCard.X + 8, listCard.Y + 40, listCard.Width - 16, listCard.Height - 46);
        }

        public void RefreshData()
        {
            TrafficData d = app.Traffic.Snapshot();
            daily = TrafficStore.BuildDaily(d, DateTime.Today, 30);
            weekly = TrafficStore.BuildWeekly(d, DateTime.Today, 30);
            sum30 = 0; totalReq30 = 0;
            for (int i = 0; i < daily.Count; i++) { sum30 += daily[i].Bytes; totalReq30 += daily[i].Requests; }
            TrafficBucket today = daily.Count > 0 ? daily[daily.Count - 1] : new TrafficBucket();
            todayBytes = today.Bytes; todayReq = today.Requests;
            totalReqAll = d.TotalRequests; since = d.Since;
            hasAny = d.TotalRequests > 0;

            cardTotal.Set("累计总流量", TrafficStore.FormatBytes(d.TotalBytes),
                "共 " + d.TotalRequests + " 次请求 · 自 " + (since.Length == 0 ? "—" : since) + " 起记录");
            card30.Set("近 30 天", TrafficStore.FormatBytes(sum30),
                "共 " + totalReq30 + " 次请求 · 日均 " + TrafficStore.FormatBytes(sum30 / 30));
            cardToday.Set("今日", TrafficStore.FormatBytes(todayBytes),
                "今日 " + todayReq + " 次请求" + (sum30 > 0 ? " · 占近 30 天 " + (todayBytes * 100.0 / sum30).ToString("0.#") + "%" : ""));

            Chart.SetData(daily, weekly);
            list.Visible = hasAny;
            FillList();
            Invalidate();
        }

        void FillList()
        {
            list.BeginUpdate();
            list.Items.Clear();
            long sumBase = 0;
            if (Chart.Mode == 0)
            {
                for (int i = 0; i < daily.Count; i++) sumBase += daily[i].Bytes;
                for (int i = daily.Count - 1; i >= 0; i--)
                {
                    TrafficBucket b = daily[i];
                    DateTime dt;
                    TrafficStore.TryParseDate(b.Date, out dt);
                    string lbl = b.Date.Substring(5) + " " + TrafficChartCard.WeekName(dt) + (i == daily.Count - 1 ? " · 今天" : "");
                    list.Items.Add(MakeRow(lbl, b.Requests, b.Bytes, sumBase, i == daily.Count - 1));
                }
            }
            else
            {
                for (int i = 0; i < weekly.Count; i++) sumBase += weekly[i].Bytes;
                for (int i = weekly.Count - 1; i >= 0; i--)
                {
                    TrafficWeek w = weekly[i];
                    string lbl = w.Start.ToString("MM-dd") + " – " + w.End.ToString("MM-dd") + (w.IsCurrent ? " · 本周" : "") + (w.IsPartial ? "（不完整）" : "");
                    list.Items.Add(MakeRow(lbl, w.Requests, w.Bytes, sumBase, w.IsCurrent));
                }
            }
            list.EndUpdate();
        }

        static ListViewItem MakeRow(string label, int req, long bytes, long sum, bool bold)
        {
            ListViewItem it = new ListViewItem(label);
            it.SubItems.Add(req.ToString());
            it.SubItems.Add(TrafficStore.FormatBytes(bytes));
            it.SubItems.Add(sum > 0 ? (bytes * 100.0 / sum).ToString("0.#") + "%" : "—");
            it.UseItemStyleForSubItems = false;
            it.ForeColor = bold ? Theme.Text : Color.FromArgb(51, 65, 85);
            if (bold) it.Font = Theme.FBold;
            for (int i = 1; i < 4; i++) it.SubItems[i].ForeColor = Color.FromArgb(71, 85, 105);
            return it;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.MainBg);
            UiKit.Text(g, "流量统计", Theme.FPageTitle, Theme.Text, 24, 16);
            string sub = "本软件联网累计消耗 · 按响应体字节统计（不含 HTTP/TLS 头）" + (since.Length > 0 ? " · 记录始于 " + since : " · 尚无记录");
            UiKit.Text(g, sub, Theme.FSub, Theme.Text2, 25, 48);

            // 明细卡
            RectangleF card = new RectangleF(listCard.X + 0.5f, listCard.Y + 0.5f, listCard.Width - 1.5f, listCard.Height - 1.5f);
            UiKit.FillRound(g, card, 14f, Color.White);
            UiKit.DrawRound(g, card, 14f, Theme.CardBorder, 1f);

            int hx = list.Left + 4, hy = listCard.Y + 14;
            string h0 = Chart.Mode == 0 ? "日期" : "周期";
            string h3 = "占近 30 天";
            UiKit.Text(g, h0, Theme.FSmallB, Theme.Text3, hx, hy);
            UiKit.Text(g, "请求次数", Theme.FSmallB, Theme.Text3, hx + 186, hy);
            UiKit.Text(g, "流量", Theme.FSmallB, Theme.Text3, hx + 306, hy);
            UiKit.Text(g, h3, Theme.FSmallB, Theme.Text3, hx + 436, hy);
            UiKit.TextRight(g, Chart.Mode == 0 ? "按天明细 · 最近 30 天" : "按周明细 · 最近 5 周", Theme.FTiny, Theme.Text3, new Rectangle(listCard.Right - 220, hy, 200, 14));

            if (!hasAny)
            {
                UiKit.TextCenter(g, "还没有流量记录", Theme.FName, Color.FromArgb(100, 116, 139), new Rectangle(listCard.X, listCard.Y + listCard.Height / 2 - 28, listCard.Width, 24));
                UiKit.TextCenter(g, "程序每次联网（天气、空气质量、城市搜索）都会自动计入，无需任何操作", Theme.FBase, Theme.Text3, new Rectangle(listCard.X, listCard.Y + listCard.Height / 2 + 4, listCard.Width, 22));
            }
        }
    }
}
