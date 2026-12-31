using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace WeatherAlert
{
    /// <summary>提醒记录页：白色卡片 + 无边框列表 + 自绘表头。</summary>
    public class HistoryPage : Control
    {
        readonly TrayApp app;
        UiButton btnClear;
        ListView list;
        Rectangle cardRect;
        int count;

        public HistoryPage(TrayApp a)
        {
            app = a;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.MainBg;

            btnClear = new UiButton();
            btnClear.Text = "清空记录";
            btnClear.Kind = BtnKind.Secondary;
            btnClear.Radius = 9;
            btnClear.Font = Theme.FBold;
            btnClear.Size = new Size(92, 34);
            btnClear.BgFill = Theme.MainBg;
            btnClear.Click += delegate { ClearAll(); };

            list = new ListView();
            list.View = View.Details;
            list.HeaderStyle = ColumnHeaderStyle.None;
            list.FullRowSelect = true;
            list.HideSelection = false;
            list.MultiSelect = false;
            list.BorderStyle = BorderStyle.None;
            list.BackColor = Color.White;
            list.Font = Theme.FBase;
            list.OwnerDraw = false;
            list.Columns.Add("时间", 138);
            list.Columns.Add("规则", 150);
            list.Columns.Add("内容", 346);
            list.Columns.Add("结果", 104);
            try
            {
                ImageList il = new ImageList();
                il.ImageSize = new Size(1, 34);
                il.ColorDepth = ColorDepth.Depth32Bit;
                Bitmap bmp = new Bitmap(1, 34);
                il.Images.Add(bmp);
                list.SmallImageList = il;
            }
            catch { }

            Controls.Add(btnClear);
            Controls.Add(list);
            LayoutChildren();
        }

        protected override void OnResize(EventArgs e) { LayoutChildren(); base.OnResize(e); }

        void LayoutChildren()
        {
            if (list == null) return;
            cardRect = new Rectangle(24, 84, Width - 48, Height - 84 - 18);
            btnClear.Location = new Point(Width - 24 - 92, 24);
            list.SetBounds(cardRect.X + 8, cardRect.Y + 40, cardRect.Width - 16, cardRect.Height - 48);
        }

        public void RefreshData()
        {
            List<LogEntry> copy;
            lock (app.CfgLock) { copy = new List<LogEntry>(app.Cfg.History); }
            count = copy.Count;
            list.BeginUpdate();
            list.Items.Clear();
            for (int i = copy.Count - 1; i >= 0; i--)
            {
                LogEntry e = copy[i];
                ListViewItem it = new ListViewItem(e.Time.ToString("MM-dd HH:mm:ss"));
                it.SubItems.Add(e.Rule);
                it.SubItems.Add(e.Message.Replace("\r", " ").Replace("\n", " "));
                string oc; Color occ;
                if (e.Outcome == "quiet") { oc = "免打扰忽略"; occ = Color.FromArgb(180, 83, 9); }
                else if (e.Outcome == "limit") { oc = "超每日上限"; occ = Theme.Text2; }
                else { oc = "已提醒"; occ = Theme.OkDark; }
                it.SubItems.Add(oc);
                it.UseItemStyleForSubItems = false;
                it.ForeColor = Theme.Text;
                it.SubItems[0].ForeColor = Theme.Text2;
                it.SubItems[1].ForeColor = Color.FromArgb(30, 41, 59);
                it.SubItems[2].ForeColor = Color.FromArgb(51, 65, 85);
                it.SubItems[3].ForeColor = occ;
                list.Items.Add(it);
            }
            list.EndUpdate();
            list.Visible = copy.Count > 0;
            btnClear.Enabled = copy.Count > 0;
            Invalidate();
        }

        void ClearAll()
        {
            if (count == 0) return;
            if (MessageBox.Show(FindForm(), "确定清空全部提醒记录？", "天气哨兵", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            lock (app.CfgLock) { app.Cfg.History.Clear(); }
            app.RefreshUiLight();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.MainBg);
            UiKit.Text(g, "提醒记录", Theme.FPageTitle, Theme.Text, 24, 16);
            UiKit.Text(g, "最近 200 条触发记录 · 含被免打扰忽略的 · 新的在最上面", Theme.FSub, Theme.Text2, 25, 48);

            RectangleF card = new RectangleF(cardRect.X + 0.5f, cardRect.Y + 0.5f, cardRect.Width - 1.5f, cardRect.Height - 1.5f);
            UiKit.FillRound(g, card, 14f, Color.White);
            UiKit.DrawRound(g, card, 14f, Theme.CardBorder, 1f);

            int hx = list.Left + 4, hy = cardRect.Y + 14;
            UiKit.Text(g, "时间", Theme.FSmallB, Theme.Text3, hx, hy);
            UiKit.Text(g, "规则", Theme.FSmallB, Theme.Text3, hx + 138, hy);
            UiKit.Text(g, "内容", Theme.FSmallB, Theme.Text3, hx + 138 + 150, hy);
            UiKit.Text(g, "结果", Theme.FSmallB, Theme.Text3, hx + 138 + 150 + 346, hy);

            if (count == 0)
            {
                UiKit.TextCenter(g, "还没有提醒记录", Theme.FName, Color.FromArgb(100, 116, 139), new Rectangle(cardRect.X, cardRect.Y + cardRect.Height / 2 - 32, cardRect.Width, 26));
                UiKit.TextCenter(g, "规则被触发后会显示在这里", Theme.FBase, Theme.Text3, new Rectangle(cardRect.X, cardRect.Y + cardRect.Height / 2 + 2, cardRect.Width, 22));
            }
        }
    }
}
