using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace WeatherAlert
{
    /// <summary>星期多选胶囊。</summary>
    public class WeekdayPicker : Control
    {
        public event EventHandler MaskChanged;
        int mask = 127;
        int hover = -1;
        static readonly string[] Names = { "周一", "周二", "周三", "周四", "周五", "周六", "周日" };

        public int Mask
        {
            get { return mask; }
            set { mask = value & 127; Invalidate(); }
        }

        public WeekdayPicker()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(406, 28);
            BackColor = Color.White;
            TabStop = false;
        }

        Rectangle Chip(int i) { return new Rectangle(i * 58, 0, 52, 28); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            for (int i = 0; i < 7; i++)
            {
                Rectangle r = Chip(i);
                bool on = ((mask >> i) & 1) != 0;
                bool hv = i == hover && Enabled;
                if (on)
                {
                    UiKit.FillRound(g, new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), 8f, Enabled ? Theme.Accent : Color.FromArgb(203, 211, 222));
                    UiKit.TextCenter(g, Names[i], Theme.FSmallB, Color.White, r);
                }
                else
                {
                    UiKit.FillRound(g, new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), 8f, Enabled ? (hv ? Color.FromArgb(245, 247, 251) : Color.FromArgb(244, 246, 250)) : Color.FromArgb(248, 249, 251));
                    UiKit.DrawRound(g, new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), 8f, Enabled ? Color.FromArgb(224, 230, 240) : Color.FromArgb(236, 240, 246), 1f);
                    UiKit.TextCenter(g, Names[i], Theme.FSmallB, Enabled ? Color.FromArgb(71, 85, 105) : Theme.Text3, r);
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = -1;
            for (int i = 0; i < 7; i++) if (Chip(i).Contains(e.Location)) { h = i; break; }
            if (h != hover) { hover = h; Cursor = h >= 0 && Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { if (hover != -1) { hover = -1; Invalidate(); } base.OnMouseLeave(e); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled)
            {
                for (int i = 0; i < 7; i++)
                {
                    if (!Chip(i).Contains(e.Location)) continue;
                    mask ^= 1 << i;
                    Invalidate();
                    EventHandler h = MaskChanged;
                    if (h != null) h(this, EventArgs.Empty);
                    break;
                }
            }
            base.OnMouseClick(e);
        }

        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    }

    /// <summary>白底圆角分区块（替代系统 GroupBox）。</summary>
    public class SectionPanel : Panel
    {
        public string Title = "";
        public SectionPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.White);
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            UiKit.DrawRound(g, r, 12f, Color.FromArgb(226, 232, 240), 1f);
            if (!string.IsNullOrEmpty(Title)) UiKit.Text(g, Title, Theme.FCardTitle, Theme.Text, 16, 12);
        }
    }

    /// <summary>新建 / 编辑规则对话框（方案 B 风格）。在副本上编辑，点确定后由 Result 返回新规则。</summary>
    public class RuleEditForm : Form
    {
        public Rule Result;
        readonly Rule work;
        bool loading = true;
        string oldType = "";

        TextBox txtName, txtTpl;
        ComboBox cbType, cbNotify;
        ToggleSwitch tglUrgent, tglAllDay;
        NumericUpDown nudCd, nudMax;
        DateTimePicker dtStart, dtEnd;
        WeekdayPicker weekdays;
        SectionPanel secWindow;
        Panel pnlParams;
        readonly Dictionary<string, Control> paramCtrls = new Dictionary<string, Control>();
        UiButton btnOk, btnCancel;

        public RuleEditForm(Rule source, bool isNewRule)
        {
            work = Clone(source);
            if (string.IsNullOrEmpty(work.Template)) work.Template = RuleTypes.TemplateFor(work.Type);

            Text = isNewRule ? "新建规则" : "编辑规则";
            Font = Theme.FBase;
            BackColor = Color.White;
            ForeColor = Theme.Text;
            ClientSize = new Size(560, 600);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;
            KeyPreview = true;
            KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); };

            // 名称
            Controls.Add(Lbl("规则名称", 24, 24));
            txtName = new TextBox();
            txtName.SetBounds(100, 19, 436, 26);
            txtName.Font = Theme.FBase;
            txtName.BorderStyle = BorderStyle.FixedSingle;
            txtName.Text = work.Name;
            Controls.Add(txtName);

            // 类型
            Controls.Add(Lbl("触发条件", 24, 62));
            cbType = new ComboBox();
            cbType.DropDownStyle = ComboBoxStyle.DropDownList;
            cbType.FlatStyle = FlatStyle.Flat;
            cbType.SetBounds(100, 57, 436, 26);
            cbType.Font = Theme.FBase;
            cbType.Items.AddRange(RuleTypes.Names);
            Controls.Add(cbType);

            pnlParams = new Panel();
            pnlParams.SetBounds(100, 92, 436, 66);
            pnlParams.BackColor = Color.White;
            Controls.Add(pnlParams);

            // 提醒内容
            Controls.Add(Lbl("提醒内容", 24, 168));
            txtTpl = new TextBox();
            txtTpl.SetBounds(100, 163, 436, 72);
            txtTpl.Multiline = true;
            txtTpl.ScrollBars = ScrollBars.Vertical;
            txtTpl.Font = Theme.FBase;
            txtTpl.BorderStyle = BorderStyle.FixedSingle;
            txtTpl.Text = work.Template;
            Controls.Add(txtTpl);

            Label ph = new Label();
            ph.AutoSize = false;
            ph.Size = new Size(436, 36);
            ph.Location = new Point(100, 238);
            ph.Font = Theme.FSmall;
            ph.ForeColor = Theme.Text3;
            ph.BackColor = Color.White;
            ph.Text = "可用变量：{城市} {温度} {体感} {湿度} {天气} {原天气} {风速} {阵风}\r\n{降水} {未来降水} {AQI} {PM25} {幅度} {分钟} {窗口} {时间}";
            Controls.Add(ph);

            // 通知方式 + 紧急
            Controls.Add(Lbl("通知方式", 24, 287));
            cbNotify = new ComboBox();
            cbNotify.DropDownStyle = ComboBoxStyle.DropDownList;
            cbNotify.FlatStyle = FlatStyle.Flat;
            cbNotify.SetBounds(100, 282, 160, 26);
            cbNotify.Font = Theme.FBase;
            cbNotify.Items.AddRange(new object[] { "跟随全局设置", "系统通知（托盘气泡）", "弹窗卡片（右下角）" });
            Controls.Add(cbNotify);

            tglUrgent = new ToggleSwitch();
            tglUrgent.SetBounds(278, 283, 42, 24);
            tglUrgent.BackColor = Color.White;
            Controls.Add(tglUrgent);
            Label lblUrgent = new Label();
            lblUrgent.Text = "免打扰期间也提醒（紧急）";
            lblUrgent.AutoSize = true;
            lblUrgent.Font = Theme.FBase;
            lblUrgent.ForeColor = Theme.Text;
            lblUrgent.BackColor = Color.White;
            lblUrgent.Location = new Point(326, 286);
            Controls.Add(lblUrgent);

            // 冷却
            Controls.Add(Lbl("冷却时间", 24, 326));
            nudCd = MakeNud(0, 1440, 1, 0, work.CooldownMin, 100, 322, 72);
            Controls.Add(nudCd);
            Label h1 = new Label();
            h1.Text = "分钟（期间内同一规则不重复提醒，0 表示不限）";
            h1.AutoSize = true; h1.Font = Theme.FSmall; h1.ForeColor = Theme.Text2; h1.BackColor = Color.White;
            h1.Location = new Point(182, 328);
            Controls.Add(h1);

            // 每日上限
            Controls.Add(Lbl("每日上限", 24, 364));
            nudMax = MakeNud(0, 99, 1, 0, work.MaxPerDay, 100, 360, 72);
            Controls.Add(nudMax);
            Label h2 = new Label();
            h2.Text = "次（0 表示不限）";
            h2.AutoSize = true; h2.Font = Theme.FSmall; h2.ForeColor = Theme.Text2; h2.BackColor = Color.White;
            h2.Location = new Point(182, 366);
            Controls.Add(h2);

            // 生效时段
            secWindow = new SectionPanel();
            secWindow.Title = "生效时段";
            secWindow.SetBounds(24, 400, 512, 134);
            tglAllDay = new ToggleSwitch();
            tglAllDay.SetBounds(16, 36, 42, 24);
            tglAllDay.BackColor = Color.White;
            tglAllDay.Checked = work.AllDay;
            tglAllDay.CheckedChanged += delegate { EnableWindowControls(); };
            secWindow.Controls.Add(tglAllDay);
            Label lblAll = new Label();
            lblAll.Text = "全天生效（不限制星期与时段）";
            lblAll.AutoSize = true; lblAll.Font = Theme.FBase; lblAll.ForeColor = Theme.Text; lblAll.BackColor = Color.White;
            lblAll.Location = new Point(66, 39);
            secWindow.Controls.Add(lblAll);

            Label lf = new Label();
            lf.Text = "从"; lf.AutoSize = true; lf.Font = Theme.FBase; lf.ForeColor = Theme.Text; lf.BackColor = Color.White;
            lf.Location = new Point(16, 77);
            secWindow.Controls.Add(lf);
            dtStart = MakeTime(work.Start, 0, 0, 38, 72, 82);
            secWindow.Controls.Add(dtStart);
            Label lt = new Label();
            lt.Text = "到"; lt.AutoSize = true; lt.Font = Theme.FBase; lt.ForeColor = Theme.Text; lt.BackColor = Color.White;
            lt.Location = new Point(130, 77);
            secWindow.Controls.Add(lt);
            dtEnd = MakeTime(work.End, 23, 59, 152, 72, 82);
            secWindow.Controls.Add(dtEnd);
            Label wh = new Label();
            wh.Text = "支持跨零点（如 22:00 – 06:00）";
            wh.AutoSize = true; wh.Font = Theme.FSmall; wh.ForeColor = Theme.Text3; wh.BackColor = Color.White;
            wh.Location = new Point(246, 78);
            secWindow.Controls.Add(wh);

            weekdays = new WeekdayPicker();
            weekdays.SetBounds(16, 106, 406, 28);
            weekdays.Mask = work.WeekMask;
            secWindow.Controls.Add(weekdays);
            Controls.Add(secWindow);

            // 按钮
            btnCancel = new UiButton();
            btnCancel.Text = "取消"; btnCancel.Kind = BtnKind.Secondary; btnCancel.Radius = 10;
            btnCancel.SetBounds(444, 550, 92, 36); btnCancel.BgFill = Color.White;
            btnCancel.Click += delegate { Close(); };
            btnOk = new UiButton();
            btnOk.Text = "确定"; btnOk.Kind = BtnKind.Primary; btnOk.Radius = 10;
            btnOk.SetBounds(344, 550, 92, 36); btnOk.BgFill = Color.White;
            btnOk.Click += delegate { if (Collect()) { Result = work; DialogResult = DialogResult.OK; Close(); } };
            Controls.Add(btnCancel);
            Controls.Add(btnOk);

            // 初始化取值
            int ti = RuleTypes.IndexOf(work.Type);
            cbType.SelectedIndex = ti;
            oldType = work.Type;
            RebuildParams(work.Type, work.P);
            cbNotify.SelectedIndex = work.NotifyMode == "balloon" ? 1 : (work.NotifyMode == "popup" ? 2 : 0);
            tglUrgent.Checked = work.Urgent;
            EnableWindowControls();
            loading = false;
            cbType.SelectedIndexChanged += delegate { if (!loading) OnTypeChanged(); };
        }

        static Label Lbl(string text, int x, int y)
        {
            Label l = new Label();
            l.Text = text; l.AutoSize = true; l.Font = Theme.FBase; l.ForeColor = Theme.Text; l.BackColor = Color.White;
            l.Location = new Point(x, y);
            return l;
        }

        static Rule Clone(Rule s)
        {
            Rule r = new Rule();
            r.Id = s.Id; r.Name = s.Name; r.Enabled = s.Enabled; r.Type = s.Type;
            foreach (KeyValuePair<string, double> kv in s.P) r.P[kv.Key] = kv.Value;
            r.Template = s.Template; r.CooldownMin = s.CooldownMin; r.MaxPerDay = s.MaxPerDay;
            r.Urgent = s.Urgent; r.AllDay = s.AllDay; r.Start = s.Start; r.End = s.End;
            r.WeekMask = s.WeekMask; r.NotifyMode = s.NotifyMode;
            r.LastFired = s.LastFired; r.FiredDate = s.FiredDate; r.FiredCount = s.FiredCount;
            return r;
        }

        NumericUpDown MakeNud(double min, double max, double inc, int dec, double val, int x, int y, int w)
        {
            NumericUpDown n = new NumericUpDown();
            n.Minimum = (decimal)min;
            n.Maximum = (decimal)max;
            n.Increment = (decimal)inc;
            n.DecimalPlaces = dec;
            n.Location = new Point(x, y);
            n.Size = new Size(w, 26);
            n.Font = Theme.FBase;
            n.BorderStyle = BorderStyle.FixedSingle;
            n.BackColor = Color.White;
            decimal dv = (decimal)val;
            if (dv < n.Minimum) dv = n.Minimum;
            if (dv > n.Maximum) dv = n.Maximum;
            n.Value = dv;
            return n;
        }

        DateTimePicker MakeTime(string hm, int dh, int dm, int x, int y, int w)
        {
            DateTimePicker p = new DateTimePicker();
            int m = Engine.ParseHM(hm, dh * 60 + dm);
            p.Format = DateTimePickerFormat.Custom;
            p.CustomFormat = "HH:mm";
            p.ShowUpDown = true;
            p.Location = new Point(x, y);
            p.Size = new Size(w, 26);
            p.Font = Theme.FBase;
            p.Value = DateTime.Today.AddHours(m / 60).AddMinutes(m % 60);
            return p;
        }

        void EnableWindowControls()
        {
            bool on = !tglAllDay.Checked;
            dtStart.Enabled = on;
            dtEnd.Enabled = on;
            weekdays.Enabled = on;
        }

        void OnTypeChanged()
        {
            string newType = RuleTypes.Keys[cbType.SelectedIndex];
            if (newType == oldType) return;
            string cur = txtTpl.Text.Trim();
            if (cur.Length == 0 || cur == RuleTypes.TemplateFor(oldType)) txtTpl.Text = RuleTypes.TemplateFor(newType);
            RebuildParams(newType, null);
            oldType = newType;
        }

        void RebuildParams(string type, Dictionary<string, double> existing)
        {
            pnlParams.SuspendLayout();
            List<Control> old = new List<Control>();
            foreach (Control c in pnlParams.Controls) old.Add(c);
            pnlParams.Controls.Clear();
            foreach (Control c in old) c.Dispose();
            paramCtrls.Clear();

            List<ParamSpec> specs = RuleTypes.Params(type);
            for (int row = 0; row < specs.Count; row++)
            {
                ParamSpec sp = specs[row];
                Label l = new Label();
                l.Text = sp.Label;
                l.Location = new Point(0, row * 32 + 5);
                l.Size = new Size(104, 20);
                l.TextAlign = ContentAlignment.MiddleLeft;
                l.Font = Theme.FBase;
                l.ForeColor = Theme.Text;
                l.BackColor = Color.White;
                pnlParams.Controls.Add(l);

                double val = (existing != null && existing.ContainsKey(sp.Key)) ? existing[sp.Key] : sp.Def;
                if (type == "weather_change" && sp.Key == "target")
                {
                    ComboBox cb = new ComboBox();
                    cb.DropDownStyle = ComboBoxStyle.DropDownList;
                    cb.FlatStyle = FlatStyle.Flat;
                    cb.Location = new Point(108, row * 32);
                    cb.Size = new Size(150, 26);
                    cb.Font = Theme.FBase;
                    cb.Items.Add("任意变化");
                    foreach (string cn in RuleTypes.CatNames) cb.Items.Add("转为「" + cn + "」");
                    int idx = (int)Math.Round(val) + 1;
                    if (idx < 0 || idx >= cb.Items.Count) idx = 0;
                    cb.SelectedIndex = idx;
                    pnlParams.Controls.Add(cb);
                    paramCtrls[sp.Key] = cb;
                    Label u0 = new Label();
                    u0.Text = "（只在天气大类改变时提醒）";
                    u0.AutoSize = true;
                    u0.Location = new Point(266, row * 32 + 5);
                    u0.Font = Theme.FSmall;
                    u0.ForeColor = Theme.Text3;
                    u0.BackColor = Color.White;
                    pnlParams.Controls.Add(u0);
                }
                else
                {
                    NumericUpDown n = MakeNud(sp.Min, sp.Max, sp.Step, sp.Dec, val, 108, row * 32, 90);
                    pnlParams.Controls.Add(n);
                    paramCtrls[sp.Key] = n;
                    Label u = new Label();
                    u.Text = sp.Unit;
                    u.AutoSize = true;
                    u.Location = new Point(204, row * 32 + 5);
                    u.Font = Theme.FSmall;
                    u.ForeColor = Theme.Text3;
                    u.BackColor = Color.White;
                    pnlParams.Controls.Add(u);
                }
            }
            pnlParams.ResumeLayout();
        }

        bool Collect()
        {
            string name = txtName.Text.Trim();
            if (name.Length == 0)
            {
                MessageBox.Show(this, "请填写规则名称。", "天气哨兵", MessageBoxButtons.OK, MessageBoxIcon.Information);
                txtName.Focus();
                return false;
            }
            string tpl = txtTpl.Text.Trim();
            if (tpl.Length == 0)
            {
                MessageBox.Show(this, "请填写提醒内容（可用默认模板）。", "天气哨兵", MessageBoxButtons.OK, MessageBoxIcon.Information);
                txtTpl.Focus();
                return false;
            }
            work.Name = name;
            work.Type = RuleTypes.Keys[cbType.SelectedIndex];
            work.Template = tpl;
            work.P.Clear();
            foreach (ParamSpec sp in RuleTypes.Params(work.Type))
            {
                Control c;
                if (!paramCtrls.TryGetValue(sp.Key, out c)) continue;
                NumericUpDown n = c as NumericUpDown;
                if (n != null) { work.P[sp.Key] = (double)n.Value; continue; }
                ComboBox cb = c as ComboBox;
                if (cb != null) work.P[sp.Key] = (double)(cb.SelectedIndex - 1);
            }
            work.CooldownMin = (int)nudCd.Value;
            work.MaxPerDay = (int)nudMax.Value;
            work.NotifyMode = cbNotify.SelectedIndex == 1 ? "balloon" : (cbNotify.SelectedIndex == 2 ? "popup" : "default");
            work.Urgent = tglUrgent.Checked;
            work.AllDay = tglAllDay.Checked;
            work.Start = dtStart.Value.ToString("HH:mm");
            work.End = dtEnd.Value.ToString("HH:mm");
            int mask = weekdays.Mask;
            if (!work.AllDay && mask == 0)
            {
                MessageBox.Show(this, "未启用“全天生效”时，请至少选择一天。", "天气哨兵", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }
            if (mask == 0) mask = 127;
            work.WeekMask = mask;
            return true;
        }
    }
}
