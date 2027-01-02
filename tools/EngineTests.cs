using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using WeatherAlert;

// 规则引擎自动化测试（控制台）。用法：EngineTests.exe
public static class EngineTests
{
    static int pass = 0, fail = 0;

    static void Check(bool cond, string name)
    {
        if (cond) { pass++; Console.WriteLine("  PASS  " + name); }
        else { fail++; Console.WriteLine("  FAIL  " + name); }
    }

    static DateTime T(string s)
    {
        return DateTime.ParseExact(s, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
    }

    static Snapshot Snap(string time, double temp, bool wet)
    {
        Snapshot s = new Snapshot();
        s.Time = T(time);
        s.Temp = temp; s.Feels = temp; s.Humidity = 50; s.Precip = wet ? 0.6 : 0; s.Wind = 8; s.Gust = 12;
        s.Code = wet ? 61 : 2; s.Text = wet ? "小雨" : "多云";
        s.Cat = wet ? 5 : 1; s.Wet = wet;
        s.Next = new double[] { wet ? 0.6 : 0, 0, 0, 0, 0, 0, 0, 0 };
        return s;
    }

    static Config Cfg(params Rule[] rules)
    {
        Config c = new Config();
        c.City = new City();
        c.City.Name = "测试市";
        c.Quiet.Enabled = false;
        c.Rules = new List<Rule>(rules);
        return c;
    }

    static Rule RuleOf(string type, int cd, string[] keys, double[] vals)
    {
        Rule r = new Rule();
        r.Name = RuleTypes.NameOf(type);
        r.Type = type;
        r.Template = RuleTypes.TemplateFor(type);
        r.CooldownMin = cd;
        if (keys != null) for (int i = 0; i < keys.Length; i++) r.P[keys[i]] = vals[i];
        return r;
    }

    static List<FireResult> Run(Config c, List<Snapshot> h, string timeLocal)
    {
        DateTime loc = T(timeLocal);
        return Engine.Process(h, c, loc, loc.ToUniversalTime());
    }

    static string Times(List<LogEntry> hist)
    {
        List<string> l = new List<string>();
        foreach (LogEntry e in hist) l.Add(e.Time.ToString("dd HH:mm") + ":" + e.Outcome);
        return string.Join(" | ", l.ToArray());
    }

    public static int Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Console.WriteLine("== Json ==");
        TestJson();
        Console.WriteLine("== rain_soon ==");
        TestRainSoon();
        Console.WriteLine("== rain_start / rain_stop ==");
        TestRainEdges();
        Console.WriteLine("== temp_rise / temp_fall ==");
        TestTempDelta();
        Console.WriteLine("== temp_above / temp_below ==");
        TestTempCross();
        Console.WriteLine("== wind ==");
        TestWind();
        Console.WriteLine("== aqi ==");
        TestAqi();
        Console.WriteLine("== weather_change ==");
        TestWeatherChange();
        Console.WriteLine("== cooldown ==");
        TestCooldown();
        Console.WriteLine("== quiet hours ==");
        TestQuiet();
        Console.WriteLine("== active window ==");
        TestWindow();
        Console.WriteLine("== maxPerDay ==");
        TestMaxPerDay();
        Console.WriteLine("== daily ==");
        TestDaily();
        Console.WriteLine("== placeholders ==");
        TestPlaceholders();
        Console.WriteLine("== sources ==");
        TestSources();
        Console.WriteLine("== config store ==");
        TestStore();
        Console.WriteLine();
        Console.WriteLine("PASS=" + pass + "  FAIL=" + fail);
        return fail == 0 ? 0 : 1;
    }

    static void TestJson()
    {
        string src = "{\"a\":1,\"b\":[true,false,null,\"x\\\"y\\n中\"],\"c\":{\"d\":-2.5e2}}";
        object o = Json.Parse(src);
        Dictionary<string, object> d = Json.Obj(o);
        Check(d != null && (double)d["a"] == 1, "解析对象与数值");
        List<object> b = Json.Arr(d["b"]);
        Check(b.Count == 4 && (bool)b[0] && !(bool)b[1] && b[2] == null && (string)b[3] == "x\"y\n中", "解析数组/转义/unicode");
        Check((double)Json.Obj(d["c"])["d"] == -250, "解析科学计数法");
        string back = Json.Stringify(o);
        Dictionary<string, object> d2 = Json.Obj(Json.Parse(back));
        Check((string)Json.Arr(d2["b"])[3] == "x\"y\n中" && (double)Json.Obj(d2["c"])["d"] == -250, "序列化往返");
    }

    static void TestRainSoon()
    {
        Rule r = RuleOf("rain_soon", 90, new string[] { "minutes", "threshold" }, new double[] { 60, 0.1 });
        Config c = Cfg(r);
        List<Snapshot> h = new List<Snapshot>();
        Snapshot s0 = Snap("2026-01-05 08:00", 10, false);
        Snapshot s1 = Snap("2026-01-05 08:10", 10, false);
        s1.Next = new double[] { 0, 0, 0, 0.3, 0, 0, 0, 0 };
        h.Add(s0); h.Add(s1);
        List<FireResult> f = Run(c, h, "2026-01-05 08:10");
        Check(f.Count == 1 && f[0].Outcome == "sent", "未来 45 分钟有雨 → 触发");
        Check(f.Count == 1 && f[0].Message.Contains("45 分钟"), "文案里的剩余分钟正确: " + (f.Count > 0 ? f[0].Message : ""));

        // 降水落在 60 分钟之外（第 5 个未来块 = 75 分钟后）
        r = RuleOf("rain_soon", 90, new string[] { "minutes", "threshold" }, new double[] { 60, 0.1 });
        c = Cfg(r);
        h = new List<Snapshot>();
        s0 = Snap("2026-01-05 08:00", 10, false);
        s1 = Snap("2026-01-05 08:10", 10, false);
        s1.Next = new double[] { 0, 0, 0, 0, 0, 0.5, 0, 0 };
        h.Add(s0); h.Add(s1);
        f = Run(c, h, "2026-01-05 08:10");
        Check(f.Count == 0, "75 分钟后的雨不在 60 分钟窗口内");
        r.P["minutes"] = 90;
        f = Run(c, h, "2026-01-05 08:10");
        Check(f.Count == 1 && f[0].Message.Contains("75 分钟"), "窗口调到 90 分钟后触发且为 75 分钟");

        // 已经在降水 → 不触发（交给开始下雨）
        r = RuleOf("rain_soon", 90, new string[] { "minutes", "threshold" }, new double[] { 60, 0.1 });
        c = Cfg(r);
        h = new List<Snapshot>();
        h.Add(Snap("2026-01-05 08:00", 10, false));
        Snapshot wet = Snap("2026-01-05 08:10", 10, true);
        wet.Next = new double[] { 0.6, 0.5, 0.4, 0.3, 0, 0, 0, 0 };
        h.Add(wet);
        f = Run(c, h, "2026-01-05 08:10");
        Check(f.Count == 0, "正在下雨时不报“即将下雨”");

        // 低于阈值不触发
        r = RuleOf("rain_soon", 90, new string[] { "minutes", "threshold" }, new double[] { 60, 0.1 });
        c = Cfg(r);
        h = new List<Snapshot>();
        h.Add(Snap("2026-01-05 08:00", 10, false));
        s1 = Snap("2026-01-05 08:10", 10, false);
        s1.Next = new double[] { 0, 0.05, 0.08, 0, 0, 0, 0, 0 };
        h.Add(s1);
        f = Run(c, h, "2026-01-05 08:10");
        Check(f.Count == 0, "降水低于阈值不触发");
    }

    static void TestRainEdges()
    {
        Rule rs = RuleOf("rain_start", 30, null, null);
        Rule rp = RuleOf("rain_stop", 30, null, null);
        Config c = Cfg(rs, rp);
        List<Snapshot> h = new List<Snapshot>();
        h.Add(Snap("2026-01-05 09:00", 12, false));
        h.Add(Snap("2026-01-05 09:10", 11, true));
        List<FireResult> f = Run(c, h, "2026-01-05 09:10");
        Check(f.Count == 1 && f[0].Rule.Type == "rain_start" && f[0].Message.Contains("已经开始下雨"), "干→湿：开始下雨");

        h.Add(Snap("2026-01-05 09:20", 11, true));
        f = Run(c, h, "2026-01-05 09:20");
        Check(f.Count == 0, "持续下雨不重复报“开始下雨”");

        h.Add(Snap("2026-01-05 09:30", 11.5, false));
        f = Run(c, h, "2026-01-05 09:30");
        Check(f.Count == 1 && f[0].Rule.Type == "rain_stop" && f[0].Message.Contains("雨停了"), "湿→干：停止下雨");

        // 只有一条采样时不做状态跳变判断
        c = Cfg(RuleOf("rain_start", 30, null, null));
        h = new List<Snapshot>();
        h.Add(Snap("2026-01-05 09:00", 12, true));
        f = Run(c, h, "2026-01-05 09:00");
        Check(f.Count == 0, "首条采样不触发状态跳变");
    }

    static void TestTempDelta()
    {
        Rule fall = RuleOf("temp_fall", 120, new string[] { "windowMin", "value" }, new double[] { 30, 5 });
        Config c = Cfg(fall);
        List<Snapshot> h = new List<Snapshot>();
        h.Add(Snap("2026-01-05 08:00", 20, false));
        h.Add(Snap("2026-01-05 08:10", 19, false));
        h.Add(Snap("2026-01-05 08:20", 18, false));
        h.Add(Snap("2026-01-05 08:30", 14.5, false));
        List<FireResult> f = Run(c, h, "2026-01-05 08:30");
        Check(f.Count == 1 && f[0].Outcome == "sent", "30 分钟降 5.5℃ → 触发");
        Check(f.Count == 1 && f[0].Message.Contains("-5.5") && f[0].Message.Contains("14.5"), "文案含 -5.5 与 14.5: " + (f.Count > 0 ? f[0].Message : ""));

        fall = RuleOf("temp_fall", 0, new string[] { "windowMin", "value" }, new double[] { 30, 5 });
        c = Cfg(fall);
        h = new List<Snapshot>();
        h.Add(Snap("2026-01-05 08:00", 20, false));
        h.Add(Snap("2026-01-05 08:10", 19, false));
        h.Add(Snap("2026-01-05 08:20", 18, false));
        h.Add(Snap("2026-01-05 08:30", 15.2, false));
        f = Run(c, h, "2026-01-05 08:30");
        Check(f.Count == 0, "30 分钟降 4.8℃ 未达 5℃ 不触发");

        // 历史不足 30 分钟
        fall = RuleOf("temp_fall", 0, new string[] { "windowMin", "value" }, new double[] { 30, 5 });
        c = Cfg(fall);
        h = new List<Snapshot>();
        h.Add(Snap("2026-01-05 08:15", 20, false));
        h.Add(Snap("2026-01-05 08:25", 12, false));
        f = Run(c, h, "2026-01-05 08:25");
        Check(f.Count == 0, "历史不足一个窗口时不误报");

        Rule rise = RuleOf("temp_rise", 0, new string[] { "windowMin", "value" }, new double[] { 30, 3 });
        c = Cfg(rise);
        h = new List<Snapshot>();
        h.Add(Snap("2026-01-05 08:00", 5, false));
        h.Add(Snap("2026-01-05 08:30", 8.5, false));
        f = Run(c, h, "2026-01-05 08:30");
        Check(f.Count == 1 && f[0].Message.Contains("+3.5"), "30 分钟升 3.5℃ → 触发，幅度带正号");
    }

    static void TestTempCross()
    {
        Rule above = RuleOf("temp_above", 0, new string[] { "value" }, new double[] { 35 });
        Config c = Cfg(above);
        List<Snapshot> h = new List<Snapshot>();
        h.Add(Snap("2026-01-05 12:00", 34, false));
        h.Add(Snap("2026-01-05 12:10", 36, false));
        List<FireResult> f = Run(c, h, "2026-01-05 12:10");
        Check(f.Count == 1, "气温上穿 35℃ 触发一次");
        h.Add(Snap("2026-01-05 12:20", 37, false));
        f = Run(c, h, "2026-01-05 12:20");
        Check(f.Count == 0, "持续高于阈值不重复触发");
        h.Add(Snap("2026-01-05 12:30", 34, false));
        Run(c, h, "2026-01-05 12:30");
        h.Add(Snap("2026-01-05 12:40", 35.2, false));
        f = Run(c, h, "2026-01-05 12:40");
        Check(f.Count == 1, "回落后再次上穿会重新触发");

        Rule below = RuleOf("temp_below", 0, new string[] { "value" }, new double[] { 0 });
        c = Cfg(below);
        h = new List<Snapshot>();
        h.Add(Snap("2026-01-05 20:00", 1.2, false));
        h.Add(Snap("2026-01-05 20:10", -0.5, false));
        f = Run(c, h, "2026-01-05 20:10");
        Check(f.Count == 1 && f[0].Message.Contains("-0.5"), "气温下穿 0℃ 触发");
    }

    static void TestWind()
    {
        Rule wa = RuleOf("wind_above", 0, new string[] { "value" }, new double[] { 40 });
        Config c = Cfg(wa);
        List<Snapshot> h = new List<Snapshot>();
        Snapshot a = Snap("2026-01-05 10:00", 15, false); a.Wind = 30;
        Snapshot b = Snap("2026-01-05 10:10", 15, false); b.Wind = 45;
        h.Add(a); h.Add(b);
        List<FireResult> f = Run(c, h, "2026-01-05 10:10");
        Check(f.Count == 1 && f[0].Message.Contains("45"), "风速上穿 40 km/h 触发");
        Snapshot d = Snap("2026-01-05 10:20", 15, false); d.Wind = 46;
        h.Add(d);
        f = Run(c, h, "2026-01-05 10:20");
        Check(f.Count == 0, "风速持续超阈值不重复触发");

        Rule wr = RuleOf("wind_rise", 0, new string[] { "windowMin", "value" }, new double[] { 30, 15 });
        c = Cfg(wr);
        h = new List<Snapshot>();
        a = Snap("2026-01-05 10:00", 15, false); a.Wind = 10;
        b = Snap("2026-01-05 10:30", 15, false); b.Wind = 27;
        h.Add(a); h.Add(b);
        f = Run(c, h, "2026-01-05 10:30");
        Check(f.Count == 1 && f[0].Message.Contains("+17"), "30 分钟风速增大 17 km/h 触发");
    }

    static void TestAqi()
    {
        Rule ra = RuleOf("aqi_above", 0, new string[] { "value" }, new double[] { 150 });
        Config c = Cfg(ra);
        List<Snapshot> h = new List<Snapshot>();
        Snapshot a = Snap("2026-01-05 10:00", 15, false); a.Aqi = 120; a.Pm25 = 60; a.Pm10 = 90;
        Snapshot b = Snap("2026-01-05 10:30", 15, false); b.Aqi = 162; b.Pm25 = 92; b.Pm10 = 130;
        h.Add(a); h.Add(b);
        List<FireResult> f = Run(c, h, "2026-01-05 10:30");
        Check(f.Count == 1 && f[0].Message.Contains("162") && f[0].Message.Contains("92"), "AQI 上穿 150 触发，文案带 AQI 与 PM2.5");

        Snapshot d = Snap("2026-01-05 11:00", 15, false); d.Aqi = 170; d.Pm25 = 100; d.Pm10 = 140;
        h.Add(d);
        f = Run(c, h, "2026-01-05 11:00");
        Check(f.Count == 0, "AQI 持续超标不重复触发");

        Rule rr = RuleOf("aqi_rise", 0, new string[] { "windowMin", "value" }, new double[] { 60, 50 });
        c = Cfg(rr);
        h = new List<Snapshot>();
        a = Snap("2026-01-05 09:00", 15, false); a.Aqi = 60; a.Pm25 = 30;
        b = Snap("2026-01-05 10:00", 15, false); b.Aqi = 130; b.Pm25 = 80;
        h.Add(a); h.Add(b);
        f = Run(c, h, "2026-01-05 10:00");
        Check(f.Count == 1 && f[0].Message.Contains("+70"), "1 小时内 AQI 上升 70 触发");
    }

    static void TestWeatherChange()
    {
        Rule any = RuleOf("weather_change", 0, new string[] { "target" }, new double[] { -1 });
        Config c = Cfg(any);
        List<Snapshot> h = new List<Snapshot>();
        h.Add(Snap("2026-01-05 10:00", 15, false)); // 多云 cat=1
        Snapshot b = Snap("2026-01-05 10:10", 14, true); b.Cat = 5; b.Text = "小雨"; b.Wet = false; // 纯天气类型变化
        h.Add(b);
        List<FireResult> f = Run(c, h, "2026-01-05 10:10");
        Check(f.Count == 1 && f[0].Message.Contains("多云") && f[0].Message.Contains("小雨"), "天气由多云转小雨触发: " + (f.Count > 0 ? f[0].Message : ""));

        Rule toSnow = RuleOf("weather_change", 0, new string[] { "target" }, new double[] { 6 });
        c = Cfg(toSnow);
        h = new List<Snapshot>();
        h.Add(Snap("2026-01-05 10:00", 15, false));
        b = Snap("2026-01-05 10:10", 14, false); b.Cat = 5; b.Text = "小雨";
        h.Add(b);
        f = Run(c, h, "2026-01-05 10:10");
        Check(f.Count == 0, "目标为“雪”但实际转为“雨”不触发");

        Rule toRain = RuleOf("weather_change", 0, new string[] { "target" }, new double[] { 5 });
        c = Cfg(toRain);
        f = Run(c, h, "2026-01-05 10:10");
        Check(f.Count == 1, "目标为“雨”且确实转为雨 → 触发");
    }

    static void TestCooldown()
    {
        Rule r = RuleOf("rain_soon", 30, new string[] { "minutes", "threshold" }, new double[] { 60, 0.1 });
        Config c = Cfg(r);
        List<Snapshot> h = new List<Snapshot>();
        Snapshot a = Snap("2026-01-05 08:00", 10, false);
        Snapshot b = Snap("2026-01-05 08:10", 10, false); b.Next = new double[] { 0, 0, 0.3, 0.4, 0, 0, 0, 0 };
        h.Add(a); h.Add(b);
        List<FireResult> f = Run(c, h, "2026-01-05 08:10");
        Check(f.Count == 1, "08:10 首次提醒");

        Snapshot x = Snap("2026-01-05 08:20", 10, false); x.Next = new double[] { 0, 0, 0.3, 0.4, 0, 0, 0, 0 };
        h.Add(x);
        f = Run(c, h, "2026-01-05 08:20");
        Check(f.Count == 0 && c.History.Count == 1, "冷却期内（10 分钟）不重复提醒、不写日志");

        x = Snap("2026-01-05 08:40", 10, false); x.Next = new double[] { 0, 0, 0.3, 0.4, 0, 0, 0, 0 };
        h.Add(x);
        f = Run(c, h, "2026-01-05 08:40");
        Check(f.Count == 1 && c.History.Count == 2, "冷却 30 分钟后再次提醒");
    }

    static void TestQuiet()
    {
        QuietCfg q = new QuietCfg();
        q.Enabled = true; q.Start = "23:00"; q.End = "07:00";
        Check(Engine.InQuiet(q, T("2026-01-05 23:00")), "23:00 进入免打扰");
        Check(Engine.InQuiet(q, T("2026-01-05 03:15")), "03:15 处于免打扰");
        Check(!Engine.InQuiet(q, T("2026-01-05 07:00")), "07:00 结束免打扰");
        Check(!Engine.InQuiet(q, T("2026-01-05 22:59")), "22:59 不在免打扰");
        q.Start = "12:00"; q.End = "14:00";
        Check(Engine.InQuiet(q, T("2026-01-05 13:00")) && !Engine.InQuiet(q, T("2026-01-05 14:00")), "同日时段免打扰");
        q.Start = "8:00"; q.End = "8:00";
        Check(!Engine.InQuiet(q, T("2026-01-05 08:00")), "起止相同视为关闭");

        Rule r = RuleOf("temp_fall", 0, new string[] { "windowMin", "value" }, new double[] { 30, 5 });
        Config c = Cfg(r);
        c.Quiet.Enabled = true; c.Quiet.Start = "23:00"; c.Quiet.End = "07:00";
        List<Snapshot> h = new List<Snapshot>();
        h.Add(Snap("2026-01-05 23:10", 15, false));
        h.Add(Snap("2026-01-05 23:40", 9, false));
        List<FireResult> f = Run(c, h, "2026-01-05 23:40");
        Check(f.Count == 1 && f[0].Outcome == "quiet" && c.History.Count == 1 && c.History[0].Outcome == "quiet", "免打扰期间触发 → 记为 quiet，不弹通知");

        r = RuleOf("temp_fall", 0, new string[] { "windowMin", "value" }, new double[] { 30, 5 });
        r.Urgent = true;
        c = Cfg(r);
        c.Quiet.Enabled = true; c.Quiet.Start = "23:00"; c.Quiet.End = "07:00";
        h = new List<Snapshot>();
        h.Add(Snap("2026-01-05 23:10", 15, false));
        h.Add(Snap("2026-01-05 23:40", 9, false));
        f = Run(c, h, "2026-01-05 23:40");
        Check(f.Count == 1 && f[0].Outcome == "sent", "紧急规则无视免打扰");
    }

    static void TestWindow()
    {
        Rule r = RuleOf("rain_soon", 0, new string[] { "minutes", "threshold" }, new double[] { 60, 0.1 });
        r.AllDay = false; r.Start = "07:00"; r.End = "09:00"; r.WeekMask = 31; // 周一至周五

        Config c = Cfg(r);
        List<Snapshot> h = new List<Snapshot>();
        h.Add(Snap("2026-01-05 08:00", 10, false));
        Snapshot b = Snap("2026-01-05 08:10", 10, false); b.Next = new double[] { 0, 0, 0.3, 0, 0, 0, 0, 0 };
        h.Add(b);
        List<FireResult> f = Run(c, h, "2026-01-05 08:10"); // 周一 08:10
        Check(T("2026-01-05 08:10").DayOfWeek == DayOfWeek.Monday, "基准日是周一");
        Check(f.Count == 1, "周一 08:10 在 07:00–09:00 内 → 触发");

        // 周六同一时刻：不在生效窗口
        r = RuleOf("rain_soon", 0, new string[] { "minutes", "threshold" }, new double[] { 60, 0.1 });
        r.AllDay = false; r.Start = "07:00"; r.End = "09:00"; r.WeekMask = 31;
        c = Cfg(r);
        h = new List<Snapshot>();
        h.Add(Snap("2026-01-03 08:00", 10, false));
        b = Snap("2026-01-03 08:10", 10, false); b.Next = new double[] { 0, 0, 0.3, 0, 0, 0, 0, 0 };
        h.Add(b);
        f = Run(c, h, "2026-01-03 08:10");
        Check(T("2026-01-03 08:10").DayOfWeek == DayOfWeek.Saturday, "基准日是周六");
        Check(f.Count == 0 && c.History.Count == 0, "周六不在工作日窗口 → 不触发也不记录");

        // 边界 09:00 结束（左闭右开）
        r = RuleOf("rain_soon", 0, new string[] { "minutes", "threshold" }, new double[] { 60, 0.1 });
        r.AllDay = false; r.Start = "07:00"; r.End = "09:00"; r.WeekMask = 127;
        Check(Engine.InActiveWindow(r, T("2026-01-05 07:00")), "窗口起点含");
        Check(!Engine.InActiveWindow(r, T("2026-01-05 09:00")), "窗口终点不含");
        Check(!Engine.InActiveWindow(r, T("2026-01-05 06:59")), "窗口外不含");

        // 跨零点：周五 22:00–06:00，周六 01:00 应算周五的班次
        r = RuleOf("temp_fall", 0, new string[] { "windowMin", "value" }, new double[] { 30, 5 });
        r.AllDay = false; r.Start = "22:00"; r.End = "06:00"; r.WeekMask = 1 << 4; // 仅周五
        Check(Engine.InActiveWindow(r, T("2026-01-03 01:00")), "周六 01:00 属于周五 22:00 开始的跨零点窗口");
        Check(!Engine.InActiveWindow(r, T("2026-01-03 23:00")), "周六 23:00 不属于周五窗口");
        Check(Engine.InActiveWindow(r, T("2026-01-02 23:00")), "周五 23:00 属于周五窗口");
    }

    static void TestMaxPerDay()
    {
        Rule r = RuleOf("rain_soon", 0, new string[] { "minutes", "threshold" }, new double[] { 60, 0.1 });
        r.MaxPerDay = 2;
        Config c = Cfg(r);
        List<Snapshot> h = new List<Snapshot>();
        h.Add(Snap("2026-01-05 08:00", 10, false));
        int sent = 0, log0;
        for (int i = 1; i <= 4; i++)
        {
            Snapshot s = Snap("2026-01-05 08:" + (i * 10).ToString("00"), 10, false);
            s.Next = new double[] { 0, 0, 0.3, 0.4, 0, 0, 0, 0 };
            h.Add(s);
            List<FireResult> f = Run(c, h, "2026-01-05 08:" + (i * 10).ToString("00"));
            if (f.Count == 1) sent++;
        }
        Check(sent == 2, "每日上限 2 次：4 次命中只提醒 2 次");
        log0 = c.History.Count;
        Check(log0 == 2, "超限的触发不写入日志");

        // 次日计数重置
        r.FiredDate = "2026-01-04"; r.FiredCount = 2;
        List<FireResult> f2 = Run(c, h, "2026-01-05 08:45");
        // 08:45 在当天（01-05），FiredDate=01-04 不等于 today → 计数按 0 计，允许提醒
        Check(f2.Count == 1, "日期变更后每日计数重置");
    }

    static void TestDaily()
    {
        Rule r = RuleOf("daily", 0, new string[] { "hour", "minute" }, new double[] { 7, 30 });
        Config c = Cfg(r);
        List<Snapshot> h = new List<Snapshot>();
        h.Add(Snap("2026-01-05 07:20", 8, false));
        Check(Run(c, h, "2026-01-05 07:29").Count == 0, "07:29 未到播报时间");
        List<FireResult> f = Run(c, h, "2026-01-05 07:30");
        Check(f.Count == 1 && f[0].Message.Contains("天气播报"), "07:30 触发每日播报");
        Check(Run(c, h, "2026-01-05 07:40").Count == 0, "同一天 07:40 不重复播报");

        // 次日
        List<Snapshot> h2 = new List<Snapshot>();
        h2.Add(Snap("2026-01-06 07:31", 8, false));
        c.Rules[0].LastFired = T("2026-01-05 07:30").ToUniversalTime();
        f = Run(c, h2, "2026-01-06 07:31");
        Check(f.Count == 1, "次日 07:31 再次播报");

        // 超过 30 分钟宽限
        Rule r3 = RuleOf("daily", 0, new string[] { "hour", "minute" }, new double[] { 7, 30 });
        Config c3 = Cfg(r3);
        List<Snapshot> h3 = new List<Snapshot>();
        h3.Add(Snap("2026-01-05 08:05", 8, false));
        Check(Run(c3, h3, "2026-01-05 08:05").Count == 0, "超过 30 分钟宽限不再补发播报");
    }

    static void TestPlaceholders()
    {
        Rule r = RuleOf("temp_fall", 0, new string[] { "windowMin", "value" }, new double[] { 30, 5 });
        r.Template = "{城市}|{温度}|{体感}|{湿度}|{风速}|{阵风}|{降水}|{未来降水}|{AQI}|{PM25}|{原天气}|{天气}|{幅度}|{窗口}|{时间}|{分钟}";
        Config c = Cfg(r);
        List<Snapshot> h = new List<Snapshot>();
        Snapshot a = Snap("2026-01-05 08:00", 20, false); a.Next = new double[] { 0, 0.2, 0.3, 0, 0, 0, 0, 0 }; a.Aqi = 88; a.Pm25 = 40;
        Snapshot b = Snap("2026-01-05 08:30", 14, false); b.Next = new double[] { 0, 0.2, 0.3, 0, 0, 0, 0, 0 }; b.Aqi = 88; b.Pm25 = 40;
        h.Add(a); h.Add(b);
        List<FireResult> f = Run(c, h, "2026-01-05 08:30");
        string expect = "测试市|14|14|50|8|12|0|0.5|88|40|多云|多云|-6|30|08:30|0";
        Check(f.Count == 1 && f[0].Message == expect, "占位符全部替换正确: " + (f.Count > 0 ? f[0].Message : ""));
    }

    static void TestSources()
    {
        Check(WeatherSources.Normalize(null) == "auto" && WeatherSources.Normalize("") == "auto", "空来源回退 auto");
        Check(WeatherSources.Normalize("not_a_source") == "auto", "未知来源回退 auto");
        Check(WeatherSources.Get("cma_grapes_global").Model == "cma_grapes_global", "中国气象局来源映射到模型参数");
        Check(WeatherSources.Get("auto").Model == "", "auto 不传模型参数（与旧版请求一致）");
        bool idxOk = true;
        for (int i = 0; i < WeatherSources.All.Length; i++)
            if (WeatherSources.IndexOf(WeatherSources.All[i].Key) != i || WeatherSources.KeyAt(i) != WeatherSources.All[i].Key) idxOk = false;
        Check(idxOk, "来源列表与下拉索引往返");
    }

    static void TestStore()
    {
        string dir = Path.Combine(Path.GetTempPath(), "wa_test_" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(dir, "config.json");
        Config c = Defaults.CreateConfig();
        Check(c.Rules.Count == 7, "默认配置含 7 条规则");
        Check(c.Source == "auto", "默认信息来源为 auto");
        c.Source = "ecmwf_ifs025";
        c.City.Name = "上海"; c.City.Lat = 31.2304; c.City.Lon = 121.4737;
        c.PollMinutes = 5; c.PopupSeconds = 12; c.Sound = false; c.NotifyMode = "popup";
        c.Quiet.Start = "22:30"; c.Quiet.End = "06:45";
        Rule r = c.Rules[0];
        r.AllDay = false; r.Start = "07:00"; r.End = "21:00"; r.WeekMask = 62; r.MaxPerDay = 5; r.Urgent = true;
        r.NotifyMode = "popup"; r.Template = "自定义 {城市} {温度}";
        r.LastFired = new DateTime(2026, 1, 5, 1, 2, 3, DateTimeKind.Utc);
        r.FiredDate = "2026-01-05"; r.FiredCount = 2;
        c.History.Add(new LogEntry { Time = new DateTime(2026, 1, 5, 9, 0, 0), Rule = "即将下雨", Message = "带伞\n换行", Outcome = "sent" });
        ConfigStore.Save(path, c);
        Config d = ConfigStore.Load(path);
        Check(d.City.Name == "上海" && d.City.Lat == 31.2304 && d.PollMinutes == 5 && d.PopupSeconds == 12 && !d.Sound && d.NotifyMode == "popup", "基础设置往返");
        Check(d.Source == "ecmwf_ifs025", "信息来源往返");
        Check(d.Quiet.Start == "22:30" && d.Quiet.End == "06:45", "免打扰往返");
        Rule dr = d.Rules[0];
        Check(d.Rules.Count == 7 && dr.Type == "rain_soon" && dr.P["minutes"] == 60 && dr.P["threshold"] == 0.1, "规则参数往返");
        Check(!dr.AllDay && dr.Start == "07:00" && dr.End == "21:00" && dr.WeekMask == 62 && dr.MaxPerDay == 5 && dr.Urgent && dr.NotifyMode == "popup", "规则开关/时段往返");
        Check(dr.Template == "自定义 {城市} {温度}" && dr.FiredDate == "2026-01-05" && dr.FiredCount == 2, "模板与计数往返");
        Check(dr.LastFired.HasValue && dr.LastFired.Value == new DateTime(2026, 1, 5, 1, 2, 3, DateTimeKind.Utc), "LastFired(UTC) 往返");
        Check(d.History.Count == 1 && d.History[0].Message == "带伞\n换行" && d.History[0].Outcome == "sent" && d.History[0].Time == new DateTime(2026, 1, 5, 9, 0, 0), "历史记录往返");
        File.Delete(path); Directory.Delete(dir, true);
    }
}
