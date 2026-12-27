using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LittleCountdown
{
    // A plugin is a data-only manifest. No assemblies, scripts or templated commands.
    [DataContract]
    public sealed class PluginFeed
    {
        [DataMember] public string Id = "feed-" + Guid.NewGuid().ToString("N");
        [DataMember] public string Name;
        [DataMember] public string Address;
        [DataMember] public string Format = "auto";
        [DataMember(EmitDefaultValue=false)] public string ItemsPath;
        [DataMember(EmitDefaultValue=false)] public string TitleField;
        [DataMember(EmitDefaultValue=false)] public string StartField;
        [DataMember(EmitDefaultValue=false)] public string EndField;
        internal string Signature { get { return Address + "\n" + ItemsPath + "\n" + TitleField + "\n" + StartField + "\n" + EndField; } }
        public PluginFeed Copy() { return (PluginFeed)MemberwiseClone(); }

        public void Validate(bool portable)
        {
            Name = (Name ?? "").Trim();
            Address = (Address ?? "").Trim();
            Format = string.IsNullOrWhiteSpace(Format) ? "auto" : Format.ToLowerInvariant();
            if (Name.Length == 0 || Name.Length > 36) throw new InvalidDataException("请填写 1 到 36 个字符的来源名称。");
            if (!new[]{"auto","ics","json"}.Contains(Format)) throw new InvalidDataException("支持 ICS 或 JSON 格式。");
            if (Address.Length > 4096 || Address.Length == 0) throw new InvalidDataException("请填写订阅地址或选择本地日历。");
            if (portable || !PluginIO.LocalPathSyntax(Address)) PluginIO.WebUri(Address);
            foreach (string path in new[]{ItemsPath,TitleField,StartField,EndField})
                if (path != null && path.Length > 180) throw new InvalidDataException("JSON 字段路径太长。");
        }
    }

    [DataContract]
    public sealed class CalendarPlugin
    {
        [DataMember] public string Id;
        [DataMember(EmitDefaultValue=false)] public string Name;
        [DataMember(EmitDefaultValue=false)] public string LogoPng;
        [DataMember(EmitDefaultValue=false)] public string ShortLabel;

        public static string NormalizeLabel(string value)
        {
            string text = (value ?? "").Trim();
            if (text.Length > 16 || text.Any(char.IsControl) ||
                new System.Globalization.StringInfo(text).LengthInTextElements > 2)
                throw new InvalidDataException("文字图标最多填写两个字。");
            return text.Length == 0 ? null : text;
        }

        public string IconText()
        {
            if (!string.IsNullOrWhiteSpace(ShortLabel)) return ShortLabel;
            if (Id == GameIds.StarRail) return "星铁";
            if (Id == "bh3") return "崩3";
            var title = new System.Globalization.StringInfo(string.IsNullOrWhiteSpace(Title) ? "游" : Title.Trim());
            return title.SubstringByTextElements(0, Math.Min(2, title.LengthInTextElements));
        }
        [DataMember(EmitDefaultValue=false)] public string Server;
        [DataMember] public List<PluginFeed> Feeds = new List<PluginFeed>();
        public bool Custom { get { return Id != null && Id.StartsWith("game-", StringComparison.Ordinal); } }
        public string Title { get { return Custom ? Name : GameIds.GetDisplayName(Id); } }
        public string Region { get { return GameServerOptions.ForGame(Id).Contains(Server) ? Server : GameServerOptions.ForGame(Id)[0]; } }
        public static CalendarPlugin New(string name) { return new CalendarPlugin { Id = "game-" + Guid.NewGuid().ToString("N"), Name = name }; }
        public CalendarPlugin Copy()
        {
            CalendarPlugin item = (CalendarPlugin)MemberwiseClone();
            item.Feeds = Feeds.Select(f => f.Copy()).ToList();
            return item;
        }
        public void Validate(bool portable)
        {
            ShortLabel = NormalizeLabel(ShortLabel);
            if (Custom && (string.IsNullOrWhiteSpace(Name) || Name.Length > 36)) throw new InvalidDataException("请填写 1 到 36 个字符的游戏名。");
            if (Feeds == null || Feeds.Count > 24) throw new InvalidDataException("每款游戏最多添加 24 个订阅。");
            if (Custom && Feeds.Count == 0) throw new InvalidDataException(Title + " 还没有信息源，请先添加一个订阅。");
            foreach (var f in Feeds)
            {
                if (f == null) throw new InvalidDataException("订阅内容不完整。");
                f.Validate(portable);
            }
            if (Feeds.Select(f=>f.Signature).Distinct().Count() != Feeds.Count)
                throw new InvalidDataException(Title + " 有重复订阅。");
            if (Feeds.Select(f=>f.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != Feeds.Count)
                throw new InvalidDataException(Title + " 的来源名称有重复。");
        }

        public string Export()
        {
            Validate(true);
            using (MemoryStream memory = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(CalendarPlugin)).WriteObject(memory, this);
                if (memory.Length > 256 * 1024) throw new InvalidDataException("插件超过 256 KB，请减少订阅或取消勾选图片。");
                return Encoding.UTF8.GetString(memory.ToArray());
            }
        }

        public static CalendarPlugin Import(string json)
        {
            if (json == null || json.Length > 256 * 1024) throw new InvalidDataException("插件文件过大。");
            CalendarPlugin item;
            using (MemoryStream memory = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                item = (CalendarPlugin)new DataContractJsonSerializer(typeof(CalendarPlugin)).ReadObject(memory);
            if (item == null) throw new InvalidDataException("请导入日历插件。普通 ICS 或 JSON 请用添加信息源。");
            if (!GameIds.BuiltIn.Contains(item.Id)) { item.Id = New("").Id; item.Name = (item.Name ?? "").Trim(); }
            item.Validate(true);
            foreach (var f in item.Feeds) f.Id = new PluginFeed().Id;
            if (!string.IsNullOrEmpty(item.LogoPng)) item.LogoPng = PluginIO.Thumbnail(Convert.FromBase64String(item.LogoPng));
            return item;
        }
    }

    internal static class CalendarCatalog
    {
        // UI edits use private copies. Each refresh sees an immutable catalog.
        private static volatile Dictionary<string, CalendarPlugin> active = new Dictionary<string, CalendarPlugin>();
        public static object Version { get { return active; } }
        public static void Publish(IEnumerable<CalendarPlugin> plugins)
        {
            var next = new Dictionary<string, CalendarPlugin>(StringComparer.OrdinalIgnoreCase);
            foreach (CalendarPlugin p in plugins ?? Enumerable.Empty<CalendarPlugin>())
            {
                if (p == null || p.Feeds == null || string.IsNullOrEmpty(p.Id) || (!p.Custom && !GameIds.BuiltIn.Contains(p.Id))) continue;
                next[p.Id] = p.Copy();
            }
            active = next;
        }
        public static IEnumerable<string> Games { get { return active.Values.Where(p=>p.Custom).Select(p=>p.Id); } }
        public static CalendarPlugin Find(string game)
        {
            CalendarPlugin p;
            return game != null && active.TryGetValue(game, out p) ? p : null;
        }
        public static string Server(string game) { var p = Find(game); return p != null ? p.Region : GameServerOptions.ForGame(game)[0]; }
        public static string SourceName(string id)
        {
            if (id == null || !id.StartsWith("feed-")) return null;
            var f = active.Values.SelectMany(p=>p.Feeds).FirstOrDefault(x=>x.Id==id);
            return f == null ? null : f.Name;
        }
        public static IEnumerable<PluginFeed> Feeds(string game)
        {
            var p = Find(game);
            return p == null ? Enumerable.Empty<PluginFeed>() : p.Feeds;
        }
    }

    public sealed class PluginProvider : GameEventProvider
    {
        private readonly string gameId;
        private readonly PluginFeed feed;
        public PluginProvider(string game, PluginFeed item) { gameId = game; feed = item.Copy(); }
        public string Id { get { return feed.Id; } }
        public bool Supports(string game) { return gameId == game; }
        public List<GameEvent> FetchEvents(string game, GameEventFetchOptions options)
        {
            if (!Supports(game)) throw new InvalidOperationException("此订阅不属于所选游戏。");
            feed.Validate(false);
            bool local = PluginIO.LocalPathSyntax(feed.Address);
            if (local && !PluginIO.LocalPath(feed.Address)) throw new IOException("本机文件所在的磁盘不可用，请重新选择文件。");
            byte[] bytes = local ? PluginIO.ReadFile(feed.Address, 4194304) : PluginIO.Download(PluginIO.WebUri(feed.Address),4194304);
            string content;
            using (var reader = new StreamReader(new MemoryStream(bytes), new UTF8Encoding(false, true), true)) content = reader.ReadToEnd();
            return PluginFeedReader.Parse(content, feed.Format, feed.ItemsPath, feed.TitleField, feed.StartField, feed.EndField,
                game, options == null ? "CN" : options.Server, Id, local ? "" : PluginIO.WebUri(feed.Address).AbsoluteUri, DateTime.Now);
        }
    }

    internal static class PluginIO
    {
        public static bool LocalPath(string path)
        {
            if (!LocalPathSyntax(path)) return false;
            return new DriveInfo(path.Substring(0,1)).DriveType == DriveType.Fixed;
        }
        public static bool LocalPathSyntax(string path)
        {
            if (string.IsNullOrEmpty(path) || !Regex.IsMatch(path, @"^[a-zA-Z]:[\\/]") || path.Substring(2).Contains(":")) return false;
            if (!new[]{".json",".ics"}.Contains(Path.GetExtension(path).ToLowerInvariant())) return false;
            return true;
        }
        public static Uri WebUri(string value)
        {
            Uri uri;
            value = (value ?? "").Trim();
            if (value.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase)) value = "https://" + value.Substring(9);
            if (!Uri.TryCreate(value, UriKind.Absolute, out uri) || uri.Scheme != Uri.UriSchemeHttps ||
                uri.IsLoopback || uri.UserInfo.Length > 0 || uri.HostNameType != UriHostNameType.Dns ||
                !uri.Host.TrimEnd('.').Contains(".") || uri.Host.TrimEnd('.').EndsWith(".local",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("请使用公开的 HTTPS 或 webcal 地址，不含用户名和密码。也可选本机的 .ics 或 .json 文件。");
            return uri;
        }
        private static byte[] Read(Stream input, int max, Stopwatch elapsed)
        {
            using (var memory = new MemoryStream())
            {
                var block = new byte[16384];
                int count;
                while ((count=input.Read(block,0,block.Length)) > 0)
                {
                    if (elapsed.Elapsed.TotalSeconds > 18) throw new TimeoutException("读取超时。");
                    if (memory.Length + count > max) throw new InvalidDataException("文件过大，最大 " + (max/1024) + " KB。");
                    memory.Write(block,0,count);
                }
                return memory.ToArray();
            }
        }
        public static byte[] ReadFile(string path,int max)
        {
            using (var file = new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
                return Read(file,max,Stopwatch.StartNew());
        }
        public static byte[] Download(Uri uri,int max,string gameAlias=null)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var elapsed = Stopwatch.StartNew();
            try
            {
                for(int i=0;i<4;i++)
                {
                    uri = WebUri(uri.AbsoluteUri);
                    var request = (HttpWebRequest)WebRequest.Create(uri);
                    request.UserAgent = "GameCalendar/0.3";
                    if (!string.IsNullOrEmpty(gameAlias) && uri.Host.EndsWith(".gamekee.com",StringComparison.OrdinalIgnoreCase))
                    {
                        request.Headers["Game-Alias"]=gameAlias;
                        request.Referer = "https://www.gamekee.com/" + Uri.EscapeDataString(gameAlias) + "/";
                    }
                    request.Timeout = request.ReadWriteTimeout = 8500;
                    request.AllowAutoRedirect = false;
                    request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                    Uri proxy;
                    if (Uri.TryCreate(Environment.GetEnvironmentVariable("HTTPS_PROXY"),UriKind.Absolute,out proxy))
                        request.Proxy = new WebProxy(proxy);
                    using (var response=(HttpWebResponse)request.GetResponse())
                    {
                        if ((int)response.StatusCode >= 300 && (int)response.StatusCode < 400)
                        {
                            uri = new Uri(uri,response.Headers["Location"]);
                            continue;
                        }
                        if (response.StatusCode != HttpStatusCode.OK) throw new InvalidDataException("来源没有返回内容。");
                        using (var stream=response.GetResponseStream()) return Read(stream,max,elapsed);
                    }
                }
                throw new InvalidDataException("重定向过多。");
            }
            catch(WebException e)
            {
                var response = e.Response as HttpWebResponse;
                string status = response == null ? e.Status.ToString() : "HTTP " + (int)response.StatusCode;
                if (response!=null) response.Close();
                throw new IOException("无法读取订阅或图标（" + status + "），请检查地址和网络。");
            }
        }

        public static BitmapSource Decode(byte[] bytes)
        {
            using (var stream=new MemoryStream(bytes))
            {
                var decoder=BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
                if (!(decoder is PngBitmapDecoder || decoder is JpegBitmapDecoder || decoder is IconBitmapDecoder))
                    throw new InvalidDataException("图标支持 PNG、JPG、ICO。");
                var frame=decoder.Frames.OrderByDescending(f=>f.PixelWidth).First();
                if (frame.PixelWidth > 4096 || frame.PixelHeight > 4096) throw new InvalidDataException("图片边长请控制在 4096 像素以内。");
                BitmapSource bitmap = frame;
                double scale=Math.Min(1,96.0/Math.Max(frame.PixelWidth,frame.PixelHeight));
                if(scale<1) bitmap = new TransformedBitmap(frame,new ScaleTransform(scale,scale));
                var output = new CachedBitmap(bitmap,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
                output.Freeze();
                return output;
            }
        }
        public static string Thumbnail(byte[] bytes)
        {
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(Decode(bytes)));
            using (var memory=new MemoryStream()) { encoder.Save(memory); return Convert.ToBase64String(memory.ToArray()); }
        }
        public static string SiteLogo(string url)
        {
            Uri site=WebUri(url);
            var icon=new Uri(site.GetLeftPart(UriPartial.Authority) + "/favicon.ico");
            if (url.StartsWith("webcal:",StringComparison.OrdinalIgnoreCase) || Regex.IsMatch(site.AbsolutePath, @"\.(json|ics)$",RegexOptions.IgnoreCase))
                site=icon;
            try
            {
                var bytes=Download(site,2097152);
                if(bytes.Length>3 && (bytes[0]==137 || bytes[0]==255 || bytes[0]==0)) return Thumbnail(bytes);
                string page=Encoding.UTF8.GetString(bytes);
                foreach (Match link in Regex.Matches(page,@"<link\b[^>]{1,1500}>",RegexOptions.IgnoreCase).Cast<Match>()
                    .Where(m=>Regex.IsMatch(m.Value,@"\brel\s*=\s*['""][^'""]*\bicon\b",RegexOptions.IgnoreCase))
                    .OrderByDescending(m=>m.Value.ToLowerInvariant().Contains("apple-touch")).Take(4))
                {
                    Match href=Regex.Match(link.Value,@"\bhref\s*=\s*['""]([^'""]+)",RegexOptions.IgnoreCase);
                    Uri candidate;
                    if (!href.Success || !Uri.TryCreate(site,WebUtility.HtmlDecode(href.Groups[1].Value),out candidate) ||
                        !string.Equals(candidate.Host,site.Host,StringComparison.OrdinalIgnoreCase) || candidate.AbsolutePath.EndsWith(".svg")) continue;
                    try { return Thumbnail(Download(candidate,2097152)); } catch { }
                }
            }
            catch { if (site==icon) throw; }
            return Thumbnail(Download(icon,2097152));
        }
    }
}
