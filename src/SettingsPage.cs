using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Windows.Forms;

namespace WeatherAlert
{
    /// <summary>白色圆角卡片容器，带左上角标题。</summary>
    public class SectionCard : Panel
    {
        public string Title = "";
        public SectionCard()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.MainBg;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.MainBg);
            RectangleF card = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            UiKit.FillRound(g, card, 14f, Color.White);
            UiKit.DrawRound(g, card, 14f, Theme.CardBorder, 1f);
            if (!string.IsNullOrEmpty(Title)) UiKit.Text(g, Title, Theme.FCardTitle, Theme.Text, 16, 13);
        }
    }

    /// <summary>设置页：位置 / 监测 / 提醒 / 启动 四张卡片 + 保存。</summary>
    public class SettingsPage : Control
    {
        readonly TrayApp app;
        SectionCard cardLoc, cardMon, cardNoti, cardStart, cardSource;
        Label lblCurCity, lblCityMsg, lblLastFetch, lblSaved, lblSearch, lblMode, lblPopup, lblSec, lblQuiet, lblTo, lblQuietHint, lblPoll, lblPollHint, lblAqi, lblAqiEvery, lblData, lblSound, lblAuto, about, lblSourceHint;
        TextBox txtCitySearch;
        UiButton btnSearchCity, btnApplyCity, btnSave;
        ListBox lbCityResults;
        ComboBox cbPoll, cbAqiEvery, cbNotifyMode, cbSource;
        ToggleSwitch tglAqi, tglSound, tglQuiet, tglAuto;
        NumericUpDown nudPopup;
        DateTimePicker dtQuietStart, dtQuietEnd;
        List<City> cityResults = new List<City>();

        public SettingsPage(TrayApp a)
        {
            app = a;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.MainBg;

            BuildLocation();
            BuildMonitor();
            BuildNotify();
            BuildStart();
            BuildSource();
            BuildFooter();
            LoadSettings();
        }

        static Label Lbl(string text, int x, int y, int w, Font f, Color c)
        {
            Label l = new Label();
            l.Text = text; l.Location = new Point(x, y); l.AutoSize = true;
            l.Font = f; l.ForeColor = c; l.BackColor = Color.White;
            return l;
        }

        static Label LblAuto(string text, int x, int y, Font f, Color c)
        {
            Label l = new Label();
            l.Text = text; l.Location = new Point(x, y); l.AutoSize = true;
            l.Font = f; l.ForeColor = c; l.BackColor = Color.White;
            return l;
        }

        ComboBox Combo(int x, int y, int w, string[] items)
        {
            ComboBox c = new ComboBox();
            c.DropDownStyle = ComboBoxStyle.DropDownList;
            c.FlatStyle = FlatStyle.Flat;
            c.Location = new Point(x, y); c.Size = new Size(w, 26); c.Font = Theme.FBase;
            c.Items.AddRange(items);
            return c;
        }

        // ---------- 位置 ----------
        void BuildLocation()
        {
            cardLoc = new SectionCard(); cardLoc.Title = "位置";
            cardLoc.SetBounds(24, 84, 378, 184);
            lblCurCity = Lbl("当前：北京", 16, 40, 346, Theme.FBase, Theme.Text);
            lblSearch = Lbl("搜索城市", 16, 70, 0, Theme.FBase, Theme.Text);
            txtCitySearch = new TextBox();
            txtCitySearch.Location = new Point(lblSearch.Right + 10, 67); txtCitySearch.Size = new Size(150, 26);
            txtCitySearch.Font = Theme.FBase; txtCitySearch.BorderStyle = BorderStyle.FixedSingle;
            txtCitySearch.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; DoCitySearch(); } };
            btnSearchCity = new UiButton(); btnSearchCity.Text = "搜索"; btnSearchCity.Kind = BtnKind.Secondary; btnSearchCity.Radius = 8; btnSearchCity.Font = Theme.FBold;
            btnSearchCity.SetBounds(txtCitySearch.Right + 8, 66, 64, 28); btnSearchCity.BgFill = Color.White;
            btnSearchCity.Click += delegate { DoCitySearch(); };

            lbCityResults = new ListBox();
            lbCityResults.Location = new Point(16, 100); lbCityResults.Size = new Size(212, 44);
            lbCityResults.Font = Theme.FBase; lbCityResults.Visible = false; lbCityResults.IntegralHeight = false;
            btnApplyCity = new UiButton(); btnApplyCity.Text = "使用所选"; btnApplyCity.Kind = BtnKind.Primary; btnApplyCity.Radius = 8; btnApplyCity.Font = Theme.FBold;
            btnApplyCity.SetBounds(236, 100, 104, 28); btnApplyCity.BgFill = Color.White; btnApplyCity.Visible = false;
            btnApplyCity.Click += delegate { ApplyCity(); };
            lblCityMsg = Lbl("", 16, 154, 346, Theme.FSmall, Theme.Text2);

            cardLoc.Controls.Add(lblCurCity); cardLoc.Controls.Add(lblSearch); cardLoc.Controls.Add(txtCitySearch);
            cardLoc.Controls.Add(btnSearchCity); cardLoc.Controls.Add(lbCityResults); cardLoc.Controls.Add(btnApplyCity); cardLoc.Controls.Add(lblCityMsg);
            Controls.Add(cardLoc);
        }

        // ---------- 监测 ----------
        void BuildMonitor()
        {
            cardMon = new SectionCard(); cardMon.Title = "监测";
            cardMon.SetBounds(24, 280, 378, 206);
            lblPoll = Lbl("检查间隔", 16, 40, 0, Theme.FBase, Theme.Text);
            cbPoll = Combo(lblPoll.Right + 10, 36, 94, new string[] { "5 分钟", "10 分钟", "15 分钟", "30 分钟" });
            lblPollHint = Lbl("10 分钟一次约 0.15–0.2 MB/天；失败将在下个周期重试", 16, 66, 0, Theme.FSmall, Theme.Text3);

            tglAqi = new ToggleSwitch(); tglAqi.SetBounds(16, 94, 42, 24); tglAqi.BackColor = Color.White;
            tglAqi.CheckedChanged += delegate { cbAqiEvery.Enabled = tglAqi.Checked; };
            lblAqi = LblAuto("监测空气质量（AQI / PM2.5）", 66, 96, Theme.FBase, Theme.Text);
            lblAqiEvery = Lbl("空气检查间隔", 16, 129, 0, Theme.FBase, Theme.Text);
            cbAqiEvery = Combo(lblAqiEvery.Right + 10, 124, 90, new string[] { "15 分钟", "30 分钟", "60 分钟" });

            lblLastFetch = Lbl("上次成功更新：—", 16, 160, 0, Theme.FSmall, Theme.Text2);
            lblData = Lbl("数据平台：Open-Meteo（免费、免密钥）", 16, 180, 0, Theme.FSmall, Theme.Text3);

            cardMon.Controls.Add(lblPoll); cardMon.Controls.Add(cbPoll); cardMon.Controls.Add(lblPollHint);
            cardMon.Controls.Add(tglAqi); cardMon.Controls.Add(lblAqi); cardMon.Controls.Add(lblAqiEvery); cardMon.Controls.Add(cbAqiEvery);
            cardMon.Controls.Add(lblLastFetch); cardMon.Controls.Add(lblData);
            Controls.Add(cardMon);
        }

        // ---------- 提醒 ----------
        void BuildNotify()
        {
            cardNoti = new SectionCard(); cardNoti.Title = "提醒";
            cardNoti.SetBounds(414, 84, 378, 208);
            lblMode = Lbl("通知方式", 16, 40, 0, Theme.FBase, Theme.Text);
            cbNotifyMode = Combo(lblMode.Right + 10, 36, 362 - (lblMode.Right + 10), new string[] { "系统通知（托盘气泡）", "弹窗卡片（右下角）" });

            tglSound = new ToggleSwitch(); tglSound.SetBounds(16, 78, 42, 24); tglSound.BackColor = Color.White;
            lblSound = LblAuto("提醒时播放提示音", 66, 80, Theme.FBase, Theme.Text);

            lblPopup = Lbl("弹窗停留", 16, 112, 0, Theme.FBase, Theme.Text);
            nudPopup = new NumericUpDown();
            nudPopup.Minimum = 2; nudPopup.Maximum = 60; nudPopup.Value = 8;
            nudPopup.Location = new Point(lblPopup.Right + 10, 108); nudPopup.Size = new Size(60, 26);
            nudPopup.Font = Theme.FBase; nudPopup.BorderStyle = BorderStyle.FixedSingle;
            nudPopup.BackColor = Color.White;
            lblSec = LblAuto("秒（点一下卡片即关）", nudPopup.Right + 8, 114, Theme.FSmall, Theme.Text3);

            tglQuiet = new ToggleSwitch(); tglQuiet.SetBounds(16, 148, 42, 24); tglQuiet.BackColor = Color.White;
            tglQuiet.CheckedChanged += delegate { dtQuietStart.Enabled = tglQuiet.Checked; dtQuietEnd.Enabled = tglQuiet.Checked; };
            lblQuiet = LblAuto("免打扰时段", 66, 150, Theme.FBase, Theme.Text);
            dtQuietEnd = MakeTimePicker(0, 144);
            dtQuietEnd.Location = new Point(362 - dtQuietEnd.Width, 144);
            lblTo = Lbl("至", 0, 150, 0, Theme.FBase, Theme.Text);
            lblTo.Location = new Point(dtQuietEnd.Left - lblTo.Width - 6, 150);
            dtQuietStart = MakeTimePicker(0, 144);
            dtQuietStart.Location = new Point(lblTo.Left - 4 - dtQuietStart.Width, 144);
            lblQuietHint = Lbl("期间普通提醒被丢弃、不补发；紧急规则除外", 16, 180, 346, Theme.FSmall, Theme.Text3);

            cardNoti.Controls.Add(lblMode); cardNoti.Controls.Add(cbNotifyMode);
            cardNoti.Controls.Add(tglSound); cardNoti.Controls.Add(lblSound);
            cardNoti.Controls.Add(lblPopup); cardNoti.Controls.Add(nudPopup); cardNoti.Controls.Add(lblSec);
            cardNoti.Controls.Add(tglQuiet); cardNoti.Controls.Add(lblQuiet);
            cardNoti.Controls.Add(dtQuietStart); cardNoti.Controls.Add(lblTo); cardNoti.Controls.Add(dtQuietEnd);
            cardNoti.Controls.Add(lblQuietHint);
            Controls.Add(cardNoti);
        }

        DateTimePicker MakeTimePicker(int x, int y)
        {
            DateTimePicker p = new DateTimePicker();
            p.Format = DateTimePickerFormat.Custom;
            p.CustomFormat = "HH:mm";
            p.ShowUpDown = true;
            p.Location = new Point(x, y); p.Size = new Size(80, 26); p.Font = Theme.FBase;
            return p;
        }

        // ---------- 启动 ----------
        void BuildStart()
        {
            cardStart = new SectionCard(); cardStart.Title = "启动";
            cardStart.SetBounds(414, 304, 378, 86);
            tglAuto = new ToggleSwitch(); tglAuto.SetBounds(16, 46, 42, 24); tglAuto.BackColor = Color.White;
            lblAuto = LblAuto("开机自动启动（登录后在托盘静默运行）", 66, 48, Theme.FBase, Theme.Text);
            cardStart.Controls.Add(tglAuto); cardStart.Controls.Add(lblAuto);
            Controls.Add(cardStart);
        }

        // ---------- 信息来源 ----------
        void BuildSource()
        {
            cardSource = new SectionCard(); cardSource.Title = "信息来源";
            cardSource.SetBounds(414, 400, 378, 94);
            string[] names = new string[WeatherSources.All.Length];
            for (int i = 0; i < names.Length; i++) names[i] = WeatherSources.All[i].Name;
            cbSource = Combo(16, 40, 346, names);
            lblSourceHint = Lbl("保存后生效；仅影响天气与降水，空气与城市搜索不变", 16, 71, 346, Theme.FSmall, Theme.Text3);
            cardSource.Controls.Add(cbSource);
            cardSource.Controls.Add(lblSourceHint);
            Controls.Add(cardSource);
        }

        // ---------- 底部 ----------
        void BuildFooter()
        {
            btnSave = new UiButton(); btnSave.Text = "保存设置"; btnSave.Kind = BtnKind.Primary; btnSave.Radius = 10; btnSave.Font = Theme.FBtn;
            btnSave.SetBounds(24, 502, 122, 36); btnSave.BgFill = Theme.MainBg;
            btnSave.Click += delegate { SaveSettings(); };
            lblSaved = new Label();
            lblSaved.AutoSize = true; lblSaved.Font = Theme.FSmall; lblSaved.ForeColor = Theme.Text2;
            lblSaved.BackColor = Theme.MainBg; lblSaved.Location = new Point(158, 513); lblSaved.Text = "";
            about = new Label();
            about.AutoSize = false; about.Size = new Size(378, 36); about.Location = new Point(414, 504);
            about.Font = Theme.FSmall; about.ForeColor = Theme.Text3; about.BackColor = Theme.MainBg;
            about.Text = "天气提醒 1.2.0 · 配置保存在 %APPDATA%\\WeatherAlert\r\n退出/卸载：右键托盘图标退出；卸载在系统「已安装的应用」中操作";
            Controls.Add(btnSave); Controls.Add(lblSaved); Controls.Add(about);
        }

        // ---------- 读写 ----------
        static int PollIndex(int minutes) { switch (minutes) { case 5: return 0; case 15: return 2; case 30: return 3; default: return 1; } }
        static int PollMinutes(int idx) { switch (idx) { case 0: return 5; case 2: return 15; case 3: return 30; default: return 10; } }
        static int AqiIndex(int minutes) { switch (minutes) { case 15: return 0; case 60: return 2; default: return 1; } }
        static int AqiMinutes(int idx) { switch (idx) { case 0: return 15; case 2: return 60; default: return 30; } }
        static DateTime TimeOf(string hm, int dh)
        {
            int m = Engine.ParseHM(hm, dh * 60);
            return DateTime.Today.AddHours(m / 60).AddMinutes(m % 60);
        }

        void LoadSettings()
        {
            lock (app.CfgLock)
            {
                cbPoll.SelectedIndex = PollIndex(app.Cfg.PollMinutes);
                cbSource.SelectedIndex = WeatherSources.IndexOf(app.Cfg.Source);
                tglAqi.Checked = app.Cfg.AqiEnabled;
                cbAqiEvery.SelectedIndex = AqiIndex(app.Cfg.AqiEveryMinutes);
                cbAqiEvery.Enabled = app.Cfg.AqiEnabled;
                cbNotifyMode.SelectedIndex = app.Cfg.NotifyMode == "popup" ? 1 : 0;
                tglSound.Checked = app.Cfg.Sound;
                int ps = app.Cfg.PopupSeconds; if (ps < 2) ps = 2; if (ps > 60) ps = 60;
                nudPopup.Value = ps;
                tglQuiet.Checked = app.Cfg.Quiet.Enabled;
                dtQuietStart.Value = TimeOf(app.Cfg.Quiet.Start, 23);
                dtQuietEnd.Value = TimeOf(app.Cfg.Quiet.End, 7);
                dtQuietStart.Enabled = tglQuiet.Checked;
                dtQuietEnd.Enabled = tglQuiet.Checked;
            }
            try { tglAuto.Checked = Startup.IsEnabled(); } catch { }
            RefreshView();
        }

        public void RefreshView()
        {
            lock (app.CfgLock)
            {
                lblCurCity.Text = "当前：" + app.Cfg.City.Name + "（" + app.Cfg.City.Lat.ToString("0.00") + ", " + app.Cfg.City.Lon.ToString("0.00") + "）";
            }
            lblLastFetch.Text = app.LastUpdated == DateTime.MinValue ? "上次成功更新：—" : "上次成功更新：" + app.LastUpdated.ToString("HH:mm:ss");
        }

        void SaveSettings()
        {
            lock (app.CfgLock)
            {
                app.Cfg.PollMinutes = PollMinutes(cbPoll.SelectedIndex);
                app.Cfg.Source = WeatherSources.KeyAt(cbSource.SelectedIndex);
                app.Cfg.AqiEnabled = tglAqi.Checked;
                app.Cfg.AqiEveryMinutes = AqiMinutes(cbAqiEvery.SelectedIndex);
                app.Cfg.NotifyMode = cbNotifyMode.SelectedIndex == 1 ? "popup" : "balloon";
                app.Cfg.Sound = tglSound.Checked;
                app.Cfg.PopupSeconds = (int)nudPopup.Value;
                app.Cfg.Quiet.Enabled = tglQuiet.Checked;
                app.Cfg.Quiet.Start = dtQuietStart.Value.ToString("HH:mm");
                app.Cfg.Quiet.End = dtQuietEnd.Value.ToString("HH:mm");
            }
            string autoErr = null;
            try { Startup.Set(tglAuto.Checked); }
            catch (Exception ex) { autoErr = ex.Message; }
            app.SaveConfigSafe();
            app.OnSettingsChanged();
            lblSaved.ForeColor = autoErr == null ? Theme.Text2 : Theme.Err;
            lblSaved.Text = autoErr == null ? "已保存 " + DateTime.Now.ToString("HH:mm:ss") : "已保存，开机自启写入失败：" + autoErr;
        }

        // ---------- 城市搜索 ----------
        void DoCitySearch()
        {
            string q = txtCitySearch.Text.Trim();
            if (q.Length == 0) { lblCityMsg.Text = "请输入城市名，例如：上海、深圳、杭州"; return; }
            btnSearchCity.Enabled = false;
            lblCityMsg.Text = "正在搜索…";
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<City> res = null;
                string err = null;
                try { res = WeatherApi.SearchCity(q); }
                catch (Exception ex) { err = ex.Message; }
                app.PostToUi(delegate { OnCityResults(res, err); });
            });
        }

        void OnCityResults(List<City> res, string err)
        {
            btnSearchCity.Enabled = true;
            lbCityResults.Visible = false;
            btnApplyCity.Visible = false;
            cityResults.Clear();
            lbCityResults.Items.Clear();
            if (err != null)
            {
                lblCityMsg.Text = "搜索失败（检查网络后重试）：" + (err.Length > 34 ? err.Substring(0, 34) : err);
                return;
            }
            if (res == null || res.Count == 0)
            {
                lblCityMsg.Text = "没有找到「" + txtCitySearch.Text.Trim() + "」，可试试拼音或英文名，如 shanghai。";
                return;
            }
            foreach (City c in res)
            {
                cityResults.Add(c);
                lbCityResults.Items.Add(c.Display);
            }
            lbCityResults.Visible = true;
            btnApplyCity.Visible = true;
            lbCityResults.SelectedIndex = 0;
            lblCityMsg.Text = "找到 " + res.Count + " 个结果：选中后点「使用所选」";
        }

        void ApplyCity()
        {
            int i = lbCityResults.SelectedIndex;
            if (i < 0 || i >= cityResults.Count) return;
            City c = cityResults[i];
            lock (app.CfgLock)
            {
                app.Cfg.City = new City();
                app.Cfg.City.Name = c.Name;
                app.Cfg.City.Lat = c.Lat;
                app.Cfg.City.Lon = c.Lon;
            }
            app.SaveConfigSafe();
            app.OnSettingsChanged();
            lbCityResults.Visible = false;
            btnApplyCity.Visible = false;
            cityResults.Clear();
            lbCityResults.Items.Clear();
            lblCityMsg.Text = "已切换到 " + c.Name + "，正在刷新天气…";
            RefreshView();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.MainBg);
            UiKit.Text(g, "设置", Theme.FPageTitle, Theme.Text, 24, 16);
            UiKit.Text(g, "城市、轮询间隔、信息来源、通知方式与免打扰；修改后点「保存设置」生效", Theme.FSub, Theme.Text2, 25, 48);
        }
    }
}
