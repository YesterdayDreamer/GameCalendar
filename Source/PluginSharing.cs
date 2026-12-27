using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace LittleCountdown
{
    internal sealed class IconTextDialog : PluginDialog
    {
        public string Value { get; private set; }

        public IconTextDialog(CalendarPlugin item) : base("文字图标", 380, 205)
        {
            MinWidth = 280;
            MinHeight = 195;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            var root = new StackPanel { Margin = new Thickness(20,16,20,12) };
            root.Children.Add(Label("输入一到两个字，留空恢复原图或默认简称。"));
            var input = Field(item.ShortLabel ?? item.IconText(), "图标文字", 16);
            root.Children.Add(input);
            var cancel = ActionButton("取消", () => DialogResult = false);
            cancel.IsCancel = true;
            var save = ActionButton("应用", delegate {
                Value = CalendarPlugin.NormalizeLabel(input.Text);
                DialogResult = true;
            }, true);
            save.IsDefault = true;
            var actions = Row(cancel, save);
            actions.HorizontalAlignment = HorizontalAlignment.Right;
            root.Children.Add(actions);
            Content = root;
            Loaded += delegate { input.Focus(); input.SelectAll(); };
        }
    }

    internal sealed class SharePluginDialog : PluginDialog
    {
        public string Json { get; private set; }

        internal static CalendarPlugin Selection(CalendarPlugin plugin, IEnumerable<string> feedIds, bool includeImage)
        {
            var selected = new HashSet<string>(feedIds);
            var copy = plugin.Copy();
            copy.Feeds.RemoveAll(f => !selected.Contains(f.Id) || PluginIO.LocalPathSyntax(f.Address));
            if (!includeImage) copy.LogoPng = null;
            if (copy.Feeds.Count == 0 && (copy.Custom ||
                (string.IsNullOrWhiteSpace(copy.ShortLabel) && string.IsNullOrEmpty(copy.LogoPng))))
                throw new InvalidDataException("请选择要分享的公开订阅。自定义游戏至少需要一个网络订阅。");
            return copy;
        }

        public SharePluginDialog(CalendarPlugin plugin) : base("导出插件", 560, 478)
        {
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            var root = new DockPanel { Margin = new Thickness(22,18,16,16) };
            var head = new StackPanel();
            head.Children.Add(Label(plugin.Title, 18));
            head.Children.Add(Label("只导出你勾选的订阅，包含完整网址和字段映射。请先核实路径和参数里没有私人令牌。本地文件不会导出。", 13, "#795437"));
            DockPanel.SetDock(head, Dock.Top);
            root.Children.Add(head);
            var subscriptions = new List<CheckBox>();
            var includeImage = new CheckBox { Content = "包含自选图片", IsChecked = false,
                Visibility = string.IsNullOrEmpty(plugin.LogoPng) ? Visibility.Collapsed : Visibility.Visible,
                VerticalAlignment = VerticalAlignment.Center };
            var cancel = ActionButton("取消", () => DialogResult = false);
            cancel.IsCancel = true;
            var save = ActionButton("选择保存位置", delegate {
                var ids = subscriptions.Where(c=>c.IsChecked == true).Select(c=>(string)c.Tag);
                Json = Selection(plugin, ids, includeImage.IsChecked == true).Export();
                DialogResult = true;
            }, true);
            var bottom = Pair(includeImage, Row(cancel, save));
            bottom.Margin = new Thickness(0,12,0,0);
            DockPanel.SetDock(bottom, Dock.Bottom);
            root.Children.Add(bottom);
            var list = new StackPanel();
            list.Children.Add(Label("包含游戏名称和区服" + (string.IsNullOrEmpty(plugin.ShortLabel) ? "" : "，文字图标为「"+plugin.ShortLabel+"」"), 12));
            foreach (var source in plugin.Feeds)
            {
                if (PluginIO.LocalPathSyntax(source.Address))
                {
                    list.Children.Add(Card(Label(source.Name + "    本地文件 · 已排除", 12, "#687A82")));
                    continue;
                }
                var uri = PluginIO.WebUri(source.Address);
                var check = new CheckBox { Tag = source.Id, IsChecked = false, Content = source.Name };
                subscriptions.Add(check);
                var group = new StackPanel();
                group.Children.Add(check);
                group.Children.Add(Label(uri.Host + (uri.Query.Length + uri.Fragment.Length > 0 ?
                    "    含网址参数，请仔细核对" : ""), 12, "#765C43"));
                group.Children.Add(new Expander { Header = "核对完整地址", Content = Label(source.Address, 12) });
                list.Children.Add(Card(group));
            }
            root.Children.Add(new ScrollViewer { VerticalScrollBarVisibility=ScrollBarVisibility.Auto, Content=list });
            Content = root;
        }
    }
}
