using System;
using System.Drawing;
using System.Windows.Forms;

namespace WeatherAlert
{
    /// <summary>主窗口（方案 B）：左侧深色侧栏 + 右侧四页（规则 / 提醒记录 / 流量 / 设置）。</summary>
    public class MainForm : Form
    {
        readonly TrayApp app;
        public bool AllowClose;

        SideBar side;
        Panel host;
        RulesPage rulesPage;
        HistoryPage historyPage;
        TrafficPage trafficPage;
        SettingsPage settingsPage;
        Control[] pages;
        int idx;

        public MainForm(TrayApp a)
        {
            app = a;
            Text = "天气提醒";
            Font = Theme.FBase;
            BackColor = Theme.MainBg;
            ForeColor = Theme.Text;
            ClientSize = new Size(1000, 690);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            try { Icon = app.AppIcon; } catch { }

            side = new SideBar();
            side.SetBounds(0, 0, 184, 690);
            side.NavClicked += delegate(int i) { ShowPage(i); };
            side.PauseClicked += delegate { app.TogglePause(!app.Paused); };

            host = new Panel();
            host.SetBounds(184, 0, 816, 690);
            host.BackColor = Theme.MainBg;

            rulesPage = new RulesPage(app);
            historyPage = new HistoryPage(app);
            trafficPage = new TrafficPage(app);
            settingsPage = new SettingsPage(app);
            pages = new Control[] { rulesPage, historyPage, trafficPage, settingsPage };
            foreach (Control p in pages)
            {
                p.SetBounds(0, 0, 816, 690);
                p.Visible = false;
                host.Controls.Add(p);
            }
            Controls.Add(host);
            Controls.Add(side);

            ShowPage(0);
            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (!AllowClose && !app.Exiting && e.CloseReason == CloseReason.UserClosing)
                {
                    e.Cancel = true;
                    Hide();
                    app.OnMainHidden();
                }
            };
        }

        public void ShowPage(int i)
        {
            idx = i;
            for (int k = 0; k < pages.Length; k++) pages[k].Visible = k == i;
            side.ActiveIndex = i;
            RefreshSidebar();
            RefreshPage();
        }

        void RefreshPage()
        {
            if (idx == 0) rulesPage.RefreshData();
            else if (idx == 1) historyPage.RefreshData();
            else if (idx == 2) trafficPage.RefreshData();
            else settingsPage.RefreshView();
        }

        public void RefreshSidebar()
        {
            int total, enabled, hist, poll;
            lock (app.CfgLock)
            {
                total = app.Cfg.Rules.Count;
                enabled = 0;
                foreach (Rule r in app.Cfg.Rules) if (r.Enabled) enabled++;
                hist = app.Cfg.History.Count;
                poll = app.Cfg.PollMinutes;
            }
            side.SetState(idx, app.StatusKind, app.Paused, app.LastUpdated, app.NextCheckAt, total, enabled, hist, poll);
        }

        public void RefreshAll()
        {
            RefreshSidebar();
            RefreshPage();
        }

        public void RefreshFromApp()
        {
            RefreshSidebar();
            RefreshPage();
        }

        /// <summary>轮询线程唤醒时调用：只刷新侧栏与当前可见页。</summary>
        public void RefreshHeader()
        {
            if (!Visible) return;
            RefreshSidebar();
            if (idx == 0) rulesPage.RefreshData();
        }
    }
}
