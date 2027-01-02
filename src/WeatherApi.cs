using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;

namespace WeatherAlert
{
    /// <summary>WMO 天气码到中文与大类的映射。</summary>
    public static class Wmo
    {
        public struct Info
        {
            public string Text;
            public int Cat;
            public Info(string text, int cat) { Text = text; Cat = cat; }
        }

        static readonly Dictionary<int, Info> Map = Build();

        static Dictionary<int, Info> Build()
        {
            Dictionary<int, Info> m = new Dictionary<int, Info>();
            m[0] = new Info("晴", 0);
            m[1] = new Info("晴间多云", 0);
            m[2] = new Info("多云", 1);
            m[3] = new Info("阴", 2);
            m[45] = new Info("雾", 3);
            m[48] = new Info("雾凇", 3);
            m[51] = new Info("小毛毛雨", 4);
            m[53] = new Info("毛毛雨", 4);
            m[55] = new Info("大毛毛雨", 4);
            m[56] = new Info("冻毛毛雨", 4);
            m[57] = new Info("强冻毛毛雨", 4);
            m[61] = new Info("小雨", 5);
            m[63] = new Info("中雨", 5);
            m[65] = new Info("大雨", 5);
            m[66] = new Info("冻雨", 5);
            m[67] = new Info("强冻雨", 5);
            m[71] = new Info("小雪", 6);
            m[73] = new Info("中雪", 6);
            m[75] = new Info("大雪", 6);
            m[77] = new Info("米雪", 6);
            m[80] = new Info("阵雨", 5);
            m[81] = new Info("中阵雨", 5);
            m[82] = new Info("强阵雨", 5);
            m[85] = new Info("阵雪", 6);
            m[86] = new Info("强阵雪", 6);
            m[95] = new Info("雷阵雨", 7);
            m[96] = new Info("雷阵雨伴冰雹", 7);
            m[99] = new Info("强雷阵雨伴冰雹", 7);
            return m;
        }

        public static Info Get(int code)
        {
            Info i;
            if (Map.TryGetValue(code, out i)) return i;
            return new Info("未知天气(" + code + ")", 1);
        }
    }

    public class AirData
    {
        public double Pm25, Pm10, Aqi;
    }

    /// <summary>Open-Meteo 数据获取（免密钥）。</summary>
    public static class WeatherApi
    {
        static bool inited;

        public static void EnsureInit()
        {
            if (inited) return;
            inited = true;
            try
            {
                // TLS 1.2 + 1.3（数值 3072 / 12288，低版本框架枚举里可能没有 1.3）
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)(3072 | 12288);
            }
            catch
            {
                try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; } catch { }
            }
            ServicePointManager.Expect100Continue = false;
            ServicePointManager.DefaultConnectionLimit = 4;
        }

        /// <summary>每次请求完成后回调：参数为响应体字节数（失败请求为 0）。由 TrayApp 接流量统计。</summary>
        public static Action<long> OnTraffic;

        static void ReportTraffic(long bytes)
        {
            Action<long> cb = OnTraffic;
            if (cb == null) return;
            try { cb(bytes); } catch { }
        }

        static string Get(string url, int timeoutMs)
        {
            try
            {
                EnsureInit();
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.UserAgent = "WeatherAlert/1.1";
                req.Timeout = timeoutMs;
                req.ReadWriteTimeout = timeoutMs;
                req.KeepAlive = false;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream s = resp.GetResponseStream())
                {
                    MemoryStream ms = new MemoryStream(2048);
                    byte[] buf = new byte[4096];
                    int n;
                    while ((n = s.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
                    byte[] raw = ms.ToArray();
                    ReportTraffic(raw.Length); // 响应体字节数，供流量统计
                    return Encoding.UTF8.GetString(raw);
                }
            }
            catch
            {
                ReportTraffic(0); // 失败请求：只计次数，字节记 0
                throw;
            }
        }

        static string F(double v)
        {
            return v.ToString("0.#####", CultureInfo.InvariantCulture);
        }

        public static Snapshot FetchForecast(City city)
        {
            return FetchForecast(city, WeatherSources.Auto);
        }

        /// <summary>按所选信息来源抓取天气；source 为空或未知时使用 Open-Meteo 自动最佳匹配。</summary>
        public static Snapshot FetchForecast(City city, string source)
        {
            SourceDef def = WeatherSources.Get(source);
            string url = "https://api.open-meteo.com/v1/forecast?latitude=" + F(city.Lat) + "&longitude=" + F(city.Lon)
                + "&current=temperature_2m,relative_humidity_2m,apparent_temperature,precipitation,weather_code,wind_speed_10m,wind_gusts_10m"
                + "&minutely_15=precipitation&forecast_minutely_15=8&timezone=auto";
            if (def.Model.Length > 0) url += "&models=" + def.Model;
            string body = Get(url, 15000);
            object root = Json.Parse(body);
            Dictionary<string, object> cur = Json.Obj(Json.Obj(root)["current"]);
            if (cur == null) throw new FormatException("天气接口返回格式异常");
            Snapshot s = new Snapshot();
            s.Time = DateTime.Now;
            s.Temp = Json.Num(cur, "temperature_2m", 0);
            s.Feels = Json.Num(cur, "apparent_temperature", s.Temp);
            s.Humidity = Json.Num(cur, "relative_humidity_2m", 0);
            s.Precip = Json.Num(cur, "precipitation", 0);
            s.Wind = Json.Num(cur, "wind_speed_10m", 0);
            s.Gust = Json.Num(cur, "wind_gusts_10m", 0);
            s.Code = (int)Math.Round(Json.Num(cur, "weather_code", 0));
            Wmo.Info info = Wmo.Get(s.Code);
            s.Text = info.Text;
            s.Cat = info.Cat;
            List<object> next = null;
            object mo;
            if (Json.Obj(root).TryGetValue("minutely_15", out mo) && mo != null)
                next = Json.Arr(Json.Obj(mo)["precipitation"]);
            if (next != null)
            {
                List<double> arr = new List<double>();
                foreach (object o in next) arr.Add(o is double ? (double)o : 0);
                s.Next = arr.ToArray();
            }
            s.Wet = s.Precip > 0.05 || s.Cat == 4 || s.Cat == 5 || s.Cat == 6 || s.Cat == 7;
            return s;
        }

        public static AirData FetchAir(City city)
        {
            string url = "https://air-quality-api.open-meteo.com/v1/air-quality?latitude=" + F(city.Lat) + "&longitude=" + F(city.Lon)
                + "&current=pm2_5,pm10,us_aqi&timezone=auto";
            string body = Get(url, 15000);
            object root = Json.Parse(body);
            Dictionary<string, object> cur = Json.Obj(Json.Obj(root)["current"]);
            if (cur == null) throw new FormatException("空气质量接口返回格式异常");
            AirData a = new AirData();
            a.Pm25 = Json.Num(cur, "pm2_5", 0);
            a.Pm10 = Json.Num(cur, "pm10", 0);
            double? aqi = Json.NumN(cur, "us_aqi");
            a.Aqi = aqi.HasValue ? aqi.Value : 0;
            return a;
        }

        public static List<City> SearchCity(string name)
        {
            List<City> list = new List<City>();
            if (string.IsNullOrWhiteSpace(name)) return list;
            string url = "https://geocoding-api.open-meteo.com/v1/search?name=" + Uri.EscapeDataString(name.Trim())
                + "&count=6&language=zh&format=json";
            string body = Get(url, 12000);
            object root = Json.Parse(body);
            if (root == null) return list;
            object ro;
            if (!Json.Obj(root).TryGetValue("results", out ro) || ro == null) return list;
            List<object> arr = Json.Arr(ro);
            if (arr == null) return list;
            foreach (object o in arr)
            {
                City c = new City();
                c.Name = Json.Str(o, "name", "");
                c.Lat = Json.Num(o, "latitude", 0);
                c.Lon = Json.Num(o, "longitude", 0);
                string admin = Json.Str(o, "admin1", "");
                string country = Json.Str(o, "country", "");
                string disp = c.Name;
                if (admin.Length > 0 && admin != c.Name) disp += " · " + admin;
                if (country.Length > 0 && country != "中国") disp += " · " + country;
                c.Display = disp;
                list.Add(c);
            }
            return list;
        }
    }
}
