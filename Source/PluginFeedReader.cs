using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace LittleCountdown
{
    // Data only. No script evaluation, remote includes, attachment downloads or type resolvers.
    public static class PluginFeedReader
    {
        private const int MaxLength = 4 * 1024 * 1024;
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        private static readonly string[] Titles = { "title", "name", "event_name", "eventName", "activity_name", "activityName", "subject", "summary", "标题", "名称" };
        private static readonly string[] Starts = { "start", "startAt", "start_at", "startTime", "start_time", "begin", "beginTime", "begin_time", "startDate", "start_date", "open_time", "openTime", "开始时间" };
        private static readonly string[] Ends = { "end", "endAt", "end_at", "endTime", "end_time", "endDate", "end_date", "deadline", "finish", "finish_time", "finishTime", "close_time", "closeTime", "结束时间", "截止时间" };

        public static List<GameEvent> Parse(string content, string format, string itemsPath,
            string titleField, string startField, string endField, string game, string server,
            string sourceId, string sourceUrl, DateTime now)
        {
            var feed = new Feed(game, server, sourceId, sourceUrl, now);
            if (content != null && content.Length > MaxLength) throw feed.Error("订阅内容超过 4194304 个字符。");
            content = (content ?? "").TrimStart('\uFEFF', ' ', '\r', '\n', '\t');
            if (content.Length == 0) throw feed.Error("订阅内容为空。");
            if (content[0] == '<') throw feed.Error("此地址返回网页，请填写 JSON 或 ICS 的订阅地址。");
            format = (format ?? "").Trim().ToLowerInvariant();
            if (format == "" || format == "auto")
                format = content.StartsWith("BEGIN:VCALENDAR", StringComparison.OrdinalIgnoreCase) ? "ics" : "json";
            if (format == "ics") ReadCalendar(feed, content);
            else if (format == "json") ReadJson(feed, content, itemsPath, titleField, startField, endField);
            else throw feed.Error("仅支持 JSON 或 ICS。");
            if (feed.Items.Count == 0 && feed.Candidates > 0)
                throw feed.Error(format == "ics"
                    ? "未找到有标题、起止时间及可识别时区的单次日程。请使用已展开重复项的 ICS。"
                    : "未找到有效活动，请检查标题、截止时间和 JSON 字段路径。");
            return feed.Items;
        }

        private sealed class Feed
        {
            private readonly string game, server, source, link;
            private readonly DateTime now;
            private readonly HashSet<string> ids = new HashSet<string>();
            public readonly List<GameEvent> Items = new List<GameEvent>();
            public int Candidates;

            public Feed(string game, string server, string source, string url, DateTime now)
            {
                this.game = game;
                this.server = server;
                this.source = source;
                this.now = now;
                // A subscription URL may contain a private calendar key. Never display it.
                Uri uri;
                if (Uri.TryCreate(WebLink(url), UriKind.Absolute, out uri))
                    link = uri.GetLeftPart(UriPartial.Authority);
            }

            public GameProviderException Error(string message)
            {
                return new GameProviderException(GameProviderErrorKind.SchemaError, source, message);
            }

            public void Add(string uid, string title, DateTime? start, DateTime? end,
                string category, string description, string url)
            {
                title = Clean(title, 120);
                if (title == "" || !end.HasValue || (start.HasValue && end.Value < start.Value)) return;
                category = Category(Clean(category, 80));
                string identity = uid + "\n" + title + "\n" + category + "\n" +
                    (start ?? end.Value).ToUniversalTime().ToString("o", Invariant);
                string id;
                using (SHA256 digest = SHA256.Create())
                    id = game + "|" + server + "|" + source + "|" +
                        BitConverter.ToString(digest.ComputeHash(Encoding.UTF8.GetBytes(identity)), 0, 16).Replace("-", "");
                if (!ids.Add(id)) return;
                if (Items.Count >= 1000) throw Error("单个订阅超过 1000 项，请缩短来源的日程范围。");
                string itemUrl = WebLink(url);
                Items.Add(new GameEvent {
                    Game = game, Server = server, Source = source, Id = id, Title = title,
                    StartAt = start, EndAt = end, EndKind = GameEventTimeCertainty.Explicit,
                    Category = category, IsGacha = category == GameEventCategories.Banner,
                    Description = Clean(description, 320), FetchedAt = now,
                    SourceUrl = itemUrl != "" ? itemUrl : (string.IsNullOrEmpty(url) ? link ?? "" : "")
                });
            }
        }

        private static string WebLink(string value)
        {
            Uri uri;
            return !string.IsNullOrWhiteSpace(value) && value.Length <= 2048 &&
                Uri.TryCreate(value, UriKind.Absolute, out uri) && (uri.Scheme == "https" || uri.Scheme == "http") &&
                uri.UserInfo == "" && uri.Host != "" ? uri.AbsoluteUri : "";
        }

        private static string Clean(string value, int length)
        {
            if (string.IsNullOrEmpty(value)) return "";
            value = GameEventText.Clean(value.Substring(0, Math.Min(value.Length, 2048)), length);
            // Trimmed UTF-16 can split a surrogate pair. Replace broken code units before normalization.
            return Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(value));
        }

        private static string Category(string raw)
        {
            string value = raw.ToLowerInvariant();
            if (Regex.IsMatch(value, "banner|gacha|卡池|祈愿|招募|跃迁|调频")) return GameEventCategories.Banner;
            if (Regex.IsMatch(value, "shop|商店|兑换")) return GameEventCategories.Shop;
            if (Regex.IsMatch(value, "claim|reward|领取")) return GameEventCategories.Claim;
            if (Regex.IsMatch(value, "stage|关卡")) return GameEventCategories.Stage;
            if (Regex.IsMatch(value, "raid|团本")) return GameEventCategories.Raid;
            if (Regex.IsMatch(value, "maint|维护")) return GameEventCategories.Maintenance;
            return GameEventCategories.Event;
        }

        // Paths are property names and array offsets only, never executable JSONPath expressions.
        private static object At(object root, string path)
        {
            path = path.Trim();
            if (path.Length > 256) return null;
            if (path == "$") return root;
            if (path.StartsWith("$.")) path = path.Substring(2);
            else if (path.StartsWith("$[")) path = path.Substring(1);
            if (path.Contains("["))
                path = Regex.Replace(path, @"\[(\d{1,6})\]", ".$1").TrimStart('.');
            foreach (string key in path.Split('.'))
            {
                var map = root as IDictionary<string, object>;
                var array = root as IList;
                int index;
                if (map != null)
                {
                    if (!map.TryGetValue(key, out root))
                        root = map.FirstOrDefault(x => string.Equals(key, x.Key, StringComparison.OrdinalIgnoreCase)).Value;
                }
                else if (array != null && int.TryParse(key, NumberStyles.None, Invariant, out index) && index < array.Count)
                    root = array[index];
                else return null;
            }
            return root;
        }

        private static string Field(object row, params string[] aliases)
        {
            foreach (string key in aliases)
            {
                object value = At(row, key);
                if (value == null || (!(value is string) && value is IEnumerable)) continue;
                if (value is DateTime) return ((DateTime)value).ToString("o", Invariant);
                string text = Convert.ToString(value, Invariant).Trim();
                if (text != "") return text;
            }
            return "";
        }

        private static string Pick(object row, string path, string[] aliases)
        {
            return string.IsNullOrWhiteSpace(path) ? Field(row, aliases) : Field(row, path);
        }

        private static IList FindList(object value, int depth)
        {
            if (value is IList) return (IList)value;
            if (depth >= 5 || !(value is IDictionary<string, object>)) return null;
            foreach (string key in new[] { "events", "activities", "items", "list", "results", "records", "rows", "data", "result", "payload" })
            {
                IList found = FindList(At(value, key), depth + 1);
                if (found != null) return found;
            }
            return null;
        }

        private static void ReadJson(Feed feed, string content, string path, string title, string start, string end)
        {
            object root;
            try { root = new JavaScriptSerializer { MaxJsonLength = MaxLength, RecursionLimit = 32 }.DeserializeObject(content); }
            catch (Exception) { throw feed.Error("JSON 解析失败，请检查格式和嵌套深度。"); }
            int code;
            string error = Field(root, "error");
            if ("false".Equals(Field(root, "success", "ok"), StringComparison.OrdinalIgnoreCase) ||
                "error".Equals(Field(root, "status"), StringComparison.OrdinalIgnoreCase) ||
                (error != "" && error != "0" && !error.Equals("false", StringComparison.OrdinalIgnoreCase)) ||
                (int.TryParse(Field(root, "code", "status"), out code) && (code >= 400 || code < 0)))
                throw feed.Error("订阅接口返回了错误状态。");
            bool auto = string.IsNullOrWhiteSpace(path);
            IList rows = auto ? FindList(root, 0) : At(root, path) as IList;
            if (rows == null && auto && Pick(root, title, Titles) != "") rows = new[] { root };
            if (rows == null) throw feed.Error("找不到活动数组，请检查 JSON 列表路径，例如 data.events。");
            if (rows.Count > 10000) throw feed.Error("JSON 数组超过 10000 条。");
            foreach (object row in rows)
            {
                if (Cancelled(Field(row, "status"))) continue;
                feed.Candidates++;
                if ("relative".Equals(Field(row, "end_kind", "endKind"), StringComparison.OrdinalIgnoreCase)) continue;
                string titleValue = Pick(row, title, Titles);
                if (titleValue == "") continue;
                string startValue = Pick(row, start, Starts);
                DateTime? from = JsonTime(startValue);
                if (startValue != "" && !from.HasValue) continue;
                DateTime? until = JsonTime(Pick(row, end, Ends));
                if (!until.HasValue) continue;
                feed.Add(Field(row, "id", "eventId", "event_id", "uid", "key"), titleValue, from, until,
                    Field(row, "category", "kind", "type", "eventType", "event_type", "分类"),
                    Field(row, "description", "desc", "content", "detail", "描述"),
                    Field(row, "url", "link", "source_url", "sourceUrl", "web_url", "链接"));
            }
        }

        private static DateTime? JsonTime(string value)
        {
            if (value.Length > 64) return null;
            long unix;
            if ((value.Length == 10 || value.Length == 13) && long.TryParse(value, NumberStyles.None, Invariant, out unix))
                return (value.Length == 10 ? DateTimeOffset.FromUnixTimeSeconds(unix)
                    : DateTimeOffset.FromUnixTimeMilliseconds(unix)).LocalDateTime;
            // Do not let the date parser invent a current year for a time-only input.
            if (!Regex.IsMatch(value, @"^\d{4}[-/]\d{1,2}[-/]\d{1,2}(?:[ Tt]|$)")) return null;
            DateTimeOffset parsed;
            return DateTimeOffset.TryParse(value, Invariant, DateTimeStyles.AssumeLocal, out parsed)
                ? (DateTime?)parsed.LocalDateTime : null;
        }

        private static bool Cancelled(string value)
        {
            return value.Equals("cancelled", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("canceled", StringComparison.OrdinalIgnoreCase) || value == "已取消";
        }

        private static string Unescape(string value)
        {
            return Regex.Replace(value, @"\\([nN,;\\])", m =>
                m.Groups[1].Value.Equals("n", StringComparison.OrdinalIgnoreCase) ? "\n" : m.Groups[1].Value);
        }

        private static readonly Dictionary<string, string> Zones = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Asia/Shanghai", "China Standard Time" }, { "Asia/Chongqing", "China Standard Time" },
            { "Asia/Hong_Kong", "China Standard Time" }, { "Asia/Taipei", "Taipei Standard Time" },
            { "Asia/Singapore", "Singapore Standard Time" }, { "Asia/Seoul", "Korea Standard Time" },
            { "Asia/Tokyo", "Tokyo Standard Time" }, { "Asia/Bangkok", "SE Asia Standard Time" },
            { "Asia/Kolkata", "India Standard Time" }, { "Europe/London", "GMT Standard Time" },
            { "Europe/Berlin", "W. Europe Standard Time" }, { "Europe/Paris", "Romance Standard Time" },
            { "America/Los_Angeles", "Pacific Standard Time" }, { "America/Chicago", "Central Standard Time" },
            { "America/Denver", "Mountain Standard Time" }, { "America/New_York", "Eastern Standard Time" },
            { "Australia/Sydney", "AUS Eastern Standard Time" }, { "Etc/UTC", "UTC" }, { "GMT", "UTC" }
        };

        private static DateTime? CalendarTime(string value, string zone)
        {
            DateTime date;
            if (value.Length == 8 && DateTime.TryParseExact(value, "yyyyMMdd", Invariant, DateTimeStyles.None, out date))
                return DateTime.SpecifyKind(date, DateTimeKind.Local);
            if (value.EndsWith("Z", StringComparison.OrdinalIgnoreCase))
            {
                zone = "UTC";
                value = value.Substring(0, value.Length - 1);
            }
            if (!DateTime.TryParseExact(value, new[] { "yyyyMMdd'T'HHmmss", "yyyyMMdd'T'HHmm" },
                Invariant, DateTimeStyles.None, out date)) return null;
            if (zone.Length == 0) return DateTime.SpecifyKind(date, DateTimeKind.Local);
            string id;
            if (!Zones.TryGetValue(zone, out id)) id = zone;
            try
            {
                if (id.Length > 128 || id.IndexOfAny(new[] { '/', '\\', '\0' }) >= 0) return null;
                return TimeZoneInfo.ConvertTimeToUtc(date, TimeZoneInfo.FindSystemTimeZoneById(id)).ToLocalTime();
            }
            catch (TimeZoneNotFoundException) { return null; }
            catch (InvalidTimeZoneException) { return null; }
            catch (ArgumentException) { return null; }
        }

        private static void ReadCalendar(Feed feed, string content)
        {
            // Unfold before unescaping. Only the first space or tab on each continued line is removed.
            string unfolded = Regex.Replace(content, @"(?:\r\n|\n|\r)[ \t]", "");
            var blocks = new Stack<string>();
            bool opened = false, closed = false, cancelled = false;
            var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string defaultZone = "";
            using (var reader = new StringReader(unfolded))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    int colon = line.IndexOf(':');
                    if (colon < 1 || colon > 2048 || closed) throw feed.Error("ICS 属性或结束标记有误。");
                    string[] parts = line.Substring(0, colon).Split(';');
                    string key = parts[0].ToUpperInvariant();
                    string value = line.Substring(colon + 1).Trim();
                    if (key == "BEGIN")
                    {
                        string name = value.ToUpperInvariant();
                        if (blocks.Count == 0 && name != "VCALENDAR") throw feed.Error("缺少 BEGIN:VCALENDAR。");
                        if ((blocks.Count > 0 && name == "VCALENDAR") || blocks.Count > 8)
                            throw feed.Error("ICS 组件嵌套有误。");
                        if (name == "VEVENT")
                        {
                            if (blocks.Count != 1) throw feed.Error("ICS 日程位置有误。");
                            fields.Clear();
                        }
                        blocks.Push(name);
                        opened = true;
                        continue;
                    }
                    if (blocks.Count == 0) throw feed.Error("ICS 内容不完整。");
                    if (key == "END")
                    {
                        string name = blocks.Pop();
                        if (!value.Equals(name, StringComparison.OrdinalIgnoreCase)) throw feed.Error("ICS 组件结束标记不匹配。");
                        if (name == "VCALENDAR") closed = true;
                        if (name == "VEVENT" && !cancelled) AddCalendarEvent(feed, fields, defaultZone);
                        continue;
                    }
                    if (blocks.Peek() == "VCALENDAR" && key == "METHOD" && value.Equals("CANCEL", StringComparison.OrdinalIgnoreCase))
                        cancelled = true;
                    if (blocks.Peek() == "VCALENDAR" && key == "X-WR-TIMEZONE") defaultZone = value;
                    if (blocks.Peek() != "VEVENT") continue; // Do not overwrite event text with VALARM fields.
                    switch (key)
                    {
                        case "DTSTART": case "DTEND":
                            foreach (string part in parts)
                                if (part.StartsWith("TZID=", StringComparison.OrdinalIgnoreCase))
                                    fields[key + "-ZONE"] = part.Substring(5).Trim('"');
                            fields[key] = value;
                            break;
                        case "SUMMARY": case "UID": case "URL": case "CATEGORIES": case "DESCRIPTION":
                        case "STATUS": case "RRULE": case "RDATE":
                            fields[key] = value;
                            break;
                    }
                }
            }
            if (!opened || !closed || blocks.Count != 0) throw feed.Error("ICS 日历不完整。");
        }

        private static void AddCalendarEvent(Feed feed, Dictionary<string, string> fields, string zone)
        {
            Func<string, string> get = key => fields.ContainsKey(key) ? fields[key] : "";
            if (Cancelled(get("STATUS"))) return;
            feed.Candidates++;
            // A series is not a single event. Only explicit instances are safe to put on the timeline.
            if (fields.ContainsKey("RRULE") || fields.ContainsKey("RDATE")) return;
            string start = get("DTSTART"), end = get("DTEND");
            if ((start.Length == 8) != (end.Length == 8)) return;
            DateTime? from = CalendarTime(start, get("DTSTART-ZONE") == "" ? zone : get("DTSTART-ZONE"));
            DateTime? until = CalendarTime(end, get("DTEND-ZONE") == "" ? zone : get("DTEND-ZONE"));
            if (!from.HasValue || !until.HasValue || until <= from) return;
            feed.Add(get("UID"), Unescape(get("SUMMARY")), from, until, get("CATEGORIES"),
                Unescape(get("DESCRIPTION")), Unescape(get("URL")));
        }
    }
}
