using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;

namespace LittleCountdown
{
    internal static class PluginTests
    {
        private static void Check(bool test, string message) { if (!test) throw new Exception(message); }
        public static void Run()
        {
            PluginFeedTests.Run();
            GameIconCacheTests.Run();
            Check(GameIds.BuiltIn.Select(id=>new CalendarPlugin { Id=id }.IconText()).Distinct().Count() == GameIds.BuiltIn.Length, "distinct fallback icons");
            bool tooLong=false;
            try { CalendarPlugin.NormalizeLabel("一二三"); } catch(InvalidDataException) { tooLong=true; }
            Check(tooLong, "short labels fit the icon");
            var draft = CalendarPlugin.New("测试游戏");
            var custom = new PluginFeed { Name = "日程", Address = "webcal://example.org/calendar.ics" };
            draft.Feeds.Add(custom);
            string temp = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var extra = new CalendarPlugin { Id = GameIds.Genshin };
                extra.Feeds.Add(new PluginFeed { Name = "补充公告", Address = "https://example.org/events.json" });
                CalendarCatalog.Publish(new[] {draft, extra});
                Check(GameIds.AllGames.Contains(draft.Id) && GameIds.GetDisplayName(draft.Id) == draft.Name, "game discovery");
                Check(GameEventSourceOptions.DefaultForGame(draft.Id) == "", "new subscriptions require opt-in");
                Check(GameEventSourceOptions.NormalizeSelection(draft.Id,"deleted-feed")=="", "never enable a replacement without confirmation");
                Check(GameEventSourceOptions.NormalizeSelection(draft.Id,custom.Id)==custom.Id, "explicit custom source");
                Check(GameEventSourceOptions.ForGame("genshin").Contains(extra.Feeds[0].Id), "built-in extension");
                Check(!GameEventSourceOptions.DefaultForGame("genshin").Contains(extra.Feeds[0].Id), "no implicit activation");
                Check(GameEventSourceOptions.NormalizeSelection("starrail","gamecal") == "gamecal", "honor manual selection");
                Check(GameEventSourceOptions.NormalizeSelection("bluearchive","bluearchive-gamekee") == "bluearchive-gamekee", "server sources");
                Check(GameEventSourceOptions.GetDisplayName(custom.Id) == "日程", "source display name");
                Check(GameEventSourceOptions.ExpandLegacyDefault("arknights","arknights-prts").Contains("arknights-official"), "preset upgrade");
                Check(GameEventSourceOptions.ExpandLegacyDefault("arknights","arknights-anything-ics")=="arknights-anything-ics", "custom sources kept");
                Check(GameEventSourceOptions.NormalizeSelection("arknights","arknights-prts")=="arknights-prts", "can select the original preset after upgrade");
                Check(GameEventSourceOptions.BuiltIns("nikke","CN").SequenceEqual(new[]{"week-gamekee"}), "region-specific feed");
                Check(!GameEventSourceOptions.BuiltIns("bluearchive","Global").Contains("bluearchive-official"), "no CN news on global");
                Check(PluginIO.WebUri(custom.Address).Scheme == "https", "webcal");
                var copy = CalendarPlugin.Import(draft.Export());
                Check(copy.Name == draft.Name && copy.Feeds.Single().Address == custom.Address && copy.Feeds.Single().Id != custom.Id, "portable copy");
                draft.ShortLabel="测";
                draft.LogoPng="unshared";
                draft.Feeds.Add(new PluginFeed { Name="private", Address="https://example.org/demo?token=test-value" });
                var exported=SharePluginDialog.Selection(draft,new[]{custom.Id},false).Export();
                Check(!exported.Contains("test-value") && !exported.Contains("unshared") &&
                    CalendarPlugin.Import(exported).ShortLabel=="测" && draft.Feeds.Count==2,"selective share");
                draft.LogoPng=null;
                draft.Feeds.RemoveAt(1);
                foreach (string bad in new[] { "file:///C:/data.json", "http://example.com/", "https://u:p@host/path", "https://127.0.0.1/x", @"\\server\dir\x.json", "https://[::1]/x", "javascript:alert(1)" })
                {
                    bool blocked = false;
                    try { PluginIO.WebUri(bad); } catch (Exception) { blocked = true; }
                    Check(blocked, "unsafe resource " + bad);
                }
                File.WriteAllText(temp, "[{\"title\":\"临时活动\",\"end\":\"2030-01-01T15:00:00+08:00\"}]");
                custom.Address = temp;
                Check(new PluginProvider(draft.Id, custom).FetchEvents(draft.Id, new GameEventFetchOptions()).Single().Title == "临时活动", "local data");
                bool rejected = false;
                try { CalendarPlugin.Import(draft.Export()); } catch(Exception) { rejected = true; }
                Check(rejected, "untrusted plugin cannot load local files");
                CalendarCatalog.Publish(null);
                Check(!GameIds.AllGames.Contains(draft.Id) && !GameEventSourceOptions.ForGame("genshin").Contains(extra.Feeds[0].Id), "removal");
            }
            finally { CalendarCatalog.Publish(null); if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}
