using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LittleCountdown
{
    internal sealed class CommunityDialog : PluginDialog
    {
        // A refresh lasts for this run only. It never alters installed subscriptions.
        private static CommunityCatalog online;
        private CommunityCatalog catalog;
        private readonly TextBlock status;
        private readonly TextBox filter;
        private readonly ListBox list;
        private readonly ScrollViewer details;
        private readonly Button install, refresh;
        internal CalendarPlugin SelectedPlugin { get; private set; }

        internal CommunityDialog() : base("社区插件", 816, 600)
        {
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            catalog = online ?? CommunityCatalog.Bundled();
            var endpoint = CommunityCatalog.Endpoint(ReleaseUpdates.Owner);
            var root = new DockPanel { Margin = new Thickness(20, 16, 14, 16) };
            var text = new StackPanel();
            text.Children.Add(Label("社区插件", 20));
            status = Label("", 12, "#637386");
            text.Children.Add(status);
            refresh = ActionButton("刷新目录", () => Reload(endpoint));
            refresh.IsEnabled = endpoint != null;
            refresh.ToolTip = endpoint == null ? "此构建没有配置在线目录" : endpoint.AbsoluteUri;
            var header = Pair(text, refresh);
            header.Margin = new Thickness(0, 0, 0, 10);
            DockPanel.SetDock(header, Dock.Top);
            root.Children.Add(header);

            var cancel = ActionButton("取消", () => DialogResult = false);
            cancel.IsCancel = true;
            install = ActionButton("确认安装", Confirm, true);
            var footer = Pair(Label("新来源默认关闭。安装后勾选需要的来源和「在日历中显示」，再保存并同步。", 12, "#637386"),
                Row(cancel, install));
            footer.Margin = new Thickness(0, 10, 0, 0);
            DockPanel.SetDock(footer, Dock.Bottom);
            root.Children.Add(footer);

            var side = new DockPanel { Width = 218, Margin = new Thickness(0, 0, 14, 0) };
            filter = Field("", "搜索游戏、区服或来源", 60);
            var finder = new StackPanel();
            finder.Children.Add(Label("搜索游戏、区服或来源", 12));
            finder.Children.Add(Pair(filter, ActionButton("清空", () => filter.Clear())));
            DockPanel.SetDock(finder, Dock.Top);
            side.Children.Add(finder);
            list = new ListBox { Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                HorizontalContentAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 6, 0, 0) };
            ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
            side.Children.Add(list);
            DockPanel.SetDock(side, Dock.Left);
            root.Children.Add(side);
            details = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            root.Children.Add(details);
            Content = root;
            filter.TextChanged += delegate { Rebuild(); };
            list.SelectionChanged += delegate { ShowEntry(); };
            status.Text = Caption() + (endpoint == null ? "    此版本仅使用内置目录" : "    刷新目录会访问 GitHub");
            Rebuild();
        }

        private string Caption()
        {
            return (online == null ? "内置目录" : "在线目录") + "    " + catalog.Entries.Count + " 个插件    " +
                catalog.Entries.Sum(e => e.Plugin.Feeds.Count) + " 个来源";
        }

        private async void Reload(Uri endpoint)
        {
            if (endpoint == null || !refresh.IsEnabled) return;
            refresh.IsEnabled = install.IsEnabled = false;
            status.Text = "正在从 GitHub 读取目录…";
            try
            {
                var updated = await Task.Run(() => CommunityCatalog.Download(endpoint));
                if (!IsVisible) return;
                catalog = online = updated;
                status.Text = Caption() + "    本次运行有效，已安装的订阅保持不变";
                Rebuild();
            }
            catch (Exception)
            {
                status.Text = "刷新失败，已保留当前目录。请检查网络或稍后再试。";
            }
            finally
            {
                refresh.IsEnabled = true;
                install.IsEnabled = list.SelectedItem != null;
            }
        }

        private void Rebuild()
        {
            var selected = Current;
            list.Items.Clear();
            foreach (var entry in catalog.Entries.Where(e => e.Matches(filter.Text.Trim())))
            {
                CalendarPlugin p = entry.Plugin;
                var label = Label(p.Title);
                label.TextWrapping = TextWrapping.NoWrap;
                label.TextTrimming = TextTrimming.CharacterEllipsis;
                label.Width = 146;
                var lines = new StackPanel { Margin = new Thickness(10, 0, 0, 0) };
                lines.Children.Add(label);
                lines.Children.Add(Label(GameServerOptions.GetDisplayName(p.Region) + "   ·   " + p.Feeds.Count + " 个来源", 12, "#677887"));
                var row = new ListBoxItem { Tag = entry, ToolTip = p.Title, Content = Row(GameIcon(p, 32), lines),
                    Padding = new Thickness(6, 4, 2, 4) };
                System.Windows.Automation.AutomationProperties.SetName(row, p.Title);
                list.Items.Add(row);
                if (selected != null && p.Title == selected.Plugin.Title && p.Region == selected.Plugin.Region)
                    list.SelectedItem = row;
            }
            if (list.Items.Count == 0) ShowEntry();
            else if (list.SelectedItem == null) list.SelectedIndex = 0;
            else list.ScrollIntoView(list.SelectedItem);
        }

        private CommunityCatalog.Entry Current
        {
            get { return list.SelectedItem == null ? null : (CommunityCatalog.Entry)((ListBoxItem)list.SelectedItem).Tag; }
        }

        private void ShowEntry()
        {
            var entry = Current;
            install.IsEnabled = entry != null && (refresh.IsEnabled || CommunityCatalog.Endpoint(ReleaseUpdates.Owner) == null);
            if (entry == null)
            {
                details.Content = Card(Label("没有匹配的插件，请换个关键词。"));
                return;
            }
            var p = entry.Plugin;
            var body = new StackPanel();
            body.Children.Add(Label(p.Title + "    ·    " + GameServerOptions.GetDisplayName(p.Region), 17));
            body.Children.Add(Label(entry.Description));
            body.Children.Add(Label("社区项目    " + entry.Project, 12, "#446E70"));
            body.Children.Add(Label("点「测试并预览」会访问对应订阅地址。请确认来源可信。", 12, "#795437"));
            foreach (var source in p.Feeds)
            {
                var feed = source;
                var card = new StackPanel();
                var result = Label("", 12, "#526778");
                Button test = null;
                test = ActionButton("测试并预览", delegate {
                    Test(test, result, new PluginProvider(p.Id, feed), p.Id, p.Region);
                });
                var name = Label(feed.Name + "    ·    " + feed.Format.ToUpperInvariant());
                card.Children.Add(Pair(name, test));
                card.Children.Add(Label(PluginIO.WebUri(feed.Address).AbsoluteUri, 12, "#536879"));
                card.Children.Add(result);
                body.Children.Add(Card(card));
            }
            details.Content = body;
            details.ScrollToTop();
        }

        private void Confirm()
        {
            if (Current == null) return;
            // A second install always receives independent IDs, including after removal.
            SelectedPlugin = CalendarPlugin.Import(Current.Plugin.Export());
            DialogResult = true;
        }
    }
}
