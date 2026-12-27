using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LittleCountdown
{
    internal sealed class PluginLogoSearch : PluginDialog
    {
        private readonly TextBox query;
        private readonly ComboBox region;
        private readonly TextBlock status;
        private readonly TextBlock note;
        private readonly StackPanel matches = new StackPanel();
        private readonly HashSet<string> displayed = new HashSet<string>();
        private readonly ScrollViewer scroll;
        private readonly Button search;
        private volatile int request;
        public string LogoPng { get; private set; }

        public PluginLogoSearch(string gameName) : base("搜索游戏图标", 550, 580)
        {
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            var root = new DockPanel { Margin = new Thickness(23, 17, 17, 16) };
            var header = new StackPanel();
            header.Children.Add(Label("选择游戏图标", 19));
            header.Children.Add(Label("按游戏名查找，也可以直接粘贴官网或图片的 HTTPS 地址。", 12, "#617384"));
            query = Field(gameName, "游戏名、官网或图片地址", 2048);
            region = new ComboBox {
                ItemsSource = new[] { "GameKee", "国区开发者", "美区开发者", "日区开发者" }, SelectedIndex = 0,
                VerticalContentAlignment = VerticalAlignment.Center, Height = 32, Width = 110,
                Margin = new Thickness(0, 3, 6, 4)
            };
            System.Windows.Automation.AutomationProperties.SetName(region, "搜索来源");
            search = ActionButton("搜索", Begin, true);
            search.IsDefault = true;
            header.Children.Add(Pair(query, Row(region, search)));
            status = Label("", 12, "#617384");
            header.Children.Add(status);
            DockPanel.SetDock(header, Dock.Top);
            root.Children.Add(header);
            var cancel = ActionButton("取消", delegate { DialogResult = false; });
            cancel.IsCancel = true;
            note = Label("", 12, "#617384");
            var footer = Pair(note, cancel);
            DockPanel.SetDock(footer, Dock.Bottom);
            root.Children.Add(footer);
            scroll = new ScrollViewer { Content = matches, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            root.Children.Add(scroll);
            Content = root;
            query.TextChanged += delegate { Reset(); };
            region.SelectionChanged += delegate { Begin(); };
            Loaded += delegate
            {
                query.Focus();
                query.SelectAll();
                // A title imported from a manifest is not an instruction to open a URL.
                if (query.Text.Contains("://")) Reset();
                else Begin();
            };
            Closed += delegate { request++; };
        }

        private void Reset()
        {
            request++;
            matches.Children.Clear();
            displayed.Clear();
            scroll.ScrollToHome();
            region.IsEnabled = !query.Text.Contains("://");
            note.Text = !region.IsEnabled ? "只读取该地址的图片或网站图标。" : region.SelectedIndex == 0
                ? "先匹配内置图标和 GameKee 目录。\n没找到时可切换到开发者网站搜索。"
                : "将向 Apple 查询开发者网站。\n网站图标可能属于发行商，请核对后选用。";
            search.Content = region.IsEnabled ? "搜索" : "读取";
            search.IsEnabled = query.Text.Trim().Length != 0;
            status.Text = search.IsEnabled ? "按回车开始查找。" : "填写游戏名或地址即可查找。";
            status.Foreground = Ink("#617384");
        }

        private void Begin()
        {
            Reset();
            if (!search.IsEnabled) return;
            string term = query.Text.Trim();
            bool address = !region.IsEnabled;
            if (!address && term.Length > 80)
            {
                status.Text = "游戏名过长。输入网址时请包含 https://。";
                return;
            }
            int current = request;
            string country = new[] { "", "cn", "us", "jp" }[region.SelectedIndex];
            search.IsEnabled = false;
            status.Text = address ? "正在读取图标…" : "正在查找图标…";
            Task.Factory.StartNew(delegate
            {
                Action<Candidate> publish = item => Dispatcher.BeginInvoke(new Action(delegate {
                    if (current == request && displayed.Add(item.Png)) Append(item);
                }));
                if (address)
                {
                    Uri uri = PluginIO.WebUri(term);
                    publish(new Candidate { Name = uri.Host, Details = "手动地址", Png = PluginIO.SiteLogo(uri.AbsoluteUri) });
                    return;
                }
                if (country == "") foreach (var entry in Local(term)) publish(entry);
                if (current != request) return;
                var sites = country == "" ? GameKee(term) : Websites(term, country);
                Parallel.ForEach(sites, new ParallelOptions { MaxDegreeOfParallelism = 3 }, candidate =>
                {
                    if (current != request) return;
                    try
                    {
                        candidate.Png = candidate.Alias == null ? PluginIO.SiteLogo(candidate.Site) : WikiImage(candidate);
                        publish(candidate);
                    }
                    catch (Exception) { /* Other publishers may still have usable icons. */ }
                });
            }).ContinueWith(task => {
                var error = task.Exception == null ? null : task.Exception.GetBaseException();
                Dispatcher.BeginInvoke(new Action(delegate {
                    if (current != request) return;
                    search.IsEnabled = true;
                    if (displayed.Count > 0)
                        status.Text = "找到 " + displayed.Count + " 个图标" + (error != null ? "，部分网站暂时不可用。" : "，请选择一个。");
                    else
                    {
                        status.Foreground = Ink("#945346");
                        if (address) status.Text = "无法读取，请确认地址为公开的 HTTPS 网站或 PNG、JPG、ICO 图片。";
                        else if (error != null) status.Text = "在线搜索暂时不可用，请稍后重试或粘贴图片地址。";
                        else status.Text = "没找到可用图标。可换地区、尝试原名，或粘贴官网地址。";
                    }
                }));
            });
        }

        private void Append(Candidate item)
        {
            var icon = new Border {
                Width = 48, Height = 48, CornerRadius = new CornerRadius(10),
                Background = new ImageBrush(PluginIO.Decode(Convert.FromBase64String(item.Png))) { Stretch = Stretch.Uniform },
                Margin = new Thickness(0, 0, 13, 0)
            };
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var name = Label(item.Name, 14);
            var source = Label(item.Details, 12, "#607485");
            foreach (TextBlock line in new[] { name, source })
            {
                line.ToolTip = line.Text;
                line.TextWrapping = TextWrapping.NoWrap;
                line.TextTrimming = TextTrimming.CharacterEllipsis;
                text.Children.Add(line);
            }
            var choose = ActionButton("选用", delegate { LogoPng = item.Png; DialogResult = true; });
            System.Windows.Automation.AutomationProperties.SetName(choose, "选用 " + item.Name + " 的图标");
            var row = new DockPanel();
            row.Children.Add(icon);
            row.Children.Add(Pair(text, choose));
            matches.Children.Add(Card(row));
            status.Text = "已找到 " + displayed.Count + " 个图标，仍在查找…";
        }

        private sealed class Candidate
        {
            public string Name, Details, Site, Alias, Png;
        }

        private static IEnumerable<Candidate> Local(string term)
        {
            foreach (var id in GameIds.BuiltIn)
            {
                string name = GameIds.GetDisplayName(id);
                if (name.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0 &&
                    !id.Equals(term, StringComparison.OrdinalIgnoreCase)) continue;
                using (var stream = typeof(PluginLogoSearch).Assembly.GetManifestResourceStream("GameFilter." + id))
                {
                    if (stream == null) continue;
                    using (var buffer = new MemoryStream())
                    {
                        stream.CopyTo(buffer);
                        yield return new Candidate { Name = name, Details = "内置图标", Png = PluginIO.Thumbnail(buffer.ToArray()) };
                    }
                }
            }
        }

        private sealed class WikiList { public WikiEntry[] data { get; set; } }
        private sealed class WikiEntry
        {
            public string name { get; set; }
            public string alias { get; set; }
            public string icon { get; set; }
        }
        private static readonly object WikiLock = new object();
        private static WikiEntry[] directory;
        private static DateTime expires;
        private static string Key(string value)
        {
            return Regex.Replace((value ?? "").Normalize(NormalizationForm.FormKC).ToLowerInvariant(), @"[\s\p{P}]+", "");
        }

        private static List<Candidate> GameKee(string term)
        {
            string key = Key(term);
            if (key == "") return new List<Candidate>();
            // Download a public directory once per session and match the title locally.
            WikiEntry[] entries;
            lock (WikiLock)
            {
                if (directory == null || expires < DateTime.UtcNow)
                {
                    var uri = PluginIO.WebUri("https://www.gamekee.com/v1/game/list");
                    string json = Encoding.UTF8.GetString(PluginIO.Download(uri, 1048576, "www"));
                    var result = new JavaScriptSerializer().Deserialize<WikiList>(json);
                    if (result == null || result.data == null || result.data.Length == 0) throw new InvalidDataException();
                    directory = result.data;
                    expires = DateTime.UtcNow.AddMinutes(30);
                }
                entries = directory;
            }
            var list = new List<Candidate>();
            foreach (var game in entries.Where(x => x != null && !string.IsNullOrWhiteSpace(x.name) &&
                !string.IsNullOrWhiteSpace(x.icon) && !x.icon.Contains("index-icon-defualt") &&
                (Key(x.name).Contains(key) || Key(x.alias) == key))
                .OrderByDescending(x => Key(x.name) == key || Key(x.alias) == key).ThenBy(x => x.name.Length))
            {
                Uri url;
                string address = game.icon.StartsWith("//", StringComparison.Ordinal) ? "https:" + game.icon : game.icon;
                if (!Uri.TryCreate(address, UriKind.Absolute, out url) || url.Scheme != "https" ||
                    !url.Host.EndsWith(".gamekee.com", StringComparison.OrdinalIgnoreCase) ||
                    !url.IsDefaultPort || list.Any(x => x.Site == url.AbsoluteUri)) continue;
                list.Add(new Candidate { Name = game.name, Site = url.AbsoluteUri,
                    Alias = string.IsNullOrWhiteSpace(game.alias) ? "www" : game.alias,
                    Details = string.IsNullOrWhiteSpace(game.alias) ? "GameKee" : "GameKee  ·  " + game.alias });
                if (list.Count == 6) break;
            }
            return list;
        }

        private static string WikiImage(Candidate item)
        {
            byte[] bytes = PluginIO.Download(PluginIO.WebUri(item.Site), 2097152, item.Alias);
            if (bytes.Length < 12 || Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF" ||
                Encoding.ASCII.GetString(bytes, 8, 4) != "WEBP") return PluginIO.Thumbnail(bytes);
            // WPF uses the system WebP codec when installed. Keep the saved manifest PNG-only.
            using (var input = new MemoryStream(bytes))
            using (var output = new MemoryStream())
            {
                var decoder = BitmapDecoder.Create(input, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
                var frame = decoder.Frames[0];
                if (frame.PixelWidth > 1024 || frame.PixelHeight > 1024) throw new InvalidDataException();
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(frame));
                encoder.Save(output);
                return PluginIO.Thumbnail(output.ToArray());
            }
        }

        private sealed class Results { public Entry[] results { get; set; } }
        private sealed class Entry
        {
            public string trackName { get; set; }
            public string artistName { get; set; }
            public string sellerName { get; set; }
            public string sellerUrl { get; set; }
        }

        // Use the directory only to discover public publisher websites. The image comes
        // from the website itself. Never copy artwork from the App Store response.
        private static List<Candidate> Websites(string term, string country)
        {
            Uri api = PluginIO.WebUri("https://itunes.apple.com/search?country=" + country +
                "&media=software&entity=software&limit=6&term=" + Uri.EscapeDataString(term));
            var data = new JavaScriptSerializer().Deserialize<Results>(Encoding.UTF8.GetString(PluginIO.Download(api, 1048576)));
            if (data == null || data.results == null) throw new InvalidDataException();
            var hosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var list = new List<Candidate>();
            foreach (var item in data.results.Take(6))
            {
                if (item == null || string.IsNullOrWhiteSpace(item.sellerUrl)) continue;
                Uri url;
                try { url = PluginIO.WebUri(item.sellerUrl); }
                catch (InvalidDataException) { continue; }
                if (!url.IsDefaultPort || !hosts.Add(url.Host)) continue;
                list.Add(new Candidate { Name = item.trackName ?? term,
                    Details = url.Host + "  ·  " + (item.artistName ?? item.sellerName ?? "开发者网站"),
                    Site = url.GetLeftPart(UriPartial.Authority) + "/" });
            }
            return list;
        }
    }
}
