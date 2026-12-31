using System;
using System.Collections.Generic;
using System.Globalization;

namespace WeatherAlert
{
    public class FireResult
    {
        public Rule Rule;
        public string Message;
        public string Outcome; // sent / quiet
    }

    public class EvalResult
    {
        public bool Triggered;
        public double Delta;
        public int Minutes;
        public double WindowMin;
        public Snapshot Old;
        public Snapshot Prev;
    }

    /// <summary>规则引擎与通知策略（纯逻辑，不依赖界面，可单测）。</summary>
    public static class Engine
    {
        public const int DailyLateMinutes = 30;

        public static int ParseHM(string hm, int def)
        {
            if (string.IsNullOrEmpty(hm)) return def;
            string[] parts = hm.Split(':');
            if (parts.Length != 2) return def;
            int h, m;
            if (!int.TryParse(parts[0], out h) || !int.TryParse(parts[1], out m)) return def;
            if (h < 0 || h > 23 || m < 0 || m > 59) return def;
            return h * 60 + m;
        }

        public static bool InQuiet(QuietCfg q, DateTime now)
        {
            if (q == null || !q.Enabled) return false;
            int s = ParseHM(q.Start, 23 * 60), e = ParseHM(q.End, 7 * 60);
            if (s == e) return false;
            int m = now.Hour * 60 + now.Minute;
            if (s < e) return m >= s && m < e;
            return m >= s || m < e;
        }

        public static bool InActiveWindow(Rule r, DateTime now)
        {
            if (r.AllDay) return true;
            int s = ParseHM(r.Start, 0), e = ParseHM(r.End, 23 * 60 + 59);
            if (s == e) return true;
            int m = now.Hour * 60 + now.Minute;
            int idx = ((int)now.DayOfWeek + 6) % 7; // 周一=0 ... 周日=6
            bool todayOn = ((r.WeekMask >> idx) & 1) != 0;
            if (s < e) return m >= s && m < e && todayOn;
            // 跨零点：如 22:00–06:00
            if (m >= s) return todayOn;
            if (m < e)
            {
                int yIdx = (idx + 6) % 7;
                return ((r.WeekMask >> yIdx) & 1) != 0;
            }
            return false;
        }

        /// <summary>找到“至少 windowMin 分钟前”的最近一条采样；历史不足返回 null。</summary>
        public static Snapshot FindOlder(List<Snapshot> history, Snapshot cur, double windowMin)
        {
            DateTime target = cur.Time.AddMinutes(-windowMin);
            for (int i = history.Count - 2; i >= 0; i--)
            {
                if (history[i].Time <= target) return history[i];
            }
            return null;
        }

        public static EvalResult Evaluate(Rule r, List<Snapshot> history, DateTime nowLocal)
        {
            EvalResult res = new EvalResult();
            if (history == null || history.Count == 0) return res;
            Snapshot cur = history[history.Count - 1];
            Snapshot prev = history.Count >= 2 ? history[history.Count - 2] : null;
            res.Prev = prev;

            switch (r.Type)
            {
                case "rain_soon":
                    {
                        double minutes = r.Get("minutes", 60), th = r.Get("threshold", 0.1);
                        if (cur.Wet) return res; // 已经在降水，交给“开始下雨”规则
                        int slots = (int)Math.Round(minutes / 15.0);
                        for (int i = 1; i <= slots && cur.Next != null && i < cur.Next.Length; i++)
                        {
                            if (cur.Next[i] >= th)
                            {
                                res.Triggered = true;
                                res.Minutes = i * 15;
                                res.Delta = cur.Next[i];
                                return res;
                            }
                        }
                        return res;
                    }
                case "rain_start":
                    res.Triggered = prev != null && cur.Wet && !prev.Wet;
                    return res;
                case "rain_stop":
                    res.Triggered = prev != null && !cur.Wet && prev.Wet;
                    return res;
                case "temp_rise":
                case "temp_fall":
                    {
                        double w = r.Get("windowMin", 30), v = r.Get("value", 5);
                        res.WindowMin = w;
                        Snapshot old = FindOlder(history, cur, w);
                        if (old == null) return res;
                        res.Old = old;
                        res.Delta = cur.Temp - old.Temp;
                        res.Triggered = r.Type == "temp_rise" ? res.Delta >= v : -res.Delta >= v;
                        return res;
                    }
                case "temp_above":
                    res.Triggered = prev != null && cur.Temp >= r.Get("value", 35) && prev.Temp < r.Get("value", 35);
                    return res;
                case "temp_below":
                    res.Triggered = prev != null && cur.Temp <= r.Get("value", 0) && prev.Temp > r.Get("value", 0);
                    return res;
                case "wind_above":
                    {
                        double v = r.Get("value", 40);
                        res.Triggered = prev != null && cur.Wind >= v && prev.Wind < v;
                        return res;
                    }
                case "wind_rise":
                    {
                        double w = r.Get("windowMin", 30), v = r.Get("value", 15);
                        res.WindowMin = w;
                        Snapshot old = FindOlder(history, cur, w);
                        if (old == null) return res;
                        res.Old = old;
                        res.Delta = cur.Wind - old.Wind;
                        res.Triggered = res.Delta >= v;
                        return res;
                    }
                case "aqi_above":
                    {
                        double v = r.Get("value", 150);
                        res.Triggered = prev != null && cur.Aqi.HasValue && prev.Aqi.HasValue
                            && cur.Aqi.Value >= v && prev.Aqi.Value < v;
                        return res;
                    }
                case "aqi_rise":
                    {
                        double w = r.Get("windowMin", 60), v = r.Get("value", 50);
                        res.WindowMin = w;
                        Snapshot old = FindOlder(history, cur, w);
                        if (old == null || !cur.Aqi.HasValue || !old.Aqi.HasValue) return res;
                        res.Old = old;
                        res.Delta = cur.Aqi.Value - old.Aqi.Value;
                        res.Triggered = res.Delta >= v;
                        return res;
                    }
                case "weather_change":
                    {
                        if (prev == null) return res;
                        int target = (int)Math.Round(r.Get("target", -1));
                        res.Triggered = cur.Cat != prev.Cat && (target < 0 || cur.Cat == target);
                        return res;
                    }
                case "daily":
                    {
                        int h = (int)Math.Round(r.Get("hour", 7)), mi = (int)Math.Round(r.Get("minute", 30));
                        if (h < 0 || h > 23) h = 7;
                        if (mi < 0 || mi > 59) mi = 30;
                        DateTime sched = nowLocal.Date.AddHours(h).AddMinutes(mi);
                        if (nowLocal >= sched && nowLocal <= sched.AddMinutes(DailyLateMinutes)) res.Triggered = true;
                        return res;
                    }
            }
            return res;
        }

        static string F(double v, string fmt)
        {
            return v.ToString(fmt, CultureInfo.InvariantCulture);
        }

        public static string Format(Rule r, Snapshot cur, EvalResult e, City city, DateTime now)
        {
            string s = string.IsNullOrEmpty(r.Template) ? RuleTypes.TemplateFor(r.Type) : r.Template;
            string aqi = cur.Aqi.HasValue ? F(cur.Aqi.Value, "0") : "—";
            string pm25 = cur.Pm25.HasValue ? F(cur.Pm25.Value, "0") : "—";
            string delta = (e.Delta >= 0 ? "+" : "") + F(e.Delta, "0.#");
            s = s.Replace("{城市}", city.Name);
            s = s.Replace("{温度}", F(cur.Temp, "0.#"));
            s = s.Replace("{体感}", F(cur.Feels, "0.#"));
            s = s.Replace("{湿度}", F(cur.Humidity, "0"));
            s = s.Replace("{风速}", F(cur.Wind, "0.#"));
            s = s.Replace("{阵风}", F(cur.Gust, "0.#"));
            s = s.Replace("{降水}", F(cur.Precip, "0.##"));
            s = s.Replace("{未来降水}", F(cur.SumNext(0, 8), "0.#"));
            s = s.Replace("{AQI}", aqi);
            s = s.Replace("{PM25}", pm25);
            s = s.Replace("{原天气}", e.Prev != null ? e.Prev.Text : "—");
            s = s.Replace("{天气}", cur.Text);
            s = s.Replace("{幅度}", delta);
            s = s.Replace("{分钟}", e.Minutes.ToString(CultureInfo.InvariantCulture));
            s = s.Replace("{窗口}", F(e.WindowMin, "0"));
            s = s.Replace("{时间}", now.ToString("HH:mm", CultureInfo.InvariantCulture));
            return s;
        }

        /// <summary>
        /// 对最新采样评估全部规则。会就地修改 rule.LastFired / FiredDate / FiredCount 并写入 cfg.History。
        /// 返回所有“触发”的项：Outcome="sent" 表示应提醒；"quiet" 表示被免打扰丢弃（仅记录）。
        /// </summary>
        public static List<FireResult> Process(List<Snapshot> history, Config cfg, DateTime nowLocal, DateTime nowUtc)
        {
            List<FireResult> outp = new List<FireResult>();
            if (history == null || history.Count == 0) return outp;
            Snapshot cur = history[history.Count - 1];
            string today = nowLocal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            foreach (Rule r in cfg.Rules)
            {
                if (!r.Enabled) continue;
                EvalResult e = Evaluate(r, history, nowLocal);
                if (!e.Triggered) continue;

                if (!r.AllDay && !InActiveWindow(r, nowLocal)) continue;
                if (r.Type == "daily" && r.FiredDate == today) continue;

                // 冷却
                if (r.CooldownMin > 0 && r.LastFired.HasValue
                    && (nowUtc - r.LastFired.Value).TotalMinutes < r.CooldownMin)
                    continue;

                // 每日上限
                int cntToday = r.FiredDate == today ? r.FiredCount : 0;
                if (r.MaxPerDay > 0 && cntToday >= r.MaxPerDay) continue;

                string msg = Format(r, cur, e, cfg.City, nowLocal);
                bool quiet = InQuiet(cfg.Quiet, nowLocal) && !r.Urgent;

                FireResult fr = new FireResult();
                fr.Rule = r;
                fr.Message = msg;

                if (quiet)
                {
                    fr.Outcome = "quiet";
                    r.LastFired = nowUtc;
                    if (r.Type == "daily") r.FiredDate = today;
                    cfg.History.Add(new LogEntry { Time = nowLocal, Rule = r.Name, Message = msg, Outcome = "quiet" });
                }
                else
                {
                    fr.Outcome = "sent";
                    r.LastFired = nowUtc;
                    if (r.FiredDate != today) { r.FiredDate = today; r.FiredCount = 0; }
                    r.FiredCount++;
                    cfg.History.Add(new LogEntry { Time = nowLocal, Rule = r.Name, Message = msg, Outcome = "sent" });
                }
                outp.Add(fr);
            }

            while (cfg.History.Count > 200) cfg.History.RemoveAt(0);
            return outp;
        }
    }
}
