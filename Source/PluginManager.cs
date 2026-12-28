using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LittleCountdown
{
    internal sealed class PluginManager : PluginDialog
    {
        private readonly GameEventService service;
        private readonly List<CalendarPlugin> games = new List<CalendarPlugin>();
        private readonly Dictionary<string,HashSet<string>> choices = new Dictionary<string,HashSet<string>>();
        private readonly HashSet<string> enabled;
        private readonly TextBox filter;
        private readonly ListBox list;
        private readonly ScrollViewer panel;
        private readonly TextBlock summary;
        private CalendarPlugin current;
        private bool loading;
        public List<CalendarPlugin> Plugins {get;private set;}
        public Dictionary<string,string> Sources {get;private set;}
        public List<string> EnabledGames {get;private set;}
        public PluginManager(GameEventService events, IEnumerable<string> selected,IDictionary<string,string> selections)
            : base("游戏与插件",882,676)
        {
            service=events;
            enabled=new HashSet<string>(selected);
            foreach(string id in GameIds.AllGames)
            {
                var p=CalendarCatalog.Find(id);
                games.Add(p==null ? new CalendarPlugin{Id=id} : p.Copy());
                string selection; selections.TryGetValue(id,out selection);
                choices[id]=new HashSet<string>(GameEventSourceOptions.ParseSelection(id,selection));
            }
            var root=new DockPanel {Margin=new Thickness(22,16,16,18)};
            var head=new StackPanel();
            head.Children.Add(Label("游戏与插件",21));
            summary=Label("",12,"#6B7782"); head.Children.Add(summary);
            var tools=Pair(head,Row(ActionButton("社区插件",Browse),ActionButton("导入插件",Import),ActionButton("＋ 添加游戏",NewGame,true)));
            tools.Margin=new Thickness(0,0,0,11);DockPanel.SetDock(tools,Dock.Top);root.Children.Add(tools);
            var cancel=ActionButton("取消",delegate { DialogResult=false; });cancel.IsCancel=true;
            var bottom=Pair(Label("保存后自动同步。停用游戏可保留订阅和设置。",12,"#637386"),
                Row(cancel,ActionButton("保存并同步",Apply,true)));
            bottom.Margin=new Thickness(0,14,0,0);DockPanel.SetDock(bottom,Dock.Bottom);root.Children.Add(bottom);
            var side=new DockPanel{Width=213,Margin=new Thickness(0,0,16,0)};
            filter=Field("","按名称查找游戏",36);
            filter.TextChanged+=delegate{if (!loading) RebuildList();};
            var search=Pair(filter,ActionButton("清空",delegate{filter.Clear();}));
            var finder=new StackPanel();finder.Children.Add(Label("查找游戏",12));finder.Children.Add(search);
            DockPanel.SetDock(finder,Dock.Top);side.Children.Add(finder);
            list=new ListBox { BorderThickness=new Thickness(0), Background=Brushes.Transparent,
                HorizontalContentAlignment=HorizontalAlignment.Stretch,Margin=new Thickness(0,5,0,0) };
            ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
            list.SelectionChanged+=delegate{
                if(loading)return;
                var selectedItem=list.SelectedItem as ListBoxItem;
                if(selectedItem==null)return;
                current=(CalendarPlugin)selectedItem.Tag;
                ShowGame();panel.ScrollToTop();
            };
            side.Children.Add(list);
            DockPanel.SetDock(side,Dock.Left);root.Children.Add(side);
            panel=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
            root.Children.Add(panel);Content=root;
            current=games.FirstOrDefault(p=>enabled.Contains(p.Id))??games[0];
            RebuildList(); ShowGame();
        }
        private void RebuildList(bool clearFilter=false)
        {
            loading=true;
            if(clearFilter)filter.Clear();
            list.Items.Clear();
            summary.Text=GameIds.BuiltIn.Length+" 款内置游戏     "+games.Count(p=>p.Custom)+" 款自定义     已启用 "+enabled.Count+" 款";
            foreach(var p in games)
            {
                string title=string.IsNullOrWhiteSpace(p.Title)?"新游戏":p.Title;
                string query=filter.Text.Trim();
                if(query.Length>0 && title.IndexOf(query,StringComparison.OrdinalIgnoreCase)<0 && p.Id.IndexOf(query,StringComparison.OrdinalIgnoreCase)<0)continue;
                var label=Label(title,13);label.TextWrapping=TextWrapping.NoWrap;label.TextTrimming=TextTrimming.CharacterEllipsis;
                label.Margin=new Thickness(8,0,2,0);label.Width=119;label.ToolTip=title;
                var mark=Label(enabled.Contains(p.Id)?"●":"○",12,enabled.Contains(p.Id)?"#35766A":"#929CA3");
                var row=new ListBoxItem{Tag=p,Content=Row(GameIcon(p,26),label,mark),Padding=new Thickness(6,7,2,7),ToolTip=title};
                System.Windows.Automation.AutomationProperties.SetName(row,title);
                list.Items.Add(row);
                if(p==current){list.SelectedItem=row;list.ScrollIntoView(row);}
            }
            loading=false;
        }
        private void ShowGame()
        {
            var p=current;
            var body=new StackPanel();
            var title=new StackPanel{ Margin=new Thickness(14,0,0,0) };
            var icon=GameIcon(p,54);
            var meta=Label((p.Custom?"自定义游戏":"内置游戏")+"   ·   "+GameServerOptions.GetDisplayName(p.Region),12,"#6B7782");
            if(p.Custom)
            {
                var name=Field(p.Name,"游戏名称",36); name.Width=194;
                name.TextChanged+=delegate{
                    p.Name=name.Text.Trim();
                    var row=VisualTreeHelper.GetParent(icon) as StackPanel;
                    if(row!=null && string.IsNullOrEmpty(p.LogoPng)) {row.Children.Remove(icon); icon=GameIcon(p,54); row.Children.Insert(0,icon);}
                    RebuildList();
                };
                title.Children.Add(name);
                if(string.IsNullOrEmpty(p.Name)) name.Loaded+=delegate{name.Focus();};
                meta.Text="自定义游戏   ·   上方填写游戏名";
            }
            else title.Children.Add(Label(p.Title,18));
            title.Children.Add(meta);
            var on=new CheckBox { Content="在日历中显示",IsChecked=enabled.Contains(p.Id),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0) };
            on.Click+=delegate{if(on.IsChecked==true)enabled.Add(p.Id);else enabled.Remove(p.Id);RebuildList();};
            var details=new StackPanel();
            details.Children.Add(Pair(Row(icon,title),on));
            var actions=new WrapPanel{Margin=new Thickness(0,12,0,0)};
            actions.Children.Add(ActionButton("搜图标 / 网址",delegate{
                var search=new PluginLogoSearch(p.Title){Owner=this};
                if(search.ShowDialog()==true){p.LogoPng=search.LogoPng; p.ShortLabel=null; RefreshGame();}
            }));
            actions.Children.Add(ActionButton("本地图片",delegate{
                var open=new Microsoft.Win32.OpenFileDialog {Filter="游戏图标|*.png;*.jpg;*.jpeg;*.ico"};
                if(open.ShowDialog(this)==true){p.LogoPng=PluginIO.Thumbnail(PluginIO.ReadFile(open.FileName,4194304)); p.ShortLabel=null; RefreshGame();}
            }));
            actions.Children.Add(ActionButton("文字图标",delegate{
                var editor=new IconTextDialog(p){Owner=this};
                if(editor.ShowDialog()==true){p.ShortLabel=editor.Value;RefreshGame();}
            }));
            if(!string.IsNullOrWhiteSpace(p.LogoPng) || !string.IsNullOrEmpty(p.ShortLabel))
                actions.Children.Add(ActionButton("恢复默认",delegate{p.LogoPng=null;p.ShortLabel=null;RefreshGame();}));
            string[] servers=GameServerOptions.ForGame(p.Id);
            if(servers.Length>1)
            {
                var region=new ComboBox {ItemsSource=servers.Select(GameServerOptions.GetDisplayName).ToList(),SelectedIndex=Array.IndexOf(servers,p.Region),
                    Width=124,Height=31,VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(2,2,6,2),ToolTip="切换区服。自定义订阅需自行填写对应区服的地址。"};
                region.SelectionChanged+=delegate{
                    if(region.SelectedIndex<0)return;
                    p.Server=servers[region.SelectedIndex];
                    var ids=GameEventSourceOptions.BuiltIns(p.Id,p.Region);
                    // Custom URLs may be regional. After a change ask the user to reselect them.
                    choices[p.Id].RemoveWhere(s=>!ids.Contains(s));
                    if(choices[p.Id].Count==0)choices[p.Id].UnionWith(ids);
                    ShowGame();
                };
                actions.Children.Add(region);
            }
            details.Children.Add(actions);
            if (p.Custom) details.Children.Add(Label("留空时用游戏简称生成图标。订阅地址需与所选区服一致。",12,"#677887"));
            body.Children.Add(Card(details));
            var h=Pair(Label("信息源",16),Row(ActionButton("全选",delegate{
                choices[p.Id].UnionWith(GameEventSourceOptions.BuiltIns(p.Id,p.Region));
                choices[p.Id].UnionWith(p.Feeds.Select(f=>f.Id));ShowGame();
            }),ActionButton("＋ 添加信息源",delegate{EditFeed(p,null);},true)));
            h.Margin=new Thickness(0,14,0,3);body.Children.Add(h);
            body.Children.Add(Label("可多选，重复活动会按游戏、区服、期次和截止节点合并。",12,"#677887"));
            foreach(var id in GameEventSourceOptions.BuiltIns(p.Id,p.Region)) body.Children.Add(FeedCard(p,id,null));
            foreach(var f in p.Feeds) body.Children.Add(FeedCard(p,f.Id,f));
            if(p.Custom && p.Feeds.Count==0) body.Children.Add(Card(Label("点击「添加信息源」，粘贴 ICS 或 JSON 订阅地址，也可以选择本地日历文件。",13,"#65778C")));
            var extra=new WrapPanel{Margin=new Thickness(0,10,0,0)};
            if (p.Feeds.Count>0 || !string.IsNullOrEmpty(p.LogoPng) || !string.IsNullOrEmpty(p.ShortLabel)) extra.Children.Add(ActionButton("导出插件",delegate{Export(p);}));
            if(p.Custom)extra.Children.Add(ActionButton("移除游戏",delegate{
                if(MessageBox.Show(this,"移除这款游戏及它的订阅？本地源文件会保留。","移除游戏",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
                games.Remove(p);choices.Remove(p.Id);enabled.Remove(p.Id);current=games[0];RebuildList(true);ShowGame();
            }));
            body.Children.Add(extra);panel.Content=body;
        }
        private void RefreshGame(){ RebuildList();ShowGame(); }
        private FrameworkElement FeedCard(CalendarPlugin p,string id,PluginFeed feed)
        {
            var box=new StackPanel();
            var name=feed==null?GameEventSourceOptions.GetDisplayName(id):feed.Name;
            var chosen=new CheckBox{Content=new TextBlock{Text=name,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=190},ToolTip=name,
                IsChecked=choices[p.Id].Contains(id),VerticalAlignment=VerticalAlignment.Center};
            chosen.Click+=delegate{ if(chosen.IsChecked==true) choices[p.Id].Add(id); else choices[p.Id].Remove(id); };
            var buttons=Row();
            var info=Label(service.Report(p.Id,p.Region,id),12,"#677887");
            if(info.Text.Contains("失败")) info.Foreground=Ink("#AD5345");
            if(info.Text=="") info.Text=feed==null ? Description(id) : "自定义订阅   ·   "+feed.Format.ToUpperInvariant();
            Button test=null;
            test=ActionButton("测试",delegate{ Test(test,info,feed==null?service.Provider(p.Id,id):new PluginProvider(p.Id,feed),p.Id,p.Region); });
            buttons.Children.Add(test);
            if(feed!=null)
            {
                buttons.Children.Add(ActionButton("编辑",delegate{EditFeed(p,feed);}));
                buttons.Children.Add(ActionButton("移除",delegate{p.Feeds.Remove(feed);choices[p.Id].Remove(id);ShowGame();}));
            }
            box.Children.Add(Pair(chosen,buttons));
            if(feed!=null)
            {
                Uri endpoint;
                string display=PluginIO.LocalPathSyntax(feed.Address) ? Path.GetFileName(feed.Address) :
                    Uri.TryCreate(feed.Address,UriKind.Absolute,out endpoint) ? endpoint.Host : "请编辑订阅地址";
                var link=Label(display,12,"#627080");
                box.Children.Add(link);
            }
            box.Children.Add(info);
            return Card(box);
        }
        private static string Description(string id)
        {
            switch(id)
            {
                case "gamecal": return "活动、版本与卡池   ·   GameCal 汇总及详情";
                case "sra-activity": return "活动日程   ·   StarRailAssistant 公共接口";
                case "endfield-akedata": return "游戏配置中的开放时间与截止节点";
                case "arknights-prts": return "PRTS 活动记录   ·   含历史日程";
                case "bluearchive-gamekee": return "GameKee 活动周历与招募卡池";
                case "week-gamekee": return "GameKee 近期活动周历";
                case "arknights-anything-ics": return "社区 ICS 日历";
                default:return "游戏官方公告";
            }
        }
        private void EditFeed(CalendarPlugin p,PluginFeed old)
        {
            var editor=new FeedEditor(p,old){Owner=this};
            if(editor.ShowDialog()!=true)return;
            var feed=editor.Value;
            if(old==null){p.Feeds.Add(feed);choices[p.Id].Add(feed.Id);}
            else
            {
                // A different URL or field mapping must not inherit stale entries from the previous subscription.
                if(old.Address!=feed.Address || old.Format!=feed.Format || old.ItemsPath!=feed.ItemsPath ||
                    old.TitleField!=feed.TitleField || old.StartField!=feed.StartField || old.EndField!=feed.EndField)
                {
                    feed.Id=new PluginFeed().Id;
                    if(choices[p.Id].Remove(old.Id)) choices[p.Id].Add(feed.Id);
                }
                p.Feeds[p.Feeds.IndexOf(old)]=feed;
            }
            ShowGame();
        }
        private void NewGame()
        {
            var item=CalendarPlugin.New("");games.Add(item); enabled.Add(item.Id);
            choices[item.Id]=new HashSet<string>();current=item;RebuildList(true);ShowGame();panel.ScrollToTop();
        }
        private void Import()
        {
            var open=new Microsoft.Win32.OpenFileDialog{Filter="游戏日历插件|*.json"};
            if(open.ShowDialog(this)!=true)return;
            var item=CalendarPlugin.Import(Encoding.UTF8.GetString(PluginIO.ReadFile(open.FileName,262144)).TrimStart('\uFEFF'));
            AddPlugin(item);
        }
        private void Browse()
        {
            var browser=new CommunityDialog {Owner=this};
            if(browser.ShowDialog()==true) AddPlugin(browser.SelectedPlugin);
        }
        private void AddPlugin(CalendarPlugin item)
        {
            var target=MergePlugin(games,item);
            if(!choices.ContainsKey(target.Id)) choices[target.Id]=new HashSet<string>();
            current=target;RebuildList(true);ShowGame();panel.ScrollToTop();
            MessageBox.Show(this,"已读取「"+target.Title+"」并跳过重复订阅。新订阅默认未勾选。勾选来源和「在日历中显示」，再点「保存并同步」即可使用。","游戏与插件",MessageBoxButton.OK,MessageBoxImage.Information);
        }
        internal static CalendarPlugin MergePlugin(List<CalendarPlugin> games,CalendarPlugin item)
        {
            var target=games.FirstOrDefault(x=>x.Id==item.Id || string.Equals(x.Title,item.Title,StringComparison.OrdinalIgnoreCase));
            if(target==null){games.Add(item);target=item;}
            else
            {
                if(target.Region!=item.Region && item.Feeds.Count!=0)
                    throw new InvalidDataException("插件与「"+target.Title+"」当前区服不一致，请先在游戏页切换到"+GameServerOptions.GetDisplayName(item.Region)+"。");
                if (target.Feeds.Count+item.Feeds.Count(f=>!target.Feeds.Any(t=>t.Signature==f.Signature))>24)
                    throw new InvalidDataException("合并后超过 24 个订阅，请先移除不需要的来源。");
                foreach (var feed in item.Feeds)
                {
                    if (target.Feeds.Any(f=>f.Signature==feed.Signature)) continue;
                    string name=feed.Name.Length>30?feed.Name.Substring(0,30):feed.Name;
                    int n=2;
                    while(target.Feeds.Any(f=>string.Equals(f.Name,feed.Name,StringComparison.OrdinalIgnoreCase)))feed.Name=name+" "+(n++);
                    target.Feeds.Add(feed);
                }
                if(string.IsNullOrEmpty(target.LogoPng) && string.IsNullOrEmpty(target.ShortLabel))
                {
                    target.LogoPng=item.LogoPng;
                    target.ShortLabel=item.ShortLabel;
                }
            }
            return target;
        }
        private void Export(CalendarPlugin p)
        {
            var preview=new SharePluginDialog(p){Owner=this};
            if(preview.ShowDialog()!=true)return;
            string json=preview.Json;
            var save=new Microsoft.Win32.SaveFileDialog{Filter="游戏日历插件|*.json",FileName="calendar-plugin.json"};
            if(save.ShowDialog(this)==true)File.WriteAllText(save.FileName,json,new UTF8Encoding(false));
        }
        private void Apply()
        {
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var p in games)
            {
                try
                {
                    p.Validate(false);
                    if(!names.Add(p.Title))throw new InvalidDataException("游戏名称重复，请直接为已有游戏添加信息源。");
                    if(choices[p.Id].Count==0 && enabled.Contains(p.Id))
                        throw new InvalidDataException("请为「"+p.Title+"」勾选至少一个可信信息源，或取消「在日历中显示」。");
                }
                catch {current=p;RebuildList(true);ShowGame();throw;}
            }
            Plugins=games.Where(p=>p.Custom || p.Feeds.Count>0 || !string.IsNullOrEmpty(p.LogoPng) || !string.IsNullOrEmpty(p.ShortLabel) || p.Region!=GameServerOptions.ForGame(p.Id)[0]).ToList();
            Sources=games.ToDictionary(p=>p.Id,p=>string.Join(",",choices[p.Id]));
            EnabledGames=games.Where(p=>enabled.Contains(p.Id)).Select(p=>p.Id).ToList();
            DialogResult=true;
        }
    }
}
