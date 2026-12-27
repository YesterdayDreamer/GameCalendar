using System;
using System.Collections.Generic;
using System.Linq;

namespace LittleCountdown
{
    public static class PluginFeedTests
    {
        private static readonly DateTime Now = new DateTime(2025, 12, 1, 12, 30, 0);

        private static List<GameEvent> Read(string data, string format = "auto", string path = "",
            string title = "", string start = "", string end = "", string source = "sample")
        {
            return PluginFeedReader.Parse(data, format, path, title, start, end, "demo", "JP", source,
                "https://example.test/feed?token=private", Now);
        }

        private static void Check(bool ok, string name)
        {
            if (!ok) throw new Exception("Plugin feed regression: " + name);
        }

        private static void Reject(string data, string format = "", string path = "")
        {
            try { Read(data, format, path); }
            catch (GameProviderException ex)
            {
                Check(ex.ProviderId == "sample" && !ex.Message.Contains("private"), "sanitized errors");
                return;
            }
            throw new Exception("Plugin feed regression: expected a feed error");
        }

        private static string Calendar(string body)
        {
            return "\uFEFFBEGIN:VCALENDAR\r\nVERSION:2.0\r\n" + body + "END:VCALENDAR\r\n";
        }

        public static void Run()
        {
            const string mapped = @"{""payload"":[{""entries"":[{""extra"":{""label"":""海边""},
              ""times"":[""2026-01-01T00:00:00+08:00"",""2026-01-03T00:00:00Z""],
              ""game"":""wrong"",""server"":""CN"",""source"":""fake-official"",""url"":""https://example.test/item""}]}]}";
            GameEvent a = Read(mapped, "JSON", "$.payload[0].entries", "extra.label", "times[0]", "times.1")[0];
            Check(a.Game == "demo" && a.Server == "JP" && a.Source == "sample" && a.Title == "海边", "mapping and scoping");
            Check(a.EndKind == GameEventTimeCertainty.Explicit && a.FetchedAt == Now &&
                (a.EndAt.Value - a.StartAt.Value).TotalHours == 56, "timestamps");
            Check(a.SourceUrl == "https://example.test/item", "entry link");

            const string row = @"{""id"":1,""event_name"":""夏日"",""startTime"":1767225600,""end_at"":1767312000000,
                ""category"":""卡池"",""link"":""file:///C:/bad.exe"",""description"":""<b>限定</b>""}";
            const string pair = @"{""data"":{""events"":[" + row + "," + row + "]}}";
            List<GameEvent> json = Read(pair);
            GameEvent b = json[0];
            Check(json.Count == 1 && b.Id == Read("[" + row + "]")[0].Id &&
                b.Id != Read(pair, source: "other")[0].Id, "deterministic within a source");
            Check(b.SourceUrl == "" && b.Description == "限定" && b.IsGacha && b.Category == GameEventCategories.Banner, "metadata");
            Check(b.StartAt.Value.ToUniversalTime() == new DateTime(2026, 1, 1) &&
                b.EndAt.Value.ToUniversalTime() == new DateTime(2026, 1, 2), "unix seconds and milliseconds");
            Check(Read(@"[{""name"":""测试"",""deadline"":""2026-01-01 12:00:00""}]")[0].EndAt ==
                new DateTime(2026, 1, 1, 12, 0, 0), "local deadline without start");
            Check(Read("[]").Count == 0 && Read(@"{""data"":{""items"":[]}}").Count == 0, "empty arrays");
            Check(Read(@"[{""status"":""cancelled""}]").Count == 0, "cancelled");
            var alternate = Read(@"{""名称"":""中文"",""截止时间"":""2026-06-10"",""分类"":""商店""}")[0];
            Check(alternate.Category == GameEventCategories.Shop && alternate.SourceUrl == "https://example.test", "Chinese fields, subscription privacy");
            Reject(mapped, "json", "wrong.path");
            Reject(@"[{""title"":""错"",""end"":""23:59""}]");
            Reject(@"[{""title"":""错"",""start"":""2026-06-01"",""end"":""2026-05-01""}]");
            Reject(@"[{""title"":""错"",""end"":""2026-02-30""}]");
            Reject(@"[{""title"":""错"",""end"":""1e300""}]");
            Reject(@"{""success"":false,""data"":[]}");
            Reject(@"{""error"":""invalid subscription"",""data"":[]}");
            Reject(@"{""code"":403,""data"":[]}");
            Reject(@"[{""title"":""错"",""end"":""2026-01-01"",""end_kind"":""relative""}]");
            Reject("[,]");
            Reject("<html>Index</html>");
            Reject("");
            Reject("[]", "ics");

            const string item = "BEGIN:VEVENT\r\nUID:id1\r\nSUMMARY:春节\\,海\r\n 边\\;限定\r\n" +
                "DESCRIPTION:第一行\\n第二行\\\\测试\r\nDTSTART;TZID=\"Asia/Shanghai\":20260101T080000\r\n" +
                "DTEND:20260101T030000Z\r\nCATEGORIES:维护\r\nURL:javascript:bad\r\n" +
                "BEGIN:VALARM\r\nDESCRIPTION:不要覆盖内容\r\nEND:VALARM\r\nEND:VEVENT\r\n";
            const string canceled = "BEGIN:VEVENT\r\nSTATUS:CANCELLED\r\nEND:VEVENT\r\n";
            const string recurring = "BEGIN:VEVENT\r\nSUMMARY:循环活动\r\nRRULE:FREQ=DAILY\r\n" +
                "DTSTART:20260404T090000\r\nDTEND:20260404T100000\r\nEND:VEVENT\r\n";
            List<GameEvent> events = Read(Calendar(item + canceled + recurring));
            GameEvent c = events[0];
            Check(events.Count == 1 && c.Title == "春节,海边;限定" &&
                c.Description == "第一行 第二行\\测试" && c.SourceUrl == "", "folded lines, escapes, alarm, cancellation, URL");
            Check((c.EndAt.Value - c.StartAt.Value).TotalHours == 3 && c.Category == GameEventCategories.Maintenance, "TZID");
            const string allDay = "BEGIN:VEVENT\nSUMMARY:全天\nDTSTART;VALUE=DATE:20260601\nDTEND;VALUE=DATE:20260603\nEND:VEVENT\n";
            GameEvent d = Read(Calendar(allDay))[0];
            Check(d.StartAt == new DateTime(2026, 6, 1) && d.EndAt == new DateTime(2026, 6, 3), "exclusive all-day end");
            Check(Read(Calendar(canceled)).Count == 0 && Read(Calendar("")).Count == 0, "empty calendar");
            Check(Read(Calendar("METHOD:CANCEL\r\n" + item)).Count == 0, "cancellation message");
            GameEvent tokyo = Read(Calendar("X-WR-TIMEZONE:Asia/Tokyo\r\n" +
                item.Replace(";TZID=\"Asia/Shanghai\"", "")))[0];
            Check((tokyo.EndAt.Value - tokyo.StartAt.Value).TotalHours == 4, "calendar time zone");
            Reject(Calendar(recurring));
            Reject(Calendar(item.Replace("Asia/Shanghai", "Unknown/Test")));
            Reject(Calendar(item.Replace("DTEND:", "X-UNKNOWN:")));
            Reject(Calendar(item.Replace("END:VEVENT", "")));
            Reject(Calendar(item).Replace("END:VCALENDAR", ""));
            Reject("[" + string.Join(",", Enumerable.Repeat("null", 10001)) + "]");
            Reject(new string(' ', 4 * 1024 * 1024 + 1));
        }
    }
}
