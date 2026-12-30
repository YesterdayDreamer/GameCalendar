using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace LittleCountdown
{
    internal static class CommunityCatalogTests
    {
        private static void Check(bool result, string description)
        {
            if (!result) throw new Exception("Community catalog: " + description);
        }

        private static CommunityCatalog Read(string json)
        {
            using (var data = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                return CommunityCatalog.Read(data);
        }

        private static void Reject(string json)
        {
            try { Read(json); }
            catch (InvalidDataException) { return; }
            throw new Exception("Community catalog accepted an invalid entry.");
        }

        public static void Run()
        {
            var bundled = CommunityCatalog.Bundled();
            foreach (var plugin in bundled.Entries.Select(e => e.Plugin))
            {
                var installed = new List<CalendarPlugin>();
                if (!plugin.Custom)
                    installed.Add(new CalendarPlugin { Id = plugin.Id, Server = plugin.Region });
                var merged = PluginManager.MergePlugin(installed, CalendarPlugin.Import(plugin.Export()));
                PluginManager.MergePlugin(installed, CalendarPlugin.Import(plugin.Export()));
                Check(installed.Count == 1 && merged.Region == plugin.Region && merged.Feeds.Count > 0 &&
                    merged.Feeds.Select(f => f.Signature).SequenceEqual(plugin.Feeds.Select(f => f.Signature)),
                    "reinstall " + plugin.Title + " " + plugin.Region);
                Check(plugin.Custom || (merged.ShortLabel == null && merged.LogoPng == null),
                    "preserve built-in icon for " + plugin.Title);
            }
            Check(CommunityCatalog.Endpoint("") == null && CommunityCatalog.Endpoint("a/other") == null &&
                CommunityCatalog.Endpoint("community-test").AbsoluteUri ==
                "https://raw.githubusercontent.com/community-test/GameCalendar/main/Source/community.json", "fixed endpoint");

            const string url = "https://example.org/events.ics";
            const string entry = @"{""Project"":""https://example.org/project"",""Description"":""Event list"",
                ""Plugin"":{""Name"":""Example game"",""ShortLabel"":""EX"",""Server"":""Global"",
                    ""Feeds"":[{""Name"":""Example feed"",""Address"":""https://example.org/events.ics""}]}}";
            const string start = @"{""Schema"":1,""Entries"":[";
            const string valid = start + entry + "]}";
            var sample = Read(valid).Entries.Single();
            Check(sample.Matches("GAME") && sample.Matches("Feed") && !sample.Matches("unknown"), "search");
            Check(sample.Plugin.Custom && sample.Plugin.Region == "Global", "custom game and region");
            Check(sample.Matches("  game   国际服  Feed ") && sample.Matches("global example.org") &&
                sample.Matches("") && !sample.Matches("Game JP"), "search across fields and region");
            var japanese = Read(valid.Replace("Global", "JP").Replace("Event list", "请勿与国服混用")).Entries.Single();
            Check(japanese.Matches("日服 game") && japanese.Matches("game jp") &&
                !japanese.Matches("国服") && !japanese.Matches("game CN"), "only filter by the actual server");
            foreach (string bad in new[] { "http://example.org/events", "file:///C:/events.ics",
                "C:/events.ics", "https://localhost/a", "https://u:p@example.org/a",
                "https://127.0.0.1/a", "https://example.org/calendar?private=1", "https://example.org:8443/ics" })
                Reject(valid.Replace(url, bad));
            Reject(valid.Replace("Global", "invalid"));
            Reject(valid.Replace("\"ShortLabel\"", "\"LogoPng\""));
            Reject(start + entry + "," + entry + "]}");
            Reject(start + "]}");
            Reject(valid.Replace("\"Schema\":1", "\"Schema\":2"));
            Reject(new string(' ', CommunityCatalog.MaxBytes + 1));

            var games = new List<CalendarPlugin>();
            var first = PluginManager.MergePlugin(games, CalendarPlugin.Import(sample.Plugin.Export()));
            var repeat = PluginManager.MergePlugin(games, CalendarPlugin.Import(sample.Plugin.Export()));
            Check(games.Count == 1 && first == repeat && first.Feeds.Count == 1, "no duplicate subscription");
            Check(first.Feeds[0].Id != sample.Plugin.Feeds[0].Id, "fresh IDs");
            var another = Read(valid.Replace(url, "https://example.org/more.ics")).Entries.Single().Plugin;
            PluginManager.MergePlugin(games, another);
            Check(first.Feeds.Count == 2 && first.Feeds[1].Name == "Example feed 2", "distinct source names");
            bool blocked = false;
            try { PluginManager.MergePlugin(games, Read(valid.Replace("Global", "JP")).Entries[0].Plugin); }
            catch (InvalidDataException) { blocked = true; }
            Check(blocked && first.Feeds.Count == 2 && first.Region == "Global", "region mismatch");
            var existing = Read(valid.Replace("\"Name\":\"Example game\"", "\"Id\":\"genshin\"").Replace("Global", "CN"));
            Check(!existing.Entries[0].Plugin.Custom, "built-in extensions");

            for (int i = 0; i < 21; i++)
                first.Feeds.Add(new PluginFeed { Name = "Old " + i, Address = "https://example.org/old-" + i });
            var overflow = Read(valid.Replace(url, "https://example.org/extra.ics")).Entries.Single().Plugin;
            overflow.Feeds.Add(new PluginFeed { Name = "New", Address = "https://example.org/two.ics" });
            blocked = false;
            try { PluginManager.MergePlugin(games, overflow); }
            catch (InvalidDataException) { blocked = true; }
            Check(blocked && first.Feeds.Count == 23, "reject overflow before changing existing sources");
            Console.WriteLine("COMMUNITY_CATALOG_OK entries=" + bundled.Entries.Count);
        }
    }
}
