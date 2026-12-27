using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;

namespace LittleCountdown
{
    public sealed class GameKeeWeeklyProvider : GameEventProvider
    {
        public string Id { get { return "week-gamekee"; } }
        public bool Supports(string game) { return game == "nikke" || game == "epic7" || game == "czn" || game == "xtlr"; }
        public List<GameEvent> FetchEvents(string game, GameEventFetchOptions options)
        {
            string server = options == null ? "Global" : options.Server;
            if (!Supports(game) || !GameServerOptions.ForGame(game).Contains(server))
                throw new GameProviderException(GameProviderErrorKind.ProviderUnavailable,Id,"该区服没有 GameKee 周历。");
            var headers = new Dictionary<string,string> { { "Game-Alias",game == "xtlr" ? "stellasora" : game } };
            string json = GameEventHttp.Get("https://www.gamekee.com/v1/wiki/indexV2",9000,Id,headers);
            return Parse(game,server,json);
        }

        internal static List<GameEvent> Parse(string game,string server,string json)
        {
            string region = game == "epic7" ? "32" : game == "xtlr" ? "132" :
                game == "czn" ? (server == "CN" ? "129" : "104") : server == "CN" ? "34" : "19";
            var serializer = new JavaScriptSerializer { MaxJsonLength = 8388608 };
            var index = serializer.Deserialize<WeeklyIndex>(json);
            var rows = (index == null || index.data == null ? new List<Module>() : index.data)
                .Where(m=>m.module!=null && m.module.name=="活动周历" && m.list is IDictionary<string,object> && ((IDictionary<string,object>)m.list).ContainsKey(region))
                .SelectMany(m=>serializer.ConvertToType<List<Row>>(((IDictionary<string,object>)m.list)[region]))
                .Where(r=>r.is_del==0 && r.end_at>0 && r.end_at<2147483647 && !string.IsNullOrWhiteSpace(r.title) &&
                    (server=="CN" ? (r.pub_area??"").Split(',').Contains("国服") : r.pub_area=="国际服" || r.pub_area=="外服"))
                .Select(r=>new { id=r.id, title=r.title, start=r.begin_at, end=r.end_at, url=r.link_url, description=r.description,
                    category=r.title.Contains("召唤") || r.title.Contains("UP") ? "banner" : "event" }).ToArray();
            if (rows.Length==0) throw new GameProviderException(GameProviderErrorKind.NoData,"week-gamekee","周历暂无对应区服的活动。");
            return PluginFeedReader.Parse(serializer.Serialize(rows),"json",null,null,null,null,game,server,"week-gamekee",
                "https://www.gamekee.com/"+(game=="xtlr"?"stellasora":game)+"/",DateTime.Now);
        }
        private class WeeklyIndex { public List<Module> data {get;set;} }
        private class Module { public Info module {get;set;} public object list {get;set;} }
        private class Info { public string name {get;set;} }
        private class Row
        {
            public string id { get;set; }
            public string title { get;set; }
            public string pub_area { get;set; }
            public string link_url { get;set; }
            public string description { get;set; }
            public long begin_at { get;set; }
            public long end_at { get;set; }
            public int is_del { get;set; }
        }
    }
}
