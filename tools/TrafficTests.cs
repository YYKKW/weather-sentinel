using System;
using System.Collections.Generic;
using System.IO;
using WeatherAlert;

// 流量统计模块测试。用法：TrafficTests.exe
public static class TrafficTests
{
    static int pass = 0, fail = 0;
    static void Check(bool cond, string name)
    {
        if (cond) { pass++; Console.WriteLine("  PASS  " + name); }
        else { fail++; Console.WriteLine("  FAIL  " + name); }
    }

    public static int Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Console.WriteLine("== FormatBytes ==");
        Check(TrafficStore.FormatBytes(0) == "0 B", "0 B");
        Check(TrafficStore.FormatBytes(512) == "512 B", "512 B");
        Check(TrafficStore.FormatBytes(1024) == "1.00 KB", "1.00 KB");
        Check(TrafficStore.FormatBytes(15 * 1024) == "15.0 KB", "15.0 KB");
        Check(TrafficStore.FormatBytes(718) == "718 B", "单次请求约 718 B");
        Check(TrafficStore.FormatBytes(1024 * 1024) == "1.00 MB", "1.00 MB");
        Check(TrafficStore.FormatBytes(1536 * 1024) == "1.50 MB", "1.50 MB");
        Check(TrafficStore.FormatBytes(150L * 1024 * 1024) == "150 MB", "150 MB");

        Console.WriteLine("== Add / 持久化 ==");
        string dir = Path.Combine(Path.GetTempPath(), "wa_traffic_" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(dir, "traffic.json");
        TrafficStore s = new TrafficStore(path);
        string todayKey = TrafficStore.DateKey(DateTime.Today);
        s.Add(700); s.Add(400); s.Add(0); // 第三次为失败请求
        TrafficData d = s.Snapshot();
        Check(d.TotalRequests == 3 && d.TotalBytes == 1100, "累计：3 次请求 1100 字节（失败请求计次不计字节）");
        Check(d.Since == todayKey, "记录起始日期 = 今天");
        Check(d.Days.Count == 1 && d.Days[0].Date == todayKey && d.Days[0].Requests == 3 && d.Days[0].Bytes == 1100, "今日桶正确");
        Check(File.Exists(path), "traffic.json 已落盘");
        TrafficStore s2 = new TrafficStore(path);
        TrafficData d2 = s2.Snapshot();
        Check(d2.TotalRequests == 3 && d2.TotalBytes == 1100 && d2.Since == todayKey && d2.Days.Count == 1 && d2.Days[0].Bytes == 1100, "重新加载后数据一致");
        for (int i = 0; i < 50; i++) s2.Add(100);
        Check(s2.Snapshot().TotalRequests == 53 && s2.Snapshot().TotalBytes == 6100, "持续累加");
        Check(!File.Exists(path + ".tmp"), "无残留临时文件");

        Console.WriteLine("== BuildDaily ==");
        TrafficData data = new TrafficData();
        data.Since = "2026-12-02";
        data.Days.Add(new TrafficBucket { Date = "2026-12-31", Requests = 10, Bytes = 1000 });
        data.Days.Add(new TrafficBucket { Date = "2026-12-30", Requests = 4, Bytes = 400 });
        data.Days.Add(new TrafficBucket { Date = "2026-12-02", Requests = 1, Bytes = 50 });
        data.Days.Add(new TrafficBucket { Date = "2026-11-20", Requests = 1, Bytes = 99 }); // 30 天窗口之外
        DateTime today = new DateTime(2026, 12, 31);
        List<TrafficBucket> daily = TrafficStore.BuildDaily(data, today, 30);
        Check(daily.Count == 30, "逐日序列固定 30 项");
        Check(daily[0].Date == "2026-12-02" && daily[29].Date == "2026-12-31", "首尾日期 = 今天-29 与今天");
        Check(daily[29].Bytes == 1000 && daily[28].Bytes == 400, "有记录日期取值正确");
        Check(daily[0].Bytes == 50 && daily[5].Bytes == 0 && daily[5].Requests == 0, "缺失日期补 0，窗口内最早一天保留");
        Check(daily[29].Requests == 10, "请求次数正确");

        Console.WriteLine("== BuildWeekly ==");
        List<TrafficWeek> weeks = TrafficStore.BuildWeekly(data, today, 30);
        Check(today.DayOfWeek == DayOfWeek.Thursday, "基准日 2026-12-31 为周四");
        Check(weeks.Count == 5, "30 天窗口覆盖 5 个自然周: " + weeks.Count);
        TrafficWeek last = weeks[weeks.Count - 1];
        Check(last.Start == new DateTime(2026, 12, 28) && last.End == new DateTime(2027, 1, 3) && last.IsCurrent && !last.IsPartial, "最后一周 = 12-28(周一) 至 01-03(周日)，含今天");
        Check(last.Requests == 14 && last.Bytes == 1400, "本周（12-28~12-31）合计 14 次 / 1400 字节");
        TrafficWeek first = weeks[0];
        Check(first.Start == new DateTime(2026, 11, 30) && first.IsPartial && !first.IsCurrent, "首周被 30 天窗口截断（11-30 起）");
        Check(first.Requests == 1 && first.Bytes == 50, "首周只统计窗口内日期（12-02 的 1 次 / 50 字节，不含 11-20）");
        long sumW = 0; int sumR = 0; long sumD = 0; int sumDR = 0;
        foreach (TrafficWeek w in weeks) { sumW += w.Bytes; sumR += w.Requests; }
        foreach (TrafficBucket b in daily) { sumD += b.Bytes; sumDR += b.Requests; }
        Check(sumW == sumD && sumR == sumDR, "按周合计 == 按天合计（" + sumD + " 字节 / " + sumDR + " 次）");

        // 周一当天：本周只有一天有效；窗口恰好从周一开始时不截断
        DateTime mon = new DateTime(2026, 12, 28);
        List<TrafficWeek> w2 = TrafficStore.BuildWeekly(data, mon, 7);
        Check(w2.Count == 2 && w2[0].Start == new DateTime(2026, 12, 21) && w2[0].IsPartial && w2[0].Bytes == 0, "周一看 7 天：上一自然周（12-21 起）被窗口截断且只含窗口内日期");
        Check(w2[1].Start == mon && !w2[1].IsPartial && w2[1].IsCurrent, "本周（12-28 起）为当前周、不截断");
        // 周日：跨月周计算
        DateTime sun = new DateTime(2026, 12, 27);
        List<TrafficWeek> w3 = TrafficStore.BuildWeekly(data, sun, 7);
        Check(w3.Count == 1 && w3[0].Start == new DateTime(2026, 12, 21) && w3[0].End == sun && w3[0].IsCurrent, "周日属于 12-21~12-27 这一周");

        Console.WriteLine("== 清理旧桶 ==");
        // 直接用 Add 无法注入旧日期，这里校验 Load 后可容忍超期数据、以及 Add 会裁掉 45 天前的桶
        File.WriteAllText(path, "{\"totalBytes\":999,\"totalRequests\":9,\"since\":\"2026-10-01\",\"days\":[{\"date\":\"" + DateTime.Today.AddDays(-60).ToString("yyyy-MM-dd") + "\",\"requests\":1,\"bytes\":1},{\"date\":\"" + DateTime.Today.AddDays(-44).ToString("yyyy-MM-dd") + "\",\"requests\":1,\"bytes\":2}]}");
        TrafficStore s3 = new TrafficStore(path);
        Check(s3.Snapshot().TotalBytes == 999 && s3.Snapshot().Days.Count == 2, "加载外部文件");
        s3.Add(10);
        TrafficData d3 = s3.Snapshot();
        Check(d3.Days.Count == 2 && d3.Days[0].Date == TrafficStore.DateKey(DateTime.Today.AddDays(-44)), "60 天前的桶被清理，44 天前的保留，新桶追加");
        Check(d3.TotalBytes == 1009 && d3.TotalRequests == 10, "累计值不受清理影响");

        try { Directory.Delete(dir, true); } catch { }
        Console.WriteLine();
        Console.WriteLine("PASS=" + pass + "  FAIL=" + fail);
        return fail == 0 ? 0 : 1;
    }
}
