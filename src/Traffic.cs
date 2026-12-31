using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace WeatherAlert
{
    /// <summary>某一天的流量桶。</summary>
    public class TrafficBucket
    {
        public string Date = "";     // yyyy-MM-dd（本地日期）
        public int Requests;         // 请求次数（含失败请求）
        public long Bytes;           // 成功响应的响应体字节数
    }

    /// <summary>按周聚合（自然周：周一至周日）。</summary>
    public class TrafficWeek
    {
        public DateTime Start;       // 周一
        public DateTime End;         // 周日
        public int Requests;
        public long Bytes;
        public bool IsCurrent;       // 是否包含今天
        public bool IsPartial;       // 是否被 30 天窗口截断（窗口起点晚于周一）
    }

    /// <summary>全部流量数据。</summary>
    public class TrafficData
    {
        public long TotalBytes;
        public int TotalRequests;
        public string Since = "";                                  // 首次记录日期 yyyy-MM-dd
        public List<TrafficBucket> Days = new List<TrafficBucket>(); // 升序，保留最近 45 天
    }

    /// <summary>
    /// 流量记录器：每次网络请求调用 Add()。线程安全；数据存于 traffic.json，写入采用“临时文件 + 原子替换”。
    /// 只统计响应体字节（JSON 正文字节数），不含 HTTP 头与 TLS 开销；失败请求只计次数、字节记 0。
    /// </summary>
    public class TrafficStore
    {
        public const int KeepDays = 45;

        readonly object gate = new object();
        readonly string path;
        TrafficData data = new TrafficData();

        public TrafficStore(string path)
        {
            this.path = path;
            Load();
        }

        public string FilePath { get { return path; } }

        void Load()
        {
            try
            {
                if (!File.Exists(path)) return;
                Dictionary<string, object> root = Json.Obj(Json.Parse(File.ReadAllText(path, Encoding.UTF8)));
                if (root == null) return;
                TrafficData d = new TrafficData();
                d.TotalBytes = (long)Json.Num(root, "totalBytes", 0);
                d.TotalRequests = (int)Json.Num(root, "totalRequests", 0);
                d.Since = Json.Str(root, "since", "");
                object o;
                if (root.TryGetValue("days", out o) && o != null)
                {
                    List<object> arr = Json.Arr(o);
                    if (arr != null)
                    {
                        foreach (object bo in arr)
                        {
                            TrafficBucket b = new TrafficBucket();
                            b.Date = Json.Str(bo, "date", "");
                            b.Requests = (int)Json.Num(bo, "requests", 0);
                            b.Bytes = (long)Json.Num(bo, "bytes", 0);
                            if (b.Date.Length == 10) d.Days.Add(b);
                        }
                    }
                }
                data = d;
            }
            catch
            {
                data = new TrafficData(); // 文件损坏时从零开始，不抛出
            }
        }

        void SaveLocked()
        {
            try
            {
                Dictionary<string, object> root = new Dictionary<string, object>();
                root["totalBytes"] = data.TotalBytes;
                root["totalRequests"] = data.TotalRequests;
                root["since"] = data.Since;
                List<object> arr = new List<object>();
                foreach (TrafficBucket b in data.Days)
                {
                    Dictionary<string, object> bo = new Dictionary<string, object>();
                    bo["date"] = b.Date; bo["requests"] = b.Requests; bo["bytes"] = b.Bytes;
                    arr.Add(bo);
                }
                root["days"] = arr;
                string dir = Path.GetDirectoryName(path);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, Json.Stringify(root), new UTF8Encoding(false));
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            catch { }
        }

        /// <summary>记录一次网络请求。bytes 为响应体字节数；失败请求传 0。</summary>
        public void Add(long bytes)
        {
            if (bytes < 0) bytes = 0;
            lock (gate)
            {
                DateTime today = DateTime.Today;
                string key = DateKey(today);
                if (data.Since.Length == 0) data.Since = key;
                TrafficBucket b = null;
                for (int i = data.Days.Count - 1; i >= 0; i--)
                {
                    if (data.Days[i].Date == key) { b = data.Days[i]; break; }
                }
                if (b == null)
                {
                    b = new TrafficBucket();
                    b.Date = key;
                    data.Days.Add(b);
                }
                b.Requests++;
                b.Bytes += bytes;
                data.TotalRequests++;
                data.TotalBytes += bytes;

                DateTime cut = today.AddDays(-(KeepDays - 1));
                while (data.Days.Count > 0)
                {
                    DateTime d;
                    if (!TryParseDate(data.Days[0].Date, out d) || d < cut) data.Days.RemoveAt(0);
                    else break;
                }
                SaveLocked();
            }
        }

        /// <summary>返回数据副本，供界面线程读取。</summary>
        public TrafficData Snapshot()
        {
            lock (gate)
            {
                TrafficData c = new TrafficData();
                c.TotalBytes = data.TotalBytes;
                c.TotalRequests = data.TotalRequests;
                c.Since = data.Since;
                foreach (TrafficBucket b in data.Days)
                    c.Days.Add(new TrafficBucket { Date = b.Date, Requests = b.Requests, Bytes = b.Bytes });
                return c;
            }
        }

        // ---------- 纯函数：聚合 ----------

        public static string DateKey(DateTime d)
        {
            return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        public static bool TryParseDate(string s, out DateTime d)
        {
            return DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d);
        }

        static long BytesOf(TrafficData data, string key, out int req)
        {
            req = 0;
            for (int i = 0; i < data.Days.Count; i++)
            {
                if (data.Days[i].Date == key) { req = data.Days[i].Requests; return data.Days[i].Bytes; }
            }
            return 0;
        }

        /// <summary>最近 days 天（含今天）的逐日桶，升序，缺失日期补 0。</summary>
        public static List<TrafficBucket> BuildDaily(TrafficData data, DateTime today, int days)
        {
            List<TrafficBucket> list = new List<TrafficBucket>();
            DateTime first = today.Date.AddDays(-(days - 1));
            for (int i = 0; i < days; i++)
            {
                DateTime d = first.AddDays(i);
                string key = DateKey(d);
                int req;
                long bytes = BytesOf(data, key, out req);
                TrafficBucket b = new TrafficBucket();
                b.Date = key; b.Requests = req; b.Bytes = bytes;
                list.Add(b);
            }
            return list;
        }

        /// <summary>
        /// 最近 30 天窗口内的按周聚合，升序。自然周（周一至周日）；首尾周可能被窗口截断（IsPartial）。
        /// </summary>
        public static List<TrafficWeek> BuildWeekly(TrafficData data, DateTime today, int days)
        {
            DateTime first = today.Date.AddDays(-(days - 1));
            DateTime firstMonday = first.AddDays(-(((int)first.DayOfWeek + 6) % 7));
            DateTime lastMonday = today.Date.AddDays(-(((int)today.DayOfWeek + 6) % 7));
            List<TrafficWeek> list = new List<TrafficWeek>();
            for (DateTime m = firstMonday; m <= lastMonday; m = m.AddDays(7))
            {
                TrafficWeek w = new TrafficWeek();
                w.Start = m; w.End = m.AddDays(6);
                w.IsCurrent = today.Date >= m && today.Date <= w.End;
                w.IsPartial = m < first;
                for (int i = 0; i < 7; i++)
                {
                    DateTime d = m.AddDays(i);
                    if (d < first || d > today.Date) continue;
                    int req;
                    long bytes = BytesOf(data, DateKey(d), out req);
                    w.Requests += req;
                    w.Bytes += bytes;
                }
                list.Add(w);
            }
            return list;
        }

        // ---------- 格式化 ----------

        public static string FormatBytes(long bytes)
        {
            if (bytes < 0) bytes = 0;
            if (bytes < 1024) return bytes.ToString(CultureInfo.InvariantCulture) + " B";
            double kb = bytes / 1024.0;
            if (kb < 1024) return kb.ToString(kb >= 100 ? "0" : (kb >= 10 ? "0.0" : "0.00"), CultureInfo.InvariantCulture) + " KB";
            double mb = kb / 1024.0;
            if (mb < 1024) return mb.ToString(mb >= 100 ? "0" : (mb >= 10 ? "0.0" : "0.00"), CultureInfo.InvariantCulture) + " MB";
            double gb = mb / 1024.0;
            return gb.ToString("0.00", CultureInfo.InvariantCulture) + " GB";
        }
    }
}
