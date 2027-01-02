using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace WeatherAlert
{
    static class Program
    {
        public const string MutexName = "Local\\WeatherAlert_SingleInstance";
        public const string ShowEventName = "Local\\WeatherAlert_Show";
        public const string ExitEventName = "Local\\WeatherAlert_Exit";

        [DllImport("kernel32.dll")] static extern bool AttachConsole(int dwProcessId);
        [DllImport("kernel32.dll")] static extern bool FreeConsole();

        [STAThread]
        static void Main(string[] args)
        {
            bool diagnose = false, exitReq = false;
            string dataDir = null;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a == "--diagnose") diagnose = true;
                else if (a == "--exit") exitReq = true;
                else if (a == "--datadir" && i + 1 < args.Length) { dataDir = args[i + 1]; i++; }
            }
            if (dataDir == null)
                dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WeatherAlert");

            if (exitReq)
            {
                try { using (EventWaitHandle ev = EventWaitHandle.OpenExisting(ExitEventName)) { ev.Set(); } } catch { }
                return;
            }
            if (diagnose) { Diagnose(dataDir); return; }

            bool created;
            using (Mutex mtx = new Mutex(true, MutexName, out created))
            {
                if (!created)
                {
                    // 已有实例：让它把主窗口显示出来
                    try { using (EventWaitHandle ev = EventWaitHandle.OpenExisting(ShowEventName)) { ev.Set(); } } catch { }
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { TrayApp.LogError(dataDir, e.Exception); };
                AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { TrayApp.LogError(dataDir, e.ExceptionObject as Exception); };

                TrayApp app = new TrayApp(dataDir);
                Application.Run(app);
            }
        }

        // 命令行自检：不弹界面，抓一次真实数据并打印（输出同时写入 <datadir>\diagnose.txt）
        static void Diagnose(string dataDir)
        {
            AttachConsole(-1);
            StringBuilder sb = new StringBuilder();
            Action<string> W = delegate(string s) { sb.AppendLine(s); try { Console.WriteLine(s); } catch { } };
            try
            {
                W("== 天气提醒 自检 ==");
                string path = Path.Combine(dataDir, "config.json");
                W("配置目录: " + dataDir + (File.Exists(path) ? "（已存在配置）" : "（无配置，使用默认值）"));
                Config cfg = ConfigStore.Load(path);
                City city = cfg.City;
                W("城市: " + city.Name + " (" + city.Lat.ToString("0.####", CultureInfo.InvariantCulture) + ", " + city.Lon.ToString("0.####", CultureInfo.InvariantCulture) + ")");
                W("信息来源: " + WeatherSources.Get(cfg.Source).Name);

                Stopwatch sw = Stopwatch.StartNew();
                Snapshot s = WeatherApi.FetchForecast(city, cfg.Source);
                sw.Stop();
                W("天气接口: OK " + sw.ElapsedMilliseconds + "ms → " + s.Text + "(" + s.Code + ") " + s.Temp.ToString("0.#", CultureInfo.InvariantCulture) + "℃ 体感 " + s.Feels.ToString("0.#", CultureInfo.InvariantCulture) + "℃ 湿度 " + s.Humidity.ToString("0", CultureInfo.InvariantCulture) + "% 风速 " + s.Wind.ToString("0.#", CultureInfo.InvariantCulture) + " 阵风 " + s.Gust.ToString("0.#", CultureInfo.InvariantCulture) + " 当前降水 " + s.Precip.ToString("0.##", CultureInfo.InvariantCulture) + "mm 正在降水=" + s.Wet);
                List<string> nxt = new List<string>();
                foreach (double d in s.Next) nxt.Add(d.ToString("0.##", CultureInfo.InvariantCulture));
                W("未来 15 分钟块降水(mm): [" + string.Join(", ", nxt.ToArray()) + "]");

                sw.Restart();
                try
                {
                    AirData a = WeatherApi.FetchAir(city);
                    sw.Stop();
                    s.Aqi = a.Aqi; s.Pm25 = a.Pm25; s.Pm10 = a.Pm10;
                    W("空气接口: OK " + sw.ElapsedMilliseconds + "ms → AQI(US) " + a.Aqi.ToString("0", CultureInfo.InvariantCulture) + " PM2.5 " + a.Pm25.ToString("0.#", CultureInfo.InvariantCulture) + " PM10 " + a.Pm10.ToString("0.#", CultureInfo.InvariantCulture));
                }
                catch (Exception ex) { W("空气接口: 失败 → " + ex.Message); }

                sw.Restart();
                try
                {
                    List<City> r = WeatherApi.SearchCity("上海");
                    sw.Stop();
                    W("城市搜索: OK " + sw.ElapsedMilliseconds + "ms → " + r.Count + " 条" + (r.Count > 0 ? "，首条: " + r[0].Display : ""));
                }
                catch (Exception ex) { W("城市搜索: 失败 → " + ex.Message); }

                List<Snapshot> h = new List<Snapshot>();
                h.Add(s);
                List<FireResult> fires = Engine.Process(h, cfg, DateTime.Now, DateTime.Now.ToUniversalTime());
                W("规则数: " + cfg.Rules.Count + "；首条采样触发 " + fires.Count + " 条" + (fires.Count > 0 ? " → " + fires[0].Message : ""));
                foreach (Rule rr in cfg.Rules) W("  - [" + (rr.Enabled ? "启用" : "停用") + "] " + rr.Name + "：" + RuleTypes.Summary(rr) + "，冷却 " + rr.CooldownMin + " 分钟");
                W("== 自检结束 ==");
            }
            catch (Exception ex)
            {
                W("自检失败: " + ex.ToString());
            }
            try
            {
                if (!Directory.Exists(dataDir)) Directory.CreateDirectory(dataDir);
                File.WriteAllText(Path.Combine(dataDir, "diagnose.txt"), sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
            try { FreeConsole(); } catch { }
        }
    }
}
