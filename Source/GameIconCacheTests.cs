using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LittleCountdown
{
    internal static class GameIconCacheTests
    {
        private static void Check(bool ok, string message)
        {
            if (!ok) throw new Exception("Game icons: " + message);
        }

        internal static void Run()
        {
            string root = Path.Combine(Path.GetTempPath(), "GameCalendar-icons-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                // Exercise the real decoder without network access or third-party artwork.
                byte[] png;
                using (var buffer = new MemoryStream())
                {
                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(128,128,96,96,
                        PixelFormats.Bgra32,null,new byte[128*128*4],128*4)));
                    encoder.Save(buffer);
                    png = buffer.ToArray();
                }
                int calls = 0;
                var cache = new GameIconCache(root, (url,limit,alias) =>
                {
                    Interlocked.Increment(ref calls);
                    Check(url.Scheme == "https" && url.IsDefaultPort && limit <= 2097152, "download bounds");
                    Check(url.Host.EndsWith(".gamekee.com") == !string.IsNullOrEmpty(alias), "GameKee alias");
                    return png;
                });
                Check(cache.GetAsync("../unknown").Result == null && calls == 0, "unknown ID");
                var first = GameIds.BuiltIn.Select(cache.GetAsync).ToArray();
                for (int i = 0; i < first.Length; i++)
                {
                    var image = first[i].Result;
                    Check(image != null && image.IsFrozen && image.PixelWidth == 96, GameIds.BuiltIn[i]);
                    Check(cache.GetAsync(GameIds.BuiltIn[i]).Result == image, "share image");
                }
                Check(calls == first.Length, "one request per ID");
                var offline = new GameIconCache(root, delegate { calls++; throw new IOException(); });
                Check(GameIds.BuiltIn.All(id => offline.GetAsync(id).Result != null) && calls == first.Length, "offline restart");

                var game = new CalendarPlugin { Id = GameIds.Genshin, LogoPng = Convert.ToBase64String(png) };
                Check(!PluginDialog.UseDefaultIcon(game) && ((Border)PluginDialog.GameIcon(game,23)).Background is ImageBrush, "manual image");
                game.ShortLabel = "GS";
                Check(!PluginDialog.UseDefaultIcon(game) && ((TextBlock)((Border)PluginDialog.GameIcon(game,23)).Child).Text == "GS", "manual text");
                game.ShortLabel = game.LogoPng = null;
                Check(PluginDialog.UseDefaultIcon(game) && !PluginDialog.UseDefaultIcon(CalendarPlugin.New("原神")), "restore and custom game");

                string file = Path.Combine(root, "GameIcons", game.Id + ".png");
                File.WriteAllText(file, "corrupt");
                var unavailable = new GameIconCache(root, delegate { calls++; throw new IOException(); });
                Check(unavailable.GetAsync(game.Id).Result == null && unavailable.GetAsync(game.Id).Result == null &&
                    calls == first.Length + 1, "failure cooldown");
                var repair = new GameIconCache(root, delegate { return png; });
                Check(repair.GetAsync(game.Id).Result != null && PluginIO.Decode(File.ReadAllBytes(file)).PixelWidth == 96, "repair");
                var readOnly = new GameIconCache(file, delegate { return png; });
                Check(readOnly.GetAsync(game.Id).Result != null, "cache write failure");
                Console.WriteLine("GAME_ICON_TESTS_OK games=" + first.Length);
            }
            finally { Directory.Delete(root,true); }
        }
    }
}
