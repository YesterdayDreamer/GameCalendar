using System.Collections.Generic;
using System.Linq;

namespace LittleCountdown
{
    // The calendar extends the shared feed engine with extra games and user subscriptions.
    internal static class GameEventExtensions
    {
        internal static object Version { get { return CalendarCatalog.Version; } }
        internal static string Server(string game) { return CalendarCatalog.Server(game); }
        internal static string[] Servers(string game)
        {
            if (game == "nikke" || game == "czn") return new[] { "Global", "CN" };
            if (game == "epic7") return new[] { "Global" };
            if (game == GameIds.BlueArchive || (game != null && game.StartsWith("game-"))) return GameServerOptions.AllServers;
            return SraActivityProvider.Servers(game) ?? new[] { "CN" };
        }
        internal static IEnumerable<GameEventProvider> Providers() { yield return new GameKeeWeeklyProvider(); }
        internal static GameEventProvider Find(string game, string id)
        {
            var feed = CalendarCatalog.Feeds(game).FirstOrDefault(f => f.Id == id);
            return feed == null ? null : new PluginProvider(game, feed);
        }
        internal static bool IsSubscription(GameEventProvider provider) { return provider is PluginProvider; }
        internal static IEnumerable<string> AdditionalGames
        {
            get { return new[] { "silverpalace", "azurpromilia", "epic7" }.Concat(SraActivityProvider.AdditionalGames); }
        }
        internal static IEnumerable<string> CustomGames { get { return CalendarCatalog.Games; } }
        internal static string CustomName(string game)
        {
            var plugin = CalendarCatalog.Find(game);
            return plugin != null && plugin.Custom ? plugin.Name : null;
        }
        internal static IEnumerable<string> Subscriptions(string game) { return CalendarCatalog.Feeds(game).Select(f => f.Id); }
        internal static string SourceName(string source) { return CalendarCatalog.SourceName(source); }
        internal static string SyncError { get { return "部分来源同步失败，可在「游戏与插件」中查看"; } }
    }
}
