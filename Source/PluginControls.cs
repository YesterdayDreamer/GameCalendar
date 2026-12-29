using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LittleCountdown
{
    internal class PluginDialog : Window
    {
        protected static SolidColorBrush Ink(string s) { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(s)); }
        protected static TextBlock Label(string text,double size=13,string color="#354658")
        {
            return new TextBlock { Text=text, FontSize=size, Foreground=Ink(color), VerticalAlignment=VerticalAlignment.Center,
                TextWrapping=TextWrapping.Wrap, FontWeight=FontWeights.Normal, Margin=new Thickness(0,3,0,3) };
        }
        protected static Button ActionButton(string text, Action click, bool accent=false)
        {
            var b = new Button {Content=text,Padding=new Thickness(11,6,11,6),MinHeight=31,FontSize=13,
                Margin=new Thickness(0,2,6,2),Background=Ink(accent?"#426F6A":"#EBEFF1"),
                BorderThickness=new Thickness(0),Cursor=Cursors.Hand,Foreground=Ink(accent?"#FFFFFF":"#344B61")};
            var border=new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.CornerRadiusProperty,new CornerRadius(7));
            border.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Button.BackgroundProperty));
            border.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Button.PaddingProperty));
            var content=new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
            content.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
            border.AppendChild(content);
            b.Template = new ControlTemplate(typeof(Button)){VisualTree=border};
            b.MouseEnter+=delegate{b.Opacity=0.77;}; b.MouseLeave+=delegate{b.Opacity=b.IsEnabled?1:.55;};
            b.IsEnabledChanged+=delegate{b.Opacity=b.IsEnabled?1:.55;};
            b.Click += delegate { try { click(); } catch(Exception ex) { MessageBox.Show(Window.GetWindow(b)??Application.Current.MainWindow,ex.Message,"游戏日历",MessageBoxButton.OK,MessageBoxImage.Information); } };
            return b;
        }
        protected static TextBox Field(string value,string help="",int max=180)
        {
            var f=new TextBox {Text=value??"",MaxLength=max,Padding=new Thickness(8,5,8,5),FontSize=13,
                VerticalContentAlignment=VerticalAlignment.Center,BorderBrush=Ink("#D5DDDF"),Background=Ink("#FFFFFF"),
                Foreground=Ink("#28394C"),MinHeight=32,Margin=new Thickness(0,3,6,4)};
            if(help.Length>0){f.ToolTip=help; System.Windows.Automation.AutomationProperties.SetName(f,help);}
            return f;
        }
        protected static StackPanel Row(params UIElement[] children)
        {
            var row = new StackPanel {Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
            foreach(var child in children)row.Children.Add(child);
            return row;
        }
        protected static DockPanel Pair(UIElement left, UIElement right)
        {
            var row=new DockPanel();
            DockPanel.SetDock(right,Dock.Right); row.Children.Add(right); row.Children.Add(left);
            return row;
        }
        protected static Border Card(UIElement content)
        {
            return new Border {Background=Brushes.White,Margin=new Thickness(0,3,6,4), CornerRadius=new CornerRadius(10),
                BorderThickness=new Thickness(1),BorderBrush=Ink("#E6E4DB"),Padding=new Thickness(13,9,7,9),Child=content};
        }
        protected PluginDialog(string title,double width,double height)
        {
            Title=title;Width=Math.Min(SystemParameters.WorkArea.Width,width);Height=Math.Min(SystemParameters.WorkArea.Height,height);
            MinWidth=Math.Min(Width,Math.Max(width-100,430));MinHeight=Math.Min(Height,455);
            WindowStartupLocation=WindowStartupLocation.CenterScreen; Topmost=true; ShowInTaskbar=false;
            Background=Ink("#FAF8F3"); Foreground=Ink("#2C3C50"); FontFamily=new FontFamily("Microsoft YaHei UI");
            FontSize=13; FontWeight=FontWeights.Normal;UseLayoutRounding=true;
        }
        protected static void Test(Button button,TextBlock status,GameEventProvider provider,string game,string server)
        {
            button.IsEnabled=false;
            status.Text="正在读取活动…";
            status.Foreground=Ink("#526778");
            Task.Factory.StartNew(delegate {
                if (provider == null) throw new InvalidOperationException("没有找到该信息源。");
                var events=provider.FetchEvents(game,new GameEventFetchOptions{Server=server});
                return GameEventNormalizer.Normalize(events,game,provider.Id,string.Empty,DateTime.Now)
                    .Where(e=>e.Server==server).OrderBy(e=>e.EndAt ?? DateTime.MaxValue).ToList();
            }).ContinueWith(task=>{
                var error=task.Exception==null ? null : task.Exception.GetBaseException();
                button.Dispatcher.BeginInvoke(new Action(delegate {
                    button.IsEnabled=true;
                    if(error!=null){ status.Text="测试失败   "+error.Message; status.Foreground=Ink("#A45246"); return; }
                    List<GameEvent> current = task.Result.Where(e=>!e.EndAt.HasValue || e.EndAt.Value>=DateTime.Now).ToList();
                    status.Foreground=Ink("#376D64");
                    status.Text=string.Format("读取 {0} 条，未截止 {1} 条",task.Result.Count,current.Count);
                    foreach(var e in current.Take(3)) status.Text+="\n"+ (e.EndAt.HasValue?e.EndAt.Value.ToString("M.d HH:mm"):"时间待定")+"   "+e.Title;
                }));
            });
        }

        public static Color Tint(string game)
        {
            string[] colors={"#E5B9A9","#B5CBCD","#C6C2DD","#B5CEB1","#DFC49F","#C8BCD0","#A6C6DB","#D6B1C3","#9BC9BC","#B1C3E4"};
            uint hash=0; foreach(char c in game??"")hash=unchecked(hash*31+c);
            return (Color)ColorConverter.ConvertFromString(colors[hash%colors.Length]);
        }
        internal static bool UseDefaultIcon(CalendarPlugin item)
        {
            return !item.Custom && string.IsNullOrEmpty(item.ShortLabel) && string.IsNullOrEmpty(item.LogoPng)
                && GameIds.BuiltIn.Contains(item.Id);
        }

        private static void AttachDefaultIcon(Border border, CalendarPlugin item)
        {
            // Creating controls (including in offline tests) must not start network requests.
            CancellationTokenSource lifetime = null;
            border.Unloaded += delegate { if (lifetime != null) lifetime.Cancel(); };
            border.Loaded += async delegate
            {
                if (border.Child == null || !UseDefaultIcon(item)) return;
                if (lifetime != null) lifetime.Cancel();
                var visible = lifetime = new CancellationTokenSource();
                try
                {
                    while (!visible.IsCancellationRequested && UseDefaultIcon(item))
                    {
                        var image = await GameIconCache.Shared.Value.GetAsync(item.Id);
                        if (visible.IsCancellationRequested || !UseDefaultIcon(item)) return;
                        if (image != null)
                        {
                            border.Background = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
                            border.Child = null;
                            return;
                        }
                        // A failed request leaves the initials in place, including during offline startup.
                        await Task.Delay(TimeSpan.FromMinutes(5), visible.Token);
                    }
                }
                catch (OperationCanceledException) { }
                finally
                {
                    if (lifetime == visible) lifetime = null;
                    visible.Dispose();
                }
            };
        }

        public static FrameworkElement GameIcon(CalendarPlugin item,double size)
        {
            BitmapSource bitmap=null;
            if(string.IsNullOrEmpty(item.ShortLabel) && !string.IsNullOrEmpty(item.LogoPng))
                try { bitmap=PluginIO.Decode(Convert.FromBase64String(item.LogoPng)); } catch { }
            if(bitmap==null && !item.Custom && string.IsNullOrEmpty(item.ShortLabel))
            {
                using (Stream stream = typeof(PluginDialog).Assembly.GetManifestResourceStream("GameFilter."+item.Id))
                {
                    if(stream!=null) try{
                        var image=new BitmapImage();image.BeginInit();image.StreamSource=stream;image.CacheOption=BitmapCacheOption.OnLoad;
                        image.DecodePixelWidth=96;image.EndInit();image.Freeze();bitmap=image;
                    } catch { }
                }
            }
            var border=new Border{Width=size,Height=size,CornerRadius=new CornerRadius(Math.Round(size*0.25)),VerticalAlignment=VerticalAlignment.Center};
            if(bitmap!=null) border.Background=new ImageBrush(bitmap){ Stretch=Stretch.UniformToFill };
            else
            {
                string initials=item.IconText();
                var text=Label(initials,Math.Round(size*0.39),"#263B52");text.Margin=new Thickness(0);text.HorizontalAlignment=HorizontalAlignment.Center;
                border.Background=new SolidColorBrush(Tint(item.Id));border.Child=text;
                if (UseDefaultIcon(item)) AttachDefaultIcon(border, item);
            }
            return border;
        }
    }

    internal sealed class FeedEditor : PluginDialog
    {
        private readonly TextBox name,address,path,title,start,end;
        private readonly ComboBox format;
        private readonly PluginFeed original;
        public PluginFeed Value {get;private set;}
        public FeedEditor(CalendarPlugin game,PluginFeed source) : base(source==null?"添加信息源":"编辑信息源",570,630)
        {
            original=source??new PluginFeed();
            WindowStartupLocation=WindowStartupLocation.CenterOwner;
            var root=new DockPanel {Margin=new Thickness(24,16,18,20)};
            var form=new StackPanel();
            form.Children.Add(Label(Title+"   ·   "+game.Title,19));
            form.Children.Add(Label("支持公开的 ICS 日历、JSON 活动接口，或电脑上的日历文件。",12,"#627080"));
            form.Children.Add(Label("来源名称"));
            name=Field(original.Name,"例如 官方活动日历",36);form.Children.Add(name);
            form.Children.Add(Label("订阅地址或文件"));
            address=Field(original.Address,"https://… 或 webcal://…",4096);
            var browse=ActionButton("选文件",delegate{
                var open=new Microsoft.Win32.OpenFileDialog{Filter="活动日历|*.ics;*.json"};
                if(open.ShowDialog(this)==true){address.Text=open.FileName;if(name.Text.Trim()=="") name.Text=Path.GetFileNameWithoutExtension(open.FileName);}
            });
            form.Children.Add(Pair(address,browse));
            form.Children.Add(Label("格式"));
            format=new ComboBox{ ItemsSource=new[]{"自动识别","ICS 日历","JSON 活动列表"},Height=32,Margin=new Thickness(0,3,6,8),
                VerticalContentAlignment=VerticalAlignment.Center, SelectedIndex=original.Format=="ics"?1:original.Format=="json"?2:0};
            form.Children.Add(format);
            var fields=new StackPanel{Margin=new Thickness(8,4,0,5)};
            path=Field(original.ItemsPath,"data.events"); title=Field(original.TitleField,"title"); start=Field(original.StartField,"start");end=Field(original.EndField,"end");
            foreach(var pair in new[]{new {Key="列表路径",Box=path},new {Key="标题字段",Box=title},new {Key="开始字段",Box=start},new {Key="截止字段",Box=end}})
            {
                var label=Label(pair.Key,12);label.Width=76;var line=new DockPanel();line.Children.Add(label);line.Children.Add(pair.Box);fields.Children.Add(line);
            }
            var expander=new Expander{Header="JSON 字段映射   ·   留空时自动识别",Content=fields,
                IsExpanded=new[]{path,title,start,end}.Any(f=>f.Text.Length>0),Margin=new Thickness(0,4,0,5)};
            form.Children.Add(expander);
            form.Children.Add(Label("例如列表填 data.events，标题填 name，截止填 times.end。支持 ISO 日期和 Unix 秒、毫秒。ICS 请使用有明确结束时间的单次日程。",12,"#637386"));
            form.Children.Add(Label("仅添加信任的来源。订阅地址会随设置保存在本机。",12,"#776A58"));
            var status=Label("测试可预览最近 3 条未截止活动。",12,"#526778");
            form.Children.Add(Card(status));
            Button test=null; test=ActionButton("测试并预览",delegate{Test(test,status,new PluginProvider(game.Id,Read()),game.Id,game.Region);});
            var cancel=ActionButton("取消",delegate{DialogResult=false;});cancel.IsCancel=true;
            var save=ActionButton("确定",delegate{Value=Read(); DialogResult=true;},true);
            var buttons=Pair(Row(test),Row(cancel,save));DockPanel.SetDock(buttons,Dock.Bottom);root.Children.Add(buttons);
            root.Children.Add(new ScrollViewer{Content=form,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            Content=root;
        }
        private PluginFeed Read()
        {
            PluginFeed f=original.Copy();
            f.Address=address.Text.Trim();f.Name=name.Text.Trim();
            if(f.Name=="" && f.Address!="") f.Name=PluginIO.LocalPath(f.Address)? Path.GetFileNameWithoutExtension(f.Address) : PluginIO.WebUri(f.Address).Host;
            f.Format=new[]{"auto","ics","json"}[format.SelectedIndex];
            f.ItemsPath=path.Text.Trim(); f.TitleField=title.Text.Trim();f.StartField=start.Text.Trim(); f.EndField=end.Text.Trim();
            f.Validate(false);
            return f;
        }
    }
}
