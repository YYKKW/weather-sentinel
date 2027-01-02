using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace WeatherAlert
{
    // ============ 数据模型 ============

    public class City
    {
        public string Name = "北京";
        public double Lat = 39.9042;
        public double Lon = 116.4074;
        public string Display = ""; // 仅搜索结果展示用：名称 · 省份 · 国家
    }

    public class QuietCfg
    {
        public bool Enabled = true;
        public string Start = "23:00";
        public string End = "07:00";
    }

    public class LogEntry
    {
        public DateTime Time;   // 本地时间
        public string Rule = "";
        public string Message = "";
        public string Outcome = ""; // sent / quiet / limit
    }

    public class Rule
    {
        public string Id = Guid.NewGuid().ToString("N");
        public string Name = "";
        public bool Enabled = true;
        public string Type = "rain_soon";
        public Dictionary<string, double> P = new Dictionary<string, double>();
        public string Template = "";
        public int CooldownMin = 30;
        public int MaxPerDay = 0;
        public bool Urgent = false;
        public bool AllDay = true;
        public string Start = "00:00";
        public string End = "23:59";
        public int WeekMask = 127; // bit0=周一 ... bit6=周日
        public string NotifyMode = "default"; // default / balloon / popup
        public DateTime? LastFired = null;   // UTC
        public string FiredDate = "";        // 本地日期 yyyy-MM-dd
        public int FiredCount = 0;

        public double Get(string key, double def)
        {
            double v;
            return P.TryGetValue(key, out v) ? v : def;
        }
    }

    /// <summary>可选的天气预报信息来源（均为 Open-Meteo 平台下的预报模型）。</summary>
    public class SourceDef
    {
        public string Key;    // 配置中保存的标识
        public string Name;   // 设置页下拉显示名
        public string Model;  // Open-Meteo models 参数；空 = 不传，使用平台默认最佳匹配
        public SourceDef(string key, string name, string model) { Key = key; Name = name; Model = model; }
    }

    public static class WeatherSources
    {
        public const string Auto = "auto";

        public static readonly SourceDef[] All = new SourceDef[] {
            new SourceDef(Auto, "自动（Open-Meteo 最佳匹配）", ""),
            new SourceDef("cma_grapes_global", "中国气象局 GRAPES 全球", "cma_grapes_global"),
            new SourceDef("ecmwf_ifs025", "欧洲中期天气预报中心 IFS", "ecmwf_ifs025"),
            new SourceDef("gfs_global", "美国 NOAA GFS 全球", "gfs_global"),
            new SourceDef("icon_global", "德国气象局 DWD ICON 全球", "icon_global")
        };

        /// <summary>空值或未知来源回退到 auto，保证旧配置与手改配置安全。</summary>
        public static string Normalize(string key)
        {
            if (!string.IsNullOrEmpty(key))
                for (int i = 0; i < All.Length; i++)
                    if (string.Equals(All[i].Key, key, StringComparison.OrdinalIgnoreCase)) return All[i].Key;
            return Auto;
        }

        public static SourceDef Get(string key)
        {
            string k = Normalize(key);
            for (int i = 0; i < All.Length; i++) if (All[i].Key == k) return All[i];
            return All[0];
        }

        public static int IndexOf(string key)
        {
            string k = Normalize(key);
            for (int i = 0; i < All.Length; i++) if (All[i].Key == k) return i;
            return 0;
        }

        public static string KeyAt(int index)
        {
            if (index < 0 || index >= All.Length) return Auto;
            return All[index].Key;
        }
    }

    public class Config
    {
        public City City = new City();
        public int PollMinutes = 10;
        public string Source = WeatherSources.Auto; // 天气预报信息来源（Open-Meteo 模型）
        public bool AqiEnabled = true;
        public int AqiEveryMinutes = 30;
        public string NotifyMode = "balloon"; // balloon / popup
        public bool Sound = true;
        public int PopupSeconds = 8;
        public QuietCfg Quiet = new QuietCfg();
        public List<Rule> Rules = new List<Rule>();
        public List<LogEntry> History = new List<LogEntry>();
    }

    /// <summary>一次天气采样。</summary>
    public class Snapshot
    {
        public DateTime Time;       // 本地抓取时间
        public double Temp;
        public double Feels;
        public double Humidity;
        public double Precip;       // 当前降水 mm
        public double Wind;         // km/h
        public double Gust;         // km/h
        public int Code;            // WMO 天气码
        public string Text = "";    // 中文天气描述
        public double[] Next = new double[0]; // minutely_15 降水（第 0 项为当前 15 分钟块，第 1 项起为未来）
        public double? Pm25, Pm10, Aqi;
        public bool Wet;            // 是否正在降水
        public int Cat;             // 天气大类

        public double MaxNext(int fromIndex, int count)
        {
            double m = 0;
            if (Next == null) return 0;
            int end = Math.Min(Next.Length, fromIndex + count);
            for (int i = Math.Max(0, fromIndex); i < end; i++) if (Next[i] > m) m = Next[i];
            return m;
        }

        public double SumNext(int fromIndex, int count)
        {
            double s = 0;
            if (Next == null) return 0;
            int end = Math.Min(Next.Length, fromIndex + count);
            for (int i = Math.Max(0, fromIndex); i < end; i++) s += Next[i];
            return s;
        }
    }

    // ============ 规则类型元数据 ============

    public class ParamSpec
    {
        public string Key, Label, Unit;
        public double Min, Max, Step, Def;
        public int Dec;
        public ParamSpec(string key, string label, string unit, double min, double max, double def, int dec, double step)
        {
            Key = key; Label = label; Unit = unit; Min = min; Max = max; Def = def; Dec = dec; Step = step;
        }
    }

    public static class RuleTypes
    {
        public static readonly string[] Keys = {
            "rain_soon", "rain_start", "rain_stop", "temp_rise", "temp_fall", "temp_above", "temp_below",
            "wind_above", "wind_rise", "aqi_above", "aqi_rise", "weather_change", "daily"
        };

        public static readonly string[] Names = {
            "即将下雨（未来降水）", "开始下雨 / 下雪", "停止下雨 / 下雪", "气温短时上升", "气温短时下降",
            "气温达到上限", "气温降至下限", "风力达到阈值", "风力短时增强", "空气质量达到阈值（AQI）",
            "空气质量明显变差", "天气现象转变", "每日定时播报"
        };

        public static readonly string[] CatNames = { "晴", "多云", "阴", "雾", "毛毛雨", "雨", "雪", "雷暴" };

        public static int IndexOf(string type)
        {
            for (int i = 0; i < Keys.Length; i++) if (Keys[i] == type) return i;
            return 0;
        }

        public static string NameOf(string type)
        {
            int i = IndexOf(type);
            return Names[i];
        }

        public static string TemplateFor(string type)
        {
            switch (type)
            {
                case "rain_soon": return "{城市}：预计 {分钟} 分钟内开始下雨（{天气}，{温度}℃），记得带伞。";
                case "rain_start": return "{城市}：已经开始下雨了（{天气}，{温度}℃），注意路面湿滑。";
                case "rain_stop": return "{城市}：雨停了（{天气}，{温度}℃）。";
                case "temp_rise": return "{城市}：气温短时上升 {幅度}℃（窗口 {窗口} 分钟），当前 {温度}℃。";
                case "temp_fall": return "{城市}：气温短时下降 {幅度}℃，当前 {温度}℃。";
                case "temp_above": return "{城市}：气温已达 {温度}℃，体感 {体感}℃。";
                case "temp_below": return "{城市}：气温已降至 {温度}℃，体感 {体感}℃。";
                case "wind_above": return "{城市}：风力加大，当前风速 {风速} km/h（{天气}，{温度}℃）。";
                case "wind_rise": return "{城市}：风速 {窗口} 分钟内增大 {幅度} km/h，当前 {风速} km/h。";
                case "aqi_above": return "{城市}：空气质量转差，AQI {AQI}（PM2.5 {PM25}），{温度}℃。";
                case "aqi_rise": return "{城市}：空气质量明显变差，AQI 上升 {幅度} 至 {AQI}。";
                case "weather_change": return "{城市}：天气由 {原天气} 转为 {天气}，当前 {温度}℃。";
                case "daily": return "{城市} 天气播报：{天气} {温度}℃（体感 {体感}℃），湿度 {湿度}%，风速 {风速} km/h，AQI {AQI}，未来两小时降水约 {未来降水} mm。";
            }
            return "{城市}：{天气}，{温度}℃。";
        }

        public static List<ParamSpec> Params(string type)
        {
            List<ParamSpec> l = new List<ParamSpec>();
            switch (type)
            {
                case "rain_soon":
                    l.Add(new ParamSpec("minutes", "未来时段", "分钟内", 15, 105, 60, 0, 15));
                    l.Add(new ParamSpec("threshold", "降水阈值", "mm/15分钟", 0.05, 5, 0.1, 2, 0.05));
                    break;
                case "temp_rise":
                case "temp_fall":
                    l.Add(new ParamSpec("windowMin", "时间窗口", "分钟", 10, 180, 30, 0, 10));
                    l.Add(new ParamSpec("value", "变化幅度", "℃", 0.5, 30, 5, 1, 0.5));
                    break;
                case "temp_above":
                    l.Add(new ParamSpec("value", "温度阈值", "℃", -40, 60, 35, 1, 1));
                    break;
                case "temp_below":
                    l.Add(new ParamSpec("value", "温度阈值", "℃", -40, 60, 0, 1, 1));
                    break;
                case "wind_above":
                    l.Add(new ParamSpec("value", "风速阈值", "km/h（3级≈12–19）", 5, 200, 40, 0, 1));
                    break;
                case "wind_rise":
                    l.Add(new ParamSpec("windowMin", "时间窗口", "分钟", 10, 180, 30, 0, 10));
                    l.Add(new ParamSpec("value", "增大幅度", "km/h", 3, 100, 15, 0, 1));
                    break;
                case "aqi_above":
                    l.Add(new ParamSpec("value", "AQI 阈值", "（100 轻度 / 150 中度）", 50, 500, 150, 0, 10));
                    break;
                case "aqi_rise":
                    l.Add(new ParamSpec("windowMin", "时间窗口", "分钟", 15, 180, 60, 0, 15));
                    l.Add(new ParamSpec("value", "上升幅度", "AQI", 10, 300, 50, 0, 10));
                    break;
                case "weather_change":
                    l.Add(new ParamSpec("target", "变为", "", -1, 7, -1, 0, 1));
                    break;
                case "daily":
                    l.Add(new ParamSpec("hour", "每天", "时", 0, 23, 7, 0, 1));
                    l.Add(new ParamSpec("minute", "分", "", 0, 59, 30, 0, 1));
                    break;
            }
            return l;
        }

        public static string Summary(Rule r)
        {
            switch (r.Type)
            {
                case "rain_soon":
                    return "未来 " + r.Get("minutes", 60).ToString("0") + " 分钟内降水 ≥ " + r.Get("threshold", 0.1).ToString("0.##") + " mm";
                case "rain_start": return "由无降水转为降水";
                case "rain_stop": return "由降水转为无降水";
                case "temp_rise":
                    return r.Get("windowMin", 30).ToString("0") + " 分钟内升温 ≥ " + r.Get("value", 5).ToString("0.#") + "℃";
                case "temp_fall":
                    return r.Get("windowMin", 30).ToString("0") + " 分钟内降温 ≥ " + r.Get("value", 5).ToString("0.#") + "℃";
                case "temp_above": return "气温上穿 " + r.Get("value", 35).ToString("0.#") + "℃";
                case "temp_below": return "气温下穿 " + r.Get("value", 0).ToString("0.#") + "℃";
                case "wind_above": return "风速上穿 " + r.Get("value", 40).ToString("0") + " km/h";
                case "wind_rise":
                    return r.Get("windowMin", 30).ToString("0") + " 分钟内风速增大 ≥ " + r.Get("value", 15).ToString("0") + " km/h";
                case "aqi_above": return "AQI 上穿 " + r.Get("value", 150).ToString("0");
                case "aqi_rise":
                    return r.Get("windowMin", 60).ToString("0") + " 分钟内 AQI 上升 ≥ " + r.Get("value", 50).ToString("0");
                case "weather_change":
                    int t = (int)Math.Round(r.Get("target", -1));
                    if (t < 0 || t >= CatNames.Length) return "天气类型发生变化";
                    return "天气转为「" + CatNames[t] + "」";
                case "daily":
                    return "每天 " + ((int)Math.Round(r.Get("hour", 7))).ToString("00") + ":" + ((int)Math.Round(r.Get("minute", 30))).ToString("00") + " 播报";
            }
            return r.Type;
        }
    }

    // ============ 默认配置 ============

    public static class Defaults
    {
        static Rule R(string name, string type, int cooldown, string[] keys, double[] vals)
        {
            Rule r = new Rule();
            r.Name = name;
            r.Type = type;
            r.Template = RuleTypes.TemplateFor(type);
            r.CooldownMin = cooldown;
            if (keys != null) for (int i = 0; i < keys.Length; i++) r.P[keys[i]] = vals[i];
            return r;
        }

        public static List<Rule> CreateRules()
        {
            List<Rule> l = new List<Rule>();
            // 首次运行时给出的一组常用规则，全部可在界面里改/删
            l.Add(R("即将下雨", "rain_soon", 90, new string[] { "minutes", "threshold" }, new double[] { 60, 0.1 }));
            l.Add(R("开始下雨", "rain_start", 30, null, null));
            l.Add(R("雨停了", "rain_stop", 30, null, null));
            l.Add(R("气温骤降", "temp_fall", 120, new string[] { "windowMin", "value" }, new double[] { 30, 5 }));
            l.Add(R("气温骤升", "temp_rise", 120, new string[] { "windowMin", "value" }, new double[] { 30, 5 }));
            l.Add(R("空气质量转差", "aqi_above", 180, new string[] { "value" }, new double[] { 150 }));
            Rule daily = R("每日天气播报", "daily", 0, new string[] { "hour", "minute" }, new double[] { 7, 30 });
            daily.Enabled = false;
            l.Add(daily);
            return l;
        }

        public static Config CreateConfig()
        {
            Config c = new Config();
            c.Rules = CreateRules();
            return c;
        }
    }

    // ============ 配置存取 ============

    public static class ConfigStore
    {
        public static Config Load(string path)
        {
            try
            {
                if (!File.Exists(path)) return Defaults.CreateConfig();
                string txt = File.ReadAllText(path, Encoding.UTF8);
                Dictionary<string, object> root = Json.Obj(Json.Parse(txt));
                if (root == null) return Defaults.CreateConfig();
                Config c = new Config();
                object o;
                if (root.TryGetValue("city", out o) && o != null)
                {
                    c.City.Name = Json.Str(o, "name", c.City.Name);
                    c.City.Lat = Json.Num(o, "lat", c.City.Lat);
                    c.City.Lon = Json.Num(o, "lon", c.City.Lon);
                }
                c.PollMinutes = (int)Json.Num(root, "pollMinutes", c.PollMinutes);
                c.Source = WeatherSources.Normalize(Json.Str(root, "source", c.Source));
                c.AqiEnabled = Json.Bool(root, "aqiEnabled", c.AqiEnabled);
                c.AqiEveryMinutes = (int)Json.Num(root, "aqiEveryMinutes", c.AqiEveryMinutes);
                c.NotifyMode = Json.Str(root, "notifyMode", c.NotifyMode);
                c.Sound = Json.Bool(root, "sound", c.Sound);
                c.PopupSeconds = (int)Json.Num(root, "popupSeconds", c.PopupSeconds);
                if (root.TryGetValue("quiet", out o) && o != null)
                {
                    c.Quiet.Enabled = Json.Bool(o, "enabled", c.Quiet.Enabled);
                    c.Quiet.Start = Json.Str(o, "start", c.Quiet.Start);
                    c.Quiet.End = Json.Str(o, "end", c.Quiet.End);
                }
                if (root.TryGetValue("rules", out o) && o != null)
                {
                    List<object> arr = Json.Arr(o);
                    if (arr != null)
                    {
                        foreach (object ro in arr)
                        {
                            Rule r = new Rule();
                            r.Id = Json.Str(ro, "id", r.Id);
                            r.Name = Json.Str(ro, "name", "");
                            r.Enabled = Json.Bool(ro, "enabled", true);
                            r.Type = Json.Str(ro, "type", "rain_soon");
                            r.Template = Json.Str(ro, "template", RuleTypes.TemplateFor(r.Type));
                            r.CooldownMin = (int)Json.Num(ro, "cooldownMin", 30);
                            r.MaxPerDay = (int)Json.Num(ro, "maxPerDay", 0);
                            r.Urgent = Json.Bool(ro, "urgent", false);
                            r.AllDay = Json.Bool(ro, "allDay", true);
                            r.Start = Json.Str(ro, "start", "00:00");
                            r.End = Json.Str(ro, "end", "23:59");
                            r.WeekMask = (int)Json.Num(ro, "weekMask", 127);
                            r.NotifyMode = Json.Str(ro, "notifyMode", "default");
                            r.FiredDate = Json.Str(ro, "firedDate", "");
                            r.FiredCount = (int)Json.Num(ro, "firedCount", 0);
                            string lf = Json.Str(ro, "lastFired", "");
                            DateTime lfDt;
                            if (!string.IsNullOrEmpty(lf) && DateTime.TryParse(lf, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out lfDt))
                                r.LastFired = lfDt.ToUniversalTime();
                            object po;
                            if (Json.Obj(ro) != null && Json.Obj(ro).TryGetValue("p", out po) && po != null)
                            {
                                Dictionary<string, object> pd = Json.Obj(po);
                                if (pd != null)
                                    foreach (KeyValuePair<string, object> kv in pd)
                                        if (kv.Value is double) r.P[kv.Key] = (double)kv.Value;
                            }
                            c.Rules.Add(r);
                        }
                    }
                }
                if (root.TryGetValue("history", out o) && o != null)
                {
                    List<object> arr = Json.Arr(o);
                    if (arr != null)
                    {
                        foreach (object ho in arr)
                        {
                            LogEntry e = new LogEntry();
                            DateTime t;
                            if (DateTime.TryParse(Json.Str(ho, "time", ""), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out t)) e.Time = t;
                            e.Rule = Json.Str(ho, "rule", "");
                            e.Message = Json.Str(ho, "message", "");
                            e.Outcome = Json.Str(ho, "outcome", "sent");
                            c.History.Add(e);
                        }
                    }
                }
                return c;
            }
            catch
            {
                // 配置损坏时回退到默认配置（不覆盖用户文件，下次保存会重写）
                return Defaults.CreateConfig();
            }
        }

        public static void Save(string path, Config c)
        {
            Dictionary<string, object> root = new Dictionary<string, object>();
            Dictionary<string, object> city = new Dictionary<string, object>();
            city["name"] = c.City.Name; city["lat"] = c.City.Lat; city["lon"] = c.City.Lon;
            root["city"] = city;
            root["pollMinutes"] = c.PollMinutes;
            root["source"] = WeatherSources.Normalize(c.Source);
            root["aqiEnabled"] = c.AqiEnabled;
            root["aqiEveryMinutes"] = c.AqiEveryMinutes;
            root["notifyMode"] = c.NotifyMode;
            root["sound"] = c.Sound;
            root["popupSeconds"] = c.PopupSeconds;
            Dictionary<string, object> q = new Dictionary<string, object>();
            q["enabled"] = c.Quiet.Enabled; q["start"] = c.Quiet.Start; q["end"] = c.Quiet.End;
            root["quiet"] = q;
            List<object> rules = new List<object>();
            foreach (Rule r in c.Rules)
            {
                Dictionary<string, object> ro = new Dictionary<string, object>();
                ro["id"] = r.Id; ro["name"] = r.Name; ro["enabled"] = r.Enabled; ro["type"] = r.Type;
                Dictionary<string, object> p = new Dictionary<string, object>();
                foreach (KeyValuePair<string, double> kv in r.P) p[kv.Key] = kv.Value;
                ro["p"] = p;
                ro["template"] = r.Template; ro["cooldownMin"] = r.CooldownMin; ro["maxPerDay"] = r.MaxPerDay;
                ro["urgent"] = r.Urgent; ro["allDay"] = r.AllDay; ro["start"] = r.Start; ro["end"] = r.End;
                ro["weekMask"] = r.WeekMask; ro["notifyMode"] = r.NotifyMode;
                ro["lastFired"] = r.LastFired.HasValue ? r.LastFired.Value.ToString("o", CultureInfo.InvariantCulture) : "";
                ro["firedDate"] = r.FiredDate; ro["firedCount"] = r.FiredCount;
                rules.Add(ro);
            }
            root["rules"] = rules;
            List<object> hist = new List<object>();
            foreach (LogEntry e in c.History)
            {
                Dictionary<string, object> ho = new Dictionary<string, object>();
                ho["time"] = e.Time.ToString("o", CultureInfo.InvariantCulture);
                ho["rule"] = e.Rule; ho["message"] = e.Message; ho["outcome"] = e.Outcome;
                hist.Add(ho);
            }
            root["history"] = hist;
            string dir = Path.GetDirectoryName(path);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, Json.Stringify(root), new UTF8Encoding(false));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }
    }
}
