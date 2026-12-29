using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

namespace LittleCountdown
{
    // Only built-in IDs can select a URL or a cache file. Never search by a user's game name.
    internal sealed class GameIconCache
    {
        private sealed class Entry
        {
            internal readonly Uri Url;
            internal readonly string Alias;
            internal Task<BitmapSource> ImageTask;
            internal DateTime RetryAfter;

            internal Entry(string url, string alias = null)
            {
                Url = PluginIO.WebUri(url);
                Alias = alias;
            }
        }

        // Request PNG from GameKee for WebP artwork so no extra Windows codec is needed.
        private readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>
        {
            { GameIds.Genshin, new Entry("https://upload-bbs.mihoyo.com/game/ys/app_icon.png") },
            { GameIds.Zzz, new Entry("https://upload-bbs.mihoyo.com/game/zzz/app_icon.png") },
            { GameIds.StarRail, new Entry("https://fastcdn.mihoyo.com/static-resource-v2/2025/09/10/0351427c49938a725f7833cd6c055934_927338370489644741.png") },
            { GameIds.WutheringWaves, new Entry("https://mc.kurogames.com/favicon.ico") },
            { GameIds.Arknights, new Entry("https://rescdn.imtxwy.com/ak/images/icon-1024.png") },
            { GameIds.Endfield, new Entry("https://cdnimg-v2.gamekee.com/wiki2.0/images/w_200/h_200/50248/103682/2026/0/12/412224.png", "zmd") },
            { GameIds.BlueArchive, new Entry("https://webcnstatic.yostar.net/ba_cn_web/prod/web/favicon.png") },
            { "silverpalace", new Entry("https://www.silverpalace.cn/apple-touch-icon.png") },
            { "azurpromilia", new Entry("https://cdnimg-v2.gamekee.com/wiki2.0/pro/215/images/w_270/h_270/236746/2026/10/25/11848777mwvre4p6.webp?imageMogr2/format/png", "azur") },
            { "epic7", new Entry("https://cdnimg-v2.gamekee.com/wiki2.0/images/w_176/h_176/215/4408/2024/5/25/344333.jpg", "epic7") },
            { "bh3", new Entry("https://upload-bbs.mihoyo.com/game/bh3/app_icon.png") },
            { "nte", new Entry("https://cdnimg-v2.gamekee.com/wiki2.0/images/w_180/h_180/50442/772168/2025/6/9/105585.png", "yh") },
            { "xtlr", new Entry("https://cdnimg-v2.gamekee.com/wiki2.0/pro/50580/images/w_192/h_192/471499/2026/10/13/24660506mweq2bpp.png", "stellasora") },
            { "infinitynikki", new Entry("https://assets.nuanpaper.com/nikkiweb/infinitynikki/infinitynikkihomecn/_next/static/media/favicon.64b648e9.ico") },
            { "gf2", new Entry("https://gf2-cn.cdn.sunborngame.com/website/official_zf/mobile/image/logo.png") },
            { "pgr", new Entry("https://cdnimg-v2.gamekee.com/wiki2.0/images/w_270/h_270/215/40405/2023/11/25/208706.webp?imageMogr2/format/png", "zspms") },
            { "hyrz", new Entry("https://hyrz.qq.com/favicon.ico") },
            { "czn", new Entry("https://cdnimg-v2.gamekee.com/wiki2.0/images/w_240/h_240/50388/4408/2025/8/25/43935.webp?imageMogr2/format/png", "czn") },
            { "bd2", new Entry("https://cdnimg-v2.gamekee.com/wiki2.0/pro/215/images/w_240/h_240/497891/2026/11/9/55582711mxg2syrp.webp?imageMogr2/format/png", "zsca2") },
            { "nikke", new Entry("https://nikke-en.com/favicon.ico") },
        };

        internal static readonly Lazy<GameIconCache> Shared = new Lazy<GameIconCache>(() =>
            new GameIconCache(StorageService.ApplicationDirectory, PluginIO.Download));

        private readonly string directory;
        private readonly Func<Uri, int, string, byte[]> download;
        private readonly SemaphoreSlim slots = new SemaphoreSlim(4);

        internal GameIconCache(string dataDirectory, Func<Uri, int, string, byte[]> download)
        {
            directory = Path.Combine(dataDirectory, "GameIcons");
            this.download = download;
        }

        internal Task<BitmapSource> GetAsync(string id)
        {
            Entry entry;
            if (id == null || !entries.TryGetValue(id, out entry)) return Task.FromResult<BitmapSource>(null);
            lock (entry)
            {
                // Share one frozen image between the list, details and timeline, including in-flight loads.
                if (entry.ImageTask == null || (entry.ImageTask.IsCompleted && entry.ImageTask.Result == null &&
                    DateTime.UtcNow >= entry.RetryAfter))
                    entry.ImageTask = Task.Run(async delegate
                    {
                        await slots.WaitAsync().ConfigureAwait(false);
                        try { return ReadOrDownload(id, entry); }
                        catch (Exception)
                        {
                            entry.RetryAfter = DateTime.UtcNow.AddMinutes(1);
                            return null;
                        }
                        finally { slots.Release(); }
                    });
                return entry.ImageTask;
            }
        }

        private BitmapSource ReadOrDownload(string id, Entry entry)
        {
            string path = Path.Combine(directory, id + ".png");
            if (File.Exists(path))
            {
                try { return PluginIO.Decode(PluginIO.ReadFile(path, 131072)); }
                catch (Exception) { /* Replace a partial or corrupt thumbnail on the next successful download. */ }
            }

            BitmapSource image = PluginIO.Decode(download(entry.Url, 2097152, entry.Alias));
            try
            {
                Directory.CreateDirectory(directory);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(image));
                using (var file = File.Create(path)) encoder.Save(file);
            }
            catch (Exception) { /* Read-only cache: the in-memory image still works. */ }
            return image;
        }
    }
}
