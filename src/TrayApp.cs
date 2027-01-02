using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace WeatherAlert
{
    /// <summary>开机自启（HKCU Run）。</summary>
    public static class Startup
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ValueName = "WeatherAlert";

        public static bool IsEnabled()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, false))
                {
                    if (k == null) return false;
                    object v = k.GetValue(ValueName);
                    return v != null && v.ToString().Length > 0;
                }
            }
            catch { return false; }
        }

        public static void Set(bool on)
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (k == null) return;
                if (on) k.SetValue(ValueName, "\"" + Application.ExecutablePath + "\" --tray");
                else k.DeleteValue(ValueName, false);
            }
        }
    }

    /// <summary>托盘控制器：拥有配置、轮询线程、通知投递与主窗口生命周期。</summary>
    public class TrayApp : ApplicationContext
    {
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr hProcess, IntPtr min, IntPtr max);

        public readonly string DataDir;
        public readonly string CfgPath;
        public Config Cfg;
        public TrafficStore Traffic;
        public readonly object CfgLock = new object();
        public readonly object HistLock = new object();
        public List<Snapshot> History = new List<Snapshot>();
        public Icon AppIcon;
        public volatile bool Exiting;
        public bool Paused;
        public string StatusKind = "start"; // start / ok / err / paused
        public string StatusMsg = "";
        public DateTime LastUpdated = DateTime.MinValue;
        public DateTime NextCheckAt = DateTime.MinValue;
        public Snapshot LastSnap;
        public bool FirstRun;

        NotifyIcon ni;
        ToolStripMenuItem miPause;
        MainForm main;
        Thread worker;
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        EventWaitHandle showSignal, exitSignal;
        SynchronizationContext ui;
        PopupForm popup;
        readonly Queue<string[]> popupQueue = new Queue<string[]>();
        DateTime lastAqiAt = DateTime.MinValue;

        public TrayApp(string dataDir)
        {
            DataDir = dataDir;
            CfgPath = Path.Combine(dataDir, "config.json");
            FirstRun = !File.Exists(CfgPath);
            Cfg = ConfigStore.Load(CfgPath);
            Traffic = new TrafficStore(Path.Combine(dataDir, "traffic.json"));
            WeatherApi.OnTraffic = delegate(long bytes) { Traffic.Add(bytes); };

            ui = SynchronizationContext.Current;
            if (ui == null)
            {
                ui = new WindowsFormsSynchronizationContext();
                SynchronizationContext.SetSynchronizationContext(ui);
            }

            try { AppIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            if (AppIcon == null) AppIcon = SystemIcons.Application;

            ni = new NotifyIcon();
            ni.Icon = AppIcon;
            ni.Text = "天气提醒";
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Font = Theme.FBase;
            ToolStripMenuItem miOpen = new ToolStripMenuItem("打开主界面");
            miOpen.Font = new Font(Theme.FBase, FontStyle.Bold);
            miOpen.Click += delegate { ShowMain(); };
            ToolStripMenuItem miCheck = new ToolStripMenuItem("立即检查");
            miCheck.Click += delegate { TriggerCheck(); };
            miPause = new ToolStripMenuItem("暂停提醒");
            miPause.CheckOnClick = true;
            miPause.Click += delegate { TogglePause(miPause.Checked); };
            ToolStripMenuItem miExit = new ToolStripMenuItem("退出");
            miExit.Click += delegate { ExitApp(); };
            menu.Items.Add(miOpen);
            menu.Items.Add(miCheck);
            menu.Items.Add(miPause);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(miExit);
            ni.ContextMenuStrip = menu;
            ni.DoubleClick += delegate { ShowMain(); };
            ni.Visible = true;

            try
            {
                showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, Program.ShowEventName);
                exitSignal = new EventWaitHandle(false, EventResetMode.AutoReset, Program.ExitEventName);
                ThreadPool.RegisterWaitForSingleObject(showSignal, delegate(object s, bool timedOut)
                {
                    PostToUi(delegate { ShowMain(); });
                }, null, -1, false);
                ThreadPool.RegisterWaitForSingleObject(exitSignal, delegate(object s, bool timedOut)
                {
                    PostToUi(delegate { ExitApp(); });
                }, null, -1, false);
            }
            catch { }

            worker = new Thread(WorkerLoop);
            worker.IsBackground = true;
            worker.Name = "weather-poller";
            worker.Start();

            if (FirstRun)
            {
                // 首次运行：打开主界面并在「设置」里提示选择城市
                PostToUi(delegate { ShowMain(); });
            }
            else
            {
                PostToUi(delegate { RefreshTrayText(); });
            }
        }

        public void PostToUi(SendOrPostCallback cb)
        {
            try { ui.Post(cb, null); } catch { }
        }

        // ---------------- 轮询线程 ----------------

        void WorkerLoop()
        {
            bool firstRound = true;
            while (!Exiting)
            {
                int minutes;
                lock (CfgLock) { minutes = Math.Max(1, Cfg.PollMinutes); }
                if (!firstRound)
                {
                    NextCheckAt = DateTime.Now.AddMinutes(minutes);
                    PostToUi(delegate { if (main != null && !main.IsDisposed && main.Visible) main.RefreshHeader(); });
                    wake.WaitOne(minutes * 60 * 1000);
                    if (Exiting) break;
                }
                firstRound = false;
                DoPoll(); // 启动后立即抓一次，之后按间隔轮询
            }
        }

        void DoPoll()
        {
            Snapshot snap = null;
            string err = null;
            City city; string source;
            lock (CfgLock) { city = new City(); city.Name = Cfg.City.Name; city.Lat = Cfg.City.Lat; city.Lon = Cfg.City.Lon; source = Cfg.Source; }
            try { snap = WeatherApi.FetchForecast(city, source); }
            catch (Exception ex) { err = FriendlyError(ex); }

            if (snap == null)
            {
                StatusKind = "err";
                StatusMsg = err;
                NextCheckAt = DateTime.Now.AddMinutes(NextPollMinutes());
                PostToUi(delegate { AfterPoll(null); });
                return;
            }

            bool aqiOn; int aqiEvery;
            lock (CfgLock) { aqiOn = Cfg.AqiEnabled; aqiEvery = Math.Max(5, Cfg.AqiEveryMinutes); }
            if (aqiOn && (lastAqiAt == DateTime.MinValue || (DateTime.Now - lastAqiAt).TotalMinutes >= aqiEvery - 0.4))
            {
                try
                {
                    AirData a = WeatherApi.FetchAir(city);
                    snap.Aqi = a.Aqi; snap.Pm25 = a.Pm25; snap.Pm10 = a.Pm10;
                    lastAqiAt = DateTime.Now;
                }
                catch { /* 空气数据失败不致命，沿用上一次的值 */ }
            }
            Snapshot lastKnown = null;
            lock (HistLock) { if (History.Count > 0) lastKnown = History[History.Count - 1]; }
            if (!snap.Aqi.HasValue && lastKnown != null && lastKnown.Aqi.HasValue)
            {
                snap.Aqi = lastKnown.Aqi; snap.Pm25 = lastKnown.Pm25; snap.Pm10 = lastKnown.Pm10;
            }

            lock (HistLock)
            {
                History.Add(snap);
                while (History.Count > 48) History.RemoveAt(0);
            }

            List<FireResult> results = new List<FireResult>();
            bool pausedNow = Paused;
            bool dirty = false;
            lock (CfgLock)
            {
                if (!pausedNow)
                {
                    DateTime nowLocal = DateTime.Now;
                    results = Engine.Process(History, Cfg, nowLocal, nowLocal.ToUniversalTime());
                    dirty = results.Count > 0;
                }
                if (dirty)
                {
                    try { ConfigStore.Save(CfgPath, Cfg); } catch { }
                }
            }

            LastSnap = snap;
            LastUpdated = DateTime.Now;
            StatusKind = pausedNow ? "paused" : "ok";
            StatusMsg = "";
            NextCheckAt = DateTime.Now.AddMinutes(NextPollMinutes());
            PostToUi(delegate { RefreshTrayText(); AfterPoll(results); });
        }

        int NextPollMinutes()
        {
            lock (CfgLock) { return Math.Max(1, Cfg.PollMinutes); }
        }

        static string FriendlyError(Exception ex)
        {
            Exception e = ex;
            while (e.InnerException != null) e = e.InnerException;
            string m = e.Message;
            if (m != null && m.Length > 60) m = m.Substring(0, 60) + "…";
            return m;
        }

        // ---------------- UI 线程上的收尾与提醒 ----------------

        void AfterPoll(List<FireResult> results)
        {
            RefreshTrayText();
            if (main == null || main.IsDisposed || !main.Visible) TrimWorkingSet();
            else main.RefreshFromApp();
            if (results == null) return;
            List<FireResult> sent = new List<FireResult>();
            foreach (FireResult r in results) if (r.Outcome == "sent") sent.Add(r);
            if (sent.Count > 0) Deliver(sent);
        }

        void Deliver(List<FireResult> sent)
        {
            bool sound; string defMode; int popSec;
            lock (CfgLock) { sound = Cfg.Sound; defMode = Cfg.NotifyMode; popSec = Math.Max(2, Cfg.PopupSeconds); }
            if (sound)
            {
                try { System.Media.SystemSounds.Asterisk.Play(); } catch { }
            }
            foreach (FireResult fr in sent)
            {
                string mode = fr.Rule.NotifyMode == "default" ? defMode : fr.Rule.NotifyMode;
                string title = "天气提醒 · " + CurrentCityName();
                if (mode == "popup")
                {
                    popupQueue.Enqueue(new string[] { title, fr.Message });
                    if (popup == null || popup.IsDisposed || !popup.Visible) ShowNextPopup();
                }
                else
                {
                    try { ni.ShowBalloonTip(8000, title, fr.Message, ToolTipIcon.Info); } catch { }
                }
            }
        }

        void ShowNextPopup()
        {
            if (popupQueue.Count == 0) return;
            string[] item = popupQueue.Dequeue();
            int sec;
            lock (CfgLock) { sec = Math.Max(2, Cfg.PopupSeconds); }
            popup = new PopupForm(item[0], item[1], sec);
            popup.FormClosed += delegate { popup = null; if (popupQueue.Count > 0) ShowNextPopup(); };
            popup.Show();
        }

        public string CurrentCityName()
        {
            lock (CfgLock) { return Cfg.City.Name; }
        }

        public void RefreshTrayText()
        {
            string t = "天气提醒";
            Snapshot s = LastSnap;
            if (s != null)
            {
                t = CurrentCityName() + " " + s.Temp.ToString("0.#") + "℃ " + s.Text + " · " + s.Time.ToString("HH:mm");
                if (Paused) t += "（已暂停）";
            }
            if (t.Length > 63) t = t.Substring(0, 63);
            try { ni.Text = t; } catch { }
        }

        public void ShowMain()
        {
            if (main == null || main.IsDisposed)
            {
                main = new MainForm(this);
                main.Show();
            }
            else
            {
                if (!main.Visible) main.Show();
                if (main.WindowState == FormWindowState.Minimized) main.WindowState = FormWindowState.Normal;
            }
            main.Activate();
            main.BringToFront();
            main.RefreshAll();
        }

        public void OnMainHidden()
        {
            TrimWorkingSet();
        }

        /// <summary>回收工作集，降低任务管理器里的内存读数（主窗口未显示时调用）。</summary>
        public void TrimWorkingSet()
        {
            try { SetProcessWorkingSetSize(GetCurrentProcess(), (IntPtr)(-1), (IntPtr)(-1)); } catch { }
        }

        public void TriggerCheck()
        {
            NextCheckAt = DateTime.MinValue;
            wake.Set();
        }

        public void TogglePause(bool paused)
        {
            Paused = paused;
            if (miPause != null) miPause.Checked = paused;
            if (paused) { StatusKind = "paused"; StatusMsg = ""; }
            else { StatusKind = "ok"; StatusMsg = ""; }
            NextCheckAt = DateTime.Now.AddMinutes(NextPollMinutes());
            RefreshTrayText();
            if (main != null && !main.IsDisposed && main.Visible) main.RefreshFromApp();
        }

        public void OnSettingsChanged()
        {
            lastAqiAt = DateTime.MinValue; // 城市可能变了，下次立刻重取空气数据
            TriggerCheck(); // 让新的检查间隔立即生效
            RefreshTrayText();
            if (main != null && !main.IsDisposed && main.Visible) main.RefreshFromApp();
        }

        public void SaveConfigSafe()
        {
            lock (CfgLock)
            {
                try { ConfigStore.Save(CfgPath, Cfg); } catch { }
            }
        }

        /// <summary>界面里改了配置（如切换规则开关）后调用：保存并刷新界面。</summary>
        public void RefreshUiLight()
        {
            SaveConfigSafe();
            RefreshTrayText();
            if (main != null && !main.IsDisposed && main.Visible) main.RefreshFromApp();
        }

        public void ExitApp()
        {
            if (Exiting) return;
            Exiting = true;
            SaveConfigSafe();
            wake.Set();
            try { if (popup != null && !popup.IsDisposed) popup.Close(); } catch { }
            try
            {
                if (main != null && !main.IsDisposed) { main.AllowClose = true; main.Close(); }
            }
            catch { }
            try { ni.Visible = false; ni.Dispose(); } catch { }
            ExitThread();
        }

        public static void LogError(string dir, Exception ex)
        {
            if (ex == null) return;
            try
            {
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string f = Path.Combine(dir, "error.log");
                FileInfo fi = new FileInfo(f);
                if (fi.Exists && fi.Length > 64 * 1024) File.Delete(f);
                File.AppendAllText(f, "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " + ex + "\r\n", new UTF8Encoding(false));
            }
            catch { }
        }
    }
}
