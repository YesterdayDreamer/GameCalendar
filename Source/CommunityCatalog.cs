using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;

namespace LittleCountdown
{
    // The bundle and the optional online index have identical validation. Reading
    // the index never contacts any feed, decodes a logo or edits user settings.
    [DataContract]
    internal sealed class CommunityCatalog
    {
        internal const int MaxBytes = 256 * 1024;
        [DataMember(IsRequired = true)] internal int Schema { get; private set; }
        [DataMember(IsRequired = true)] internal List<Entry> Entries { get; private set; }

        [DataContract]
        internal sealed class Entry
        {
            [DataMember(IsRequired = true)] internal string Project { get; private set; }
            [DataMember(IsRequired = true)] internal string Description { get; private set; }
            [DataMember(IsRequired = true)] internal CalendarPlugin Plugin { get; private set; }

            internal void Validate()
            {
                if (Plugin == null || !string.IsNullOrEmpty(Plugin.LogoPng))
                    throw new InvalidDataException("目录仅接受文字图标。");
                CheckAddress(Project);
                CheckText(Description, 240);
                if (!string.IsNullOrEmpty(Plugin.Id) && !GameIds.BuiltIn.Contains(Plugin.Id))
                    throw new InvalidDataException("请省略自定义游戏的 Id。");
                if (string.IsNullOrEmpty(Plugin.Id))
                {
                    CheckText(Plugin.Name, 36);
                    Plugin.Id = CalendarPlugin.New("").Id;
                    if (GameIds.BuiltIn.Any(id => string.Equals(GameIds.GetDisplayName(id),
                        Plugin.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
                        throw new InvalidDataException("内置游戏请填写对应的 Id。");
                }
                if (Plugin.Region != Plugin.Server || Plugin.Feeds == null || Plugin.Feeds.Count == 0)
                    throw new InvalidDataException("请检查区服及订阅列表。");
                if (!string.IsNullOrWhiteSpace(Plugin.ShortLabel)) CheckText(Plugin.ShortLabel, 16);
                // Reuse portable validation, canonical names, and fresh local IDs.
                Plugin = CalendarPlugin.Import(Plugin.Export());
                foreach (PluginFeed feed in Plugin.Feeds)
                {
                    CheckText(feed.Name, 36);
                    CheckAddress(feed.Address);
                }
            }

            private static void CheckText(string value, int max)
            {
                if (string.IsNullOrWhiteSpace(value) || value.Length > max ||
                    value.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) == UnicodeCategory.Format))
                    throw new InvalidDataException("目录字段长度或字符无效。");
            }

            private static void CheckAddress(string value)
            {
                CheckText(value, 2048);
                Uri uri = PluginIO.WebUri(value);
                if (!uri.IsDefaultPort || uri.Query.Length != 0 || uri.Fragment.Length != 0 ||
                    !value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("请使用不带参数的公开 HTTPS 地址。");
            }

            internal bool Matches(string query)
            {
                return query.Split((char[])null, StringSplitOptions.RemoveEmptyEntries).All(MatchesTerm);
            }

            private bool MatchesTerm(string term)
            {
                // A region filter must not match a different region mentioned in the description or URL.
                foreach (string server in GameServerOptions.AllServers)
                {
                    string region = GameServerOptions.GetDisplayName(server);
                    if (region.Split(' ').Contains(term, StringComparer.OrdinalIgnoreCase))
                        return Plugin.Region == server;
                }
                return Plugin.Title.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    Description.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    Project.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    Plugin.Feeds.Any(f => f.Name.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0);
            }
        }

        internal static Uri Endpoint(string owner)
        {
            if (string.IsNullOrEmpty(owner) || owner.Length > 39 ||
                !Regex.IsMatch(owner, @"\A[a-zA-Z0-9][a-zA-Z0-9-]*\z")) return null;
            return PluginIO.WebUri("https://raw.githubusercontent.com/" + owner + "/GameCalendar/main/Source/community.json");
        }

        internal static CommunityCatalog Bundled()
        {
            using (Stream stream = typeof(CommunityCatalog).Assembly.GetManifestResourceStream("CommunityCatalog.json"))
            {
                if (stream == null) throw new InvalidDataException("缺少内置社区目录。");
                return Read(stream);
            }
        }

        internal static CommunityCatalog Download(Uri endpoint)
        {
            using (var data = new MemoryStream(PluginIO.Download(endpoint, MaxBytes)))
                return Read(data);
        }

        internal static CommunityCatalog Read(Stream stream)
        {
            if (stream.Length > MaxBytes) throw new InvalidDataException("社区目录超过 256 KB。");
            var serializer = new DataContractJsonSerializer(typeof(CommunityCatalog));
            var catalog = (CommunityCatalog)serializer.ReadObject(stream);
            if (catalog == null || catalog.Schema != 1 || catalog.Entries == null ||
                catalog.Entries.Count == 0 || catalog.Entries.Count > 100)
                throw new InvalidDataException("不支持此社区目录。");
            var unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Entry entry in catalog.Entries)
            {
                if (entry == null) throw new InvalidDataException("目录条目为空。");
                entry.Validate();
                if (!unique.Add(entry.Plugin.Title + "\n" + entry.Plugin.Region))
                    throw new InvalidDataException("目录中有相同游戏和区服的重复条目。");
            }
            return catalog;
        }
    }
}
