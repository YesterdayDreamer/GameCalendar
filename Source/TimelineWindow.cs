using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace LittleCountdown
{
    /// <summary>
    /// Screenshot-inspired calendar surface. The old list window remains in
    /// the project as a compatibility fallback, while this class is the one
    /// launched by Program for the current GameCalendar build.
    /// </summary>
    public sealed partial class CalendarTimelineWindow : Window
    {
        private readonly StorageService _storage;
        private readonly GameEventService _gameEvents;
        private readonly DesktopHost _desktopHost = new DesktopHost();
        private string[] _games;
        private bool _refreshAgain;
        private bool _editing;
        private readonly Dictionary<string, string> _servers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly string _settingsFile;
        private CalendarTimelineSettings _settings;
        private GameEventSyncSnapshot _snapshot;
        private DispatcherTimer _timer;
        private Border _surface;
        private StackPanel _content;
        private TextBlock _clockText;
        private TextBlock _titleText;
        private TextBlock _footerText;
        private TextBlock _summaryText;
        private TextBlock _stageText;
        private TextBlock _rangeText;
        private Button _refreshButton;
        private DateTime? _lastSyncAttempt;
        private Border _summaryPanel;
        private WrapPanel _gameFilterBar;
        private string _focusedGame;
        private TabControl _tabs;
        private StackPanel _listContent;
        private StackPanel _completedContent;
        private readonly List<Button> _headerButtons = new List<Button>();
        private readonly List<Thumb> _resizeThumbs = new List<Thumb>();
        private MenuItem _topmostMenu;
        private MenuItem _embeddedMenu;
        private MenuItem _lockedMenu;
        private MenuItem _autoStartMenu;
        private MenuItem _settingsMenu;
        private readonly List<MenuItem> _opacityMenus = new List<MenuItem>();
        private Forms.NotifyIcon _notifyIcon;
        private Forms.ToolStripMenuItem _trayShowItem;
        private Forms.ToolStripMenuItem _trayDesktopItem;
        private Forms.ToolStripMenuItem _trayAutoStartItem;
        private bool _refreshing;
        private bool _sizeRenderPending;
        private bool _dragCandidate;
        private Point _dragStart;
        private bool _reallyExit;

        public CalendarTimelineWindow() : this(new StorageService()) { }

        internal CalendarTimelineWindow(StorageService storage)
        {
            _storage = storage;
            _settingsFile = Path.Combine(_storage.DataDirectoryPath, "calendar-settings.json");
            _settings = LoadSettings();
            LoadCatalog();
            NormalizeSettings();

            Title = "游戏日历";
            Width = _settings.Width;
            Height = _settings.Height;
            MinWidth = 420;
            MinHeight = 460;
            MaxWidth = 1200;
            MaxHeight = 1300;
            Left = SafeLeft(_settings.Left, Width);
            Top = SafeTop(_settings.Top, Height);
            WindowStartupLocation = WindowStartupLocation.Manual;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = !_settings.Embedded && _settings.Topmost;
            Opacity = 1;
            FontFamily = new FontFamily("Microsoft YaHei UI");
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;

            _gameEvents = new GameEventService(_storage);
            _snapshot = _gameEvents.GetSnapshotForDisplay(SelectedGames(), _servers, SelectedSources());

            BuildUi();
            BuildContextMenu();
            ApplyAppearance();
            Loaded += OnLoaded;
            Closing += OnClosing;
            Closed += OnClosed;
            SizeChanged += OnSizeChanged;
            PreviewMouseLeftButtonDown += WindowPreviewMouseLeftButtonDown;
            PreviewMouseLeftButtonUp += WindowPreviewMouseLeftButtonUp;
            PreviewMouseMove += WindowPreviewMouseMove;
        }

        private void LoadCatalog()
        {
            CalendarCatalog.Publish(_settings.Plugins);
            _games = GameIds.AllGames;
            _servers.Clear();
            foreach (string game in _games) _servers[game] = CalendarCatalog.Server(game);
        }

        private void NormalizeSettings()
        {
            if (_settings == null) _settings = new CalendarTimelineSettings();
            if (_settings.EnabledGames == null)
                _settings.EnabledGames = new List<string>();
            _settings.EnabledGames = _settings.EnabledGames
                .Where(delegate(string game) { return _games.Any(delegate(string known) { return string.Equals(known, game, StringComparison.OrdinalIgnoreCase); }); })
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (string.IsNullOrWhiteSpace(_settings.Appearance)) _settings.Appearance = "Glass";
            if (string.IsNullOrWhiteSpace(_settings.BackgroundColor))
                _settings.BackgroundColor = string.Equals(_settings.Appearance, "Light", StringComparison.OrdinalIgnoreCase) ? "#F4F1EA" : "#1B2332";
            if (!_settings.BackgroundOpacity.HasValue || _settings.BackgroundOpacity.Value < 0 || _settings.BackgroundOpacity.Value > 1)
                _settings.BackgroundOpacity = 0.72;
            if (!_settings.CardOpacity.HasValue || _settings.CardOpacity.Value < 0 || _settings.CardOpacity.Value > 1)
                _settings.CardOpacity = 0.72;
            if (_settings.GameEventSources == null)
                _settings.GameEventSources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string game in _games)
            {
                string source;
                _settings.GameEventSources.TryGetValue(game, out source);
                if (_settings.SourceDefaultsVersion == 0) source = GameEventSourceOptions.ExpandLegacyDefault(game,source);
                _settings.GameEventSources[game] = GameEventSourceOptions.NormalizeSelection(game, source);
            }
            _settings.SourceDefaultsVersion = 1;
            if (!CalendarViewRules.Horizons.Contains(_settings.HorizonDays)) _settings.HorizonDays = 0;
            if (!CalendarViewRules.Filters.Contains(_settings.Category)) _settings.Category = "";
            _settings.ReminderHours = CalendarViewRules.ReminderHours.Intersect(_settings.ReminderHours ?? new List<int>()).ToList();
            _settings.MutedGames = (_settings.MutedGames ?? new List<string>()).Intersect(_games).ToList();
            if (_settings.SentReminders == null) _settings.SentReminders = new Dictionary<string,long>();
        }

        private double SurfaceOpacity
        {
            get
            {
                double value = _settings.BackgroundOpacity.HasValue ? _settings.BackgroundOpacity.Value : 0.72;
                return Math.Max(0, Math.Min(1, value));
            }
        }

        private Color WithSurfaceOpacity(Color color)
        {
            color.A = (byte)Math.Round(color.A * SurfaceOpacity);
            return color;
        }

        private double CardOpacity
        {
            get
            {
                double value = _settings.CardOpacity.HasValue ? _settings.CardOpacity.Value : 0.72;
                return Math.Max(0, Math.Min(1, value));
            }
        }

        private Color WithCardOpacity(Color color)
        {
            color.A = (byte)Math.Round(255 * CardOpacity);
            return color;
        }

        private List<string> SelectedGames()
        {
            return _settings.EnabledGames.ToList();
        }

        private HashSet<string> DisplayedGames()
        {
            HashSet<string> games = new HashSet<string>(SelectedGames(), StringComparer.OrdinalIgnoreCase);
            if (_focusedGame != null && games.Contains(_focusedGame))
                games.IntersectWith(new[] { _focusedGame });
            return games;
        }

        private Dictionary<string, string> SelectedSources()
        {
            return _settings.GameEventSources == null
                ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, string>(_settings.GameEventSources, StringComparer.OrdinalIgnoreCase);
        }

        private bool IsGlassAppearance
        {
            get
            {
                Color color = GetBackgroundColor();
                return color.R + color.G + color.B < 430;
            }
        }

        private Color GetBackgroundColor()
        {
            try { return (Color)ColorConverter.ConvertFromString(_settings.BackgroundColor); }
            catch { return Color.FromRgb(27, 35, 50); }
        }

        private SolidColorBrush PrimaryText()
        {
            return Brush(IsGlassAppearance ? "#F5F7FB" : "#263345");
        }

        private SolidColorBrush SecondaryText()
        {
            return Brush(IsGlassAppearance ? "#C9D0DB" : "#556171");
        }

        private void BuildUi()
        {
            _surface = new Border
            {
                CornerRadius = new CornerRadius(18),
                Margin = new Thickness(4),
                BorderThickness = new Thickness(1),
                BorderBrush = Brush(Color.FromArgb(185, 205, 207, 210)),
                Background = new LinearGradientBrush(
                    Color.FromArgb(246, 249, 247, 241),
                    Color.FromArgb(240, 235, 234, 228),
                    new Point(0, 0), new Point(0.9, 1)),
                Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    BlurRadius = 18,
                    ShadowDepth = 3,
                    Opacity = 0.18,
                    Color = Colors.Black
                },
                Padding = new Thickness(12, 10, 12, 10)
            };

            Grid layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _surface.Child = layout;

            Grid header = BuildHeader();
            Grid.SetRow(header, 0);
            layout.Children.Add(header);

            Border summary = BuildSummary();
            Grid.SetRow(summary, 1);
            layout.Children.Add(summary);

            _gameFilterBar = new WrapPanel { Margin = new Thickness(3, 0, 0, 4) };
            var filters = new ScrollViewer { Content=_gameFilterBar, MaxHeight=80, VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled };
            filters.Resources.Add(typeof(ScrollBar),SlimScrollBarStyle());
            Grid.SetRow(filters, 2);
            layout.Children.Add(filters);

            _tabs = BuildTabs();
            Grid.SetRow(_tabs, 3);
            layout.Children.Add(_tabs);

            _footerText = new TextBlock
            {
                FontSize = 11,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(4, 7, 0, 0),
                Foreground = SecondaryText()
            };
            Grid.SetRow(_footerText, 4);
            layout.Children.Add(_footerText);

            Grid root = new Grid();
            root.Children.Add(_surface);
            AddResizeThumbs(root);
            Content = root;
        }

        private void BuildGameFilterButtons()
        {
            if (_gameFilterBar == null) return;
            HashSet<string> enabled = new HashSet<string>(SelectedGames(), StringComparer.OrdinalIgnoreCase);
            if (_focusedGame != null && !enabled.Contains(_focusedGame)) _focusedGame = null;
            _gameFilterBar.Children.Clear();
            _gameFilterBar.Visibility = enabled.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (enabled.Count == 0) return;

            AddGameFilterButton(null);
            foreach (string game in _games.Where(enabled.Contains)) AddGameFilterButton(game);
            UpdateGameFilterHighlight();
        }

        private void AddGameFilterButton(string game)
        {
            string name = game == null ? "全部游戏" : "只看" + GameIds.GetDisplayName(game);
            Button button = new Button
            {
                Tag = game,
                Width = game == null ? 46 : 36,
                Height = 33,
                Margin = new Thickness(0, 0, 5, 4),
                Padding = new Thickness(0),
                FontSize = 12,
                FontWeight = FontWeights.Normal,
                Foreground = PrimaryText(),
                Cursor = Cursors.Hand,
                ToolTip = name,
                Content = game == null ? (object)"全部" : LoadGameFilterIcon(game)
            };
            button.Template = RoundedButton;
            System.Windows.Automation.AutomationProperties.SetName(button, name);
            button.Click += delegate
            {
                _focusedGame = _focusedGame == game ? null : game;
                UpdateGameFilterHighlight();
                Render();
                foreach (TabItem tab in _tabs.Items.OfType<TabItem>())
                {
                    ScrollViewer scroll = tab.Content as ScrollViewer;
                    if (scroll != null) scroll.ScrollToTop();
                }
            };
            _gameFilterBar.Children.Add(button);
        }

        private static object LoadGameFilterIcon(string game)
        {
            return PluginDialog.GameIcon(CalendarCatalog.Find(game) ?? new CalendarPlugin{ Id = game }, 23);
        }

        private void UpdateGameFilterHighlight()
        {
            foreach (Button button in _gameFilterBar.Children.OfType<Button>())
            {
                bool selected = (string)button.Tag == _focusedGame;
                button.BorderThickness = new Thickness(1);
                button.BorderBrush = selected ? Brush(IsGlassAppearance ? "#99B6D1" : "#769ABA") : Brushes.Transparent;
                button.Background = selected ? Brush(IsGlassAppearance ? "#435E78" : "#D6EAFB") :
                    Brush(IsGlassAppearance ? Color.FromArgb(112, 21, 40, 61) : Color.FromArgb(146, 255, 255, 255));
                button.Foreground = selected && !IsGlassAppearance ? Brush("#234D74") : PrimaryText();
                button.ToolTip = selected && _focusedGame != null ? "再次点击显示全部游戏" :
                    System.Windows.Automation.AutomationProperties.GetName(button);
                System.Windows.Automation.AutomationProperties.SetItemStatus(button, selected ? "已选中" : string.Empty);
            }
        }

        private TabControl BuildTabs()
        {
            TabControl tabs = new TabControl
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(0),
                FontSize = 12,
                ItemContainerStyle = BuildTabItemStyle()
            };
            ScrollViewer timelineScroll = CreateScrollViewer();
            _content = new StackPanel();
            timelineScroll.Content = _content;
            tabs.Items.Add(new TabItem { Header = "时间轴", Content = timelineScroll, Padding = new Thickness(10, 4, 10, 4) });

            ScrollViewer listScroll = CreateScrollViewer();
            _listContent = new StackPanel();
            listScroll.Content = _listContent;
            tabs.Items.Add(new TabItem { Header = "活动清单", Content = listScroll, Padding = new Thickness(10, 4, 10, 4) });

            ScrollViewer completedScroll = CreateScrollViewer();
            _completedContent = new StackPanel();
            completedScroll.Content = _completedContent;
            tabs.Items.Add(new TabItem { Header = "已完成", Content = completedScroll, Padding = new Thickness(10, 4, 10, 4) });
            ScrollViewer soonScroll = CreateScrollViewer();
            _soonContent = new StackPanel();
            soonScroll.Content = _soonContent;
            tabs.Items.Add(new TabItem { Header = "即将截止", ToolTip = "未完成且在 24 小时内截止的活动", Content = soonScroll });
            tabs.SelectionChanged += delegate(object sender, SelectionChangedEventArgs e)
            {
                if (e.OriginalSource != _tabs) return;
                if (_tabs.SelectedIndex != SoonTab) _noticeView = false;
                Render();
            };
            return tabs;
        }

        private Style BuildTabItemStyle()
        {
            Style style = new Style(typeof(TabItem));
            style.Setters.Add(new Setter(Control.ForegroundProperty, PrimaryText()));
            style.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Normal));
            style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
            ControlTemplate template = new ControlTemplate(typeof(TabItem));
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.Name = "TabBorder";
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            border.SetValue(Border.MarginProperty, new Thickness(2, 0, 2, 7));
            border.SetValue(Border.PaddingProperty, new Thickness(13, 7, 13, 7));
            border.SetValue(Border.BackgroundProperty, IsGlassAppearance ? Brush("#551C3048") : Brush("#55FFFFFF"));
            FrameworkElementFactory presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            presenter.SetValue(ContentPresenter.ContentSourceProperty, "Header");
            border.AppendChild(presenter);
            template.VisualTree = border;
            style.Setters.Add(new Setter(Control.TemplateProperty, template));

            Trigger hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty,
                IsGlassAppearance ? Brush("#90406080") : Brush("#ACFFFFFF"), "TabBorder"));
            template.Triggers.Add(hover);
            Trigger selected = new Trigger { Property = TabItem.IsSelectedProperty, Value = true };
            selected.Setters.Add(new Setter(Border.BackgroundProperty, Brush(IsGlassAppearance ? "#BF4B627C" : "#E1E0E8F2"), "TabBorder"));
            selected.Setters.Add(new Setter(Control.ForegroundProperty, IsGlassAppearance ? PrimaryText() : Brush("#234D74")));
            template.Triggers.Add(selected);
            return style;
        }

        private ScrollViewer CreateScrollViewer()
        {
            ScrollViewer scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(1, 0, 4, 0)
            };
            scroll.Resources.Add(typeof(ScrollBar), SlimScrollBarStyle());
            return scroll;
        }

        private Grid BuildHeader()
        {
            Grid header = new Grid { Margin = new Thickness(3, 0, 0, 8) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            StackPanel title = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Image logo = TryLoadLogo();
            if (logo != null) title.Children.Add(logo);
            StackPanel text = new StackPanel { Margin = new Thickness(8, 0, 0, 0), Orientation = Orientation.Horizontal };
            _titleText = new TextBlock
            {
                Text = "游戏日历",
                FontSize = 19,
                FontWeight = FontWeights.Normal,
                Foreground = PrimaryText()
            };
            text.Children.Add(_titleText);
            _clockText = new TextBlock
            {
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 3, 0, 0),
                Foreground = SecondaryText()
            };
            text.Children.Add(_clockText);
            title.Children.Add(text);
            Grid.SetColumn(title, 0);
            header.Children.Add(title);

            Button refresh = HeaderButton("M 15.5,6 A 7,7 0 1 0 16,11 M 15.5,1.8 V 6 H 11.3", "刷新活动");
            _refreshButton = refresh;
            _headerButtons.Add(refresh);
            refresh.Click += delegate { RefreshNow(); };
            Grid.SetColumn(refresh, 1);
            header.Children.Add(refresh);
            Button menu = HeaderButton("M 2,5 H 5 M 9,5 H 16 M 2,13 H 9 M 13,13 H 16 M 9,5 A 2,2 0 1 0 5,5 A 2,2 0 1 0 9,5 M 13,13 A 2,2 0 1 0 9,13 A 2,2 0 1 0 13,13", "设置和更多选项");
            _headerButtons.Add(menu);
            menu.Click += delegate
            {
                if (ContextMenu != null)
                {
                    ContextMenu.PlacementTarget = menu;
                    ContextMenu.Placement = PlacementMode.Bottom;
                    ContextMenu.Closed += ResetMenuPlacement;
                    ContextMenu.IsOpen = true;
                }
            };
            Grid.SetColumn(menu, 2);
            header.Children.Add(menu);
            Button close = HeaderButton("M 2,9 H 16", "隐藏到托盘");
            _headerButtons.Add(close);
            close.Click += delegate { HideToTray(); };
            Grid.SetColumn(close, 3);
            header.Children.Add(close);
            return header;
        }

        private void ResetMenuPlacement(object sender, RoutedEventArgs e)
        {
            ContextMenu menu = (ContextMenu)sender;
            menu.Closed -= ResetMenuPlacement;
            menu.ClearValue(ContextMenu.PlacementTargetProperty);
            menu.ClearValue(ContextMenu.PlacementProperty);
        }

        private Border BuildSummary()
        {
            Border summary = new Border
            {
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 0, 9),
                Background = Brush(Color.FromArgb(125, 255, 255, 255)),
                BorderBrush = Brush(Color.FromArgb(95, 214, 216, 217)),
                BorderThickness = new Thickness(1)
            };
            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            StackPanel text = new StackPanel();
            _summaryText = new TextBlock
            {
                TextTrimming = TextTrimming.CharacterEllipsis,
                FontSize = 13,
                FontWeight = FontWeights.Normal,
                Foreground = PrimaryText()
            };
            _stageText = new TextBlock
            {
                FontSize = 12,
                Margin = new Thickness(0, 4, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = SecondaryText()
            };
            text.Children.Add(_summaryText);
            text.Children.Add(_stageText);
            Grid.SetColumn(text, 0);
            grid.Children.Add(text);
            _rangeText = new TextBlock
            {
                FontSize = 11,
                Margin = new Thickness(8, 0, 8, 0),
                TextAlignment = TextAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = SecondaryText()
            };
            var filter = new Button { Content = _rangeText, Template = RoundedButton, Cursor = Cursors.Hand,
                Background = Brushes.Transparent, ToolTip = "切换时间范围或筛选活动类型", MinHeight = 36 };
            System.Windows.Automation.AutomationProperties.SetName(filter, "范围与类型");
            filter.Click += delegate { OpenFilters(filter); };
            Grid.SetColumn(filter, 1);
            grid.Children.Add(filter);
            summary.Child = grid;
            _summaryPanel = summary;
            return summary;
        }

        private void BuildContextMenu()
        {
            ContextMenu menu = new ContextMenu
            {
                Background = Brush("#F7F8FA"),
                Foreground = Brush("#263345"),
                Padding = new Thickness(6),
                FontSize = 12
            };
            menu.Resources.Add(typeof(MenuItem), BuildMenuItemStyle());
            menu.Resources.Add(typeof(Separator), BuildSeparatorStyle());
            MenuItem refresh = new MenuItem { Header = "刷新活动" };
            refresh.Click += delegate { RefreshNow(); };
            menu.Items.Add(refresh);
            _settingsMenu = new MenuItem { Header = "设置" };
            _settingsMenu.Click += delegate { OpenSettingsDialog(); };
            menu.Items.Add(_settingsMenu);
            var plugins = new MenuItem {Header = "游戏与插件"};
            plugins.Click += delegate { OpenPlugins(); };
            menu.Items.Add(plugins);
            menu.Items.Add(BuildFilterMenu());
            menu.Items.Add(BuildReminderMenu());
            _topmostMenu = new MenuItem { Header = "始终置顶", IsCheckable = true, IsChecked = Topmost };
            _topmostMenu.Click += delegate
            {
                Topmost = _topmostMenu.IsChecked;
                _settings.Topmost = Topmost;
                SaveSettings();
            };
            menu.Items.Add(_topmostMenu);
            _embeddedMenu = new MenuItem { Header = "嵌入桌面", IsCheckable = true, IsChecked = _desktopHost.IsEmbedded };
            _embeddedMenu.Click += delegate
            {
                if (_desktopHost.IsEmbedded)
                {
                    _desktopHost.Detach();
                    _embeddedMenu.IsChecked = false;
                }
                else
                {
                    bool ok = _desktopHost.Embed(this);
                    _embeddedMenu.IsChecked = ok;
                    if (!ok)
                        MessageBox.Show("没有找到可用的桌面宿主，已保持普通窗口。", "游戏日历", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                _settings.Embedded = _desktopHost.IsEmbedded;
                Topmost = !_settings.Embedded && _settings.Topmost;
                SaveSettings();
                UpdateTrayText();
            };
            menu.Items.Add(_embeddedMenu);

            MenuItem games = new MenuItem { Header = "显示游戏" };
            foreach (string game in _games)
            {
                string gameName = game;
                MenuItem gameItem = new MenuItem
                {
                    Header = GameIds.GetDisplayName(gameName),
                    Tag = gameName,
                    IsCheckable = true,
                    StaysOpenOnClick = true,
                    IsChecked = _settings.EnabledGames != null && _settings.EnabledGames.Any(delegate(string selected)
                    {
                        return string.Equals(selected, gameName, StringComparison.OrdinalIgnoreCase);
                    })
                };
                gameItem.Click += delegate
                {
                    _settings.EnabledGames = games.Items.OfType<MenuItem>()
                        .Where(delegate(MenuItem item) { return item.IsChecked && item.Tag is string; })
                        .Select(delegate(MenuItem item) { return (string)item.Tag; })
                        .ToList();
                    SaveSettings();
                    _snapshot = _gameEvents.GetSnapshotForDisplay(SelectedGames(), _servers, SelectedSources());
                    BuildGameFilterButtons();
                    Render();
                    UpdateTrayText();
                    if (_refreshing || _gameEvents.ShouldRefresh(SelectedGames(), _servers, SelectedSources(), GameEventService.DefaultRefreshHours, DateTime.Now))
                        RefreshNow(false);
                };
                games.Items.Add(gameItem);
            }
            menu.Items.Add(games);

            _lockedMenu = new MenuItem { Header = "锁定磁贴", IsCheckable = true, IsChecked = _settings.Locked };
            _lockedMenu.Click += delegate
            {
                _settings.Locked = _lockedMenu.IsChecked;
                UpdateResizeThumbs();
                SaveSettings();
            };
            menu.Items.Add(_lockedMenu);

            _autoStartMenu = new MenuItem
            {
                Header = "开机启动",
                IsCheckable = true,
                IsChecked = _settings.AutoStart || AutoStartManager.IsEnabled()
            };
            _autoStartMenu.Click += delegate
            {
                bool enabled = _autoStartMenu.IsChecked;
                try
                {
                    AutoStartManager.SetEnabled(enabled);
                    _settings.AutoStart = enabled;
                    SaveSettings();
                    UpdateTrayText();
                }
                catch (Exception ex)
                {
                    _autoStartMenu.IsChecked = !enabled;
                    MessageBox.Show("开机启动设置失败：" + ex.Message, "游戏日历", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            };
            menu.Items.Add(_autoStartMenu);

            MenuItem dataFolder = new MenuItem { Header = "打开数据目录" };
            dataFolder.Click += delegate
            {
                try { System.Diagnostics.Process.Start("explorer.exe", _storage.DataDirectoryPath); }
                catch { }
            };
            menu.Items.Add(dataFolder);
            var checkUpdates = new MenuItem { Header = "检查更新…" };
            checkUpdates.Click += delegate { ReleaseUpdates.Check(); };
            menu.Items.Add(checkUpdates);
            menu.Items.Add(new Separator());
            MenuItem exit = new MenuItem { Header = "退出" };
            exit.Click += delegate { ExitApplication(); };
            menu.Items.Add(exit);
            ContextMenu = menu;
        }

        private Style BuildMenuItemStyle()
        {
            Style style = new Style(typeof(MenuItem));
            style.Setters.Add(new Setter(Control.ForegroundProperty, Brush("#263345")));
            style.Setters.Add(new Setter(Control.FontFamilyProperty, FontFamily));
            style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(10, 7, 10, 7)));
            style.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 30.0));
            Trigger hover = new Trigger { Property = MenuItem.IsHighlightedProperty, Value = true };
            hover.Setters.Add(new Setter(Control.BackgroundProperty, Brush("#E7EEF6")));
            style.Triggers.Add(hover);
            return style;
        }

        private Style BuildSeparatorStyle()
        {
            Style style = new Style(typeof(Separator));
            style.Setters.Add(new Setter(Control.MarginProperty, new Thickness(5, 4, 5, 4)));
            style.Setters.Add(new Setter(Control.BackgroundProperty, Brush("#D9E0E8")));
            return style;
        }

        private void SetSurfaceOpacity(double value)
        {
            _settings.BackgroundOpacity = Math.Max(0, Math.Min(1, value));
            SaveSettings();
            ApplyAppearance();
        }

        private void OpenPlugins()
        {
            if (_editing) return;
            _editing=true;
            try
            {
                var dialog=new PluginManager(_gameEvents,SelectedGames(),SelectedSources());
                if (dialog.ShowDialog()!=true) return;
                var previousPlugins=_settings.Plugins;
                var previousEnabled=_settings.EnabledGames;
                var previousSources=_settings.GameEventSources;
                _settings.Plugins=dialog.Plugins;
                _settings.EnabledGames=dialog.EnabledGames;
                _settings.GameEventSources=dialog.Sources;
                LoadCatalog();
                NormalizeSettings();
                if (!SaveSettings(false))
                {
                    _settings.Plugins=previousPlugins;
                    _settings.EnabledGames=previousEnabled;
                    _settings.GameEventSources=previousSources;
                    LoadCatalog();
                    MessageBox.Show("插件保存失败，请检查磁盘空间和 Data 目录的写入权限。","游戏日历",MessageBoxButton.OK,MessageBoxImage.Error);
                    return;
                }
                _snapshot=_gameEvents.GetSnapshotForDisplay(SelectedGames(),_servers,SelectedSources());
                BuildContextMenu();
                ApplyAppearance();
                UpdateTrayText();
                RefreshNow();
            }
            finally { _editing=false; }
        }

        private void OpenSettingsDialog()
        {
            if (_editing) return;
            _editing=true;
            try { EditSettings(); } finally { _editing=false; }
        }

        private void EditSettings()
        {
            CalendarSettingsDialog dialog = new CalendarSettingsDialog(
                SurfaceOpacity,
                CardOpacity,
                _settings.BackgroundColor,
                Topmost,
                _settings.Embedded || _desktopHost.IsEmbedded,
                _settings.Locked,
                _settings.AutoStart || AutoStartManager.IsEnabled(),
                SelectedGames(),
                SelectedSources());
            if (dialog.ShowDialog() != true) return;

            bool embeddedChanged = dialog.IsEmbedded != (_settings.Embedded || _desktopHost.IsEmbedded);
            _settings.BackgroundOpacity = dialog.BackgroundOpacity;
            _settings.CardOpacity = dialog.CardOpacity;
            _settings.BackgroundColor = dialog.BackgroundColor;
            _settings.Topmost = dialog.AlwaysOnTop;
            _settings.Locked = dialog.Locked;
            _settings.AutoStart = dialog.AutoStart;
            _settings.EnabledGames = dialog.EnabledGames;
            _settings.GameEventSources = dialog.GameEventSources;
            Topmost = !dialog.IsEmbedded && dialog.AlwaysOnTop;
            UpdateResizeThumbs();

            try
            {
                AutoStartManager.SetEnabled(dialog.AutoStart);
            }
            catch (Exception ex)
            {
                MessageBox.Show("开机启动设置失败：" + ex.Message, "游戏日历", MessageBoxButton.OK, MessageBoxImage.Warning);
            }

            if (embeddedChanged)
            {
                if (dialog.IsEmbedded)
                {
                    bool ok = _desktopHost.Embed(this);
                    if (!ok)
                    {
                        _settings.Embedded = false;
                        MessageBox.Show("没有找到可用的桌面宿主，已保持普通窗口。", "游戏日历", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
                else
                {
                    _desktopHost.Detach();
                    RecoverFromExternalLaunch();
                }
            }
            _settings.Embedded = _desktopHost.IsEmbedded;
            _snapshot = _gameEvents.GetSnapshotForDisplay(SelectedGames(), _servers, SelectedSources());
            BuildContextMenu();
            _embeddedMenu.IsChecked = _settings.Embedded;
            ApplyAppearance();
            SaveSettings();
            UpdateTrayText();
            RefreshNow();
        }

        private void SetAppearance(string appearance)
        {
            _settings.BackgroundColor = appearance;
            SaveSettings();
            ApplyAppearance();
        }

        private void ApplyAppearance()
        {
            if (_surface == null) return;
            Color baseColor = GetBackgroundColor();
            Color highlight = Blend(baseColor, Colors.White, IsGlassAppearance ? 0.14 : 0.08);
            Color shade = Blend(baseColor, Colors.Black, IsGlassAppearance ? 0.12 : 0.05);
            _surface.Background = new LinearGradientBrush(
                WithSurfaceOpacity(highlight),
                WithSurfaceOpacity(shade),
                new Point(0, 0), new Point(0.9, 1));
            _surface.BorderBrush = Brush(WithSurfaceOpacity(Color.FromArgb(185, IsGlassAppearance ? (byte)144 : (byte)205, IsGlassAppearance ? (byte)160 : (byte)207, IsGlassAppearance ? (byte)184 : (byte)210)));
            _surface.Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = IsGlassAppearance ? 24 : 20,
                ShadowDepth = 0,
                Opacity = IsGlassAppearance ? 0.46 : 0.34,
                Color = IsGlassAppearance
                    ? Blend(baseColor, Colors.White, 0.25)
                    : Blend(baseColor, Colors.Black, 0.18)
            };
            Opacity = 1;
            if (_summaryPanel != null)
            {
                _summaryPanel.Background = Brush(WithCardOpacity(IsGlassAppearance
                    ? Color.FromRgb(32, 50, 72) : Color.FromRgb(247, 251, 255)));
                _summaryPanel.BorderBrush = IsGlassAppearance
                    ? Brush(WithSurfaceOpacity(Color.FromArgb(110, 163, 177, 198)))
                    : Brush(WithSurfaceOpacity(Color.FromArgb(95, 214, 216, 217)));
            }
            if (_titleText != null) _titleText.Foreground = PrimaryText();
            if (_clockText != null) _clockText.Foreground = SecondaryText();
            if (_summaryText != null) _summaryText.Foreground = PrimaryText();
            if (_stageText != null) _stageText.Foreground = SecondaryText();
            if (_rangeText != null) _rangeText.Foreground = SecondaryText();
            if (_footerText != null) _footerText.Foreground = SecondaryText();
            foreach (Button button in _headerButtons) button.Foreground = PrimaryText();
            if (_tabs != null)
            {
                _tabs.Foreground = PrimaryText();
                _tabs.Background = Brushes.Transparent;
                _tabs.ItemContainerStyle = BuildTabItemStyle();
            }
            if (ContextMenu != null)
            {
                ContextMenu.Background = Brush("#F7F8FA");
                ContextMenu.Foreground = Brush("#263345");
                ContextMenu.Resources[typeof(MenuItem)] = BuildMenuItemStyle();
                ContextMenu.Resources[typeof(Separator)] = BuildSeparatorStyle();
            }
            if (_lockedMenu != null) _lockedMenu.IsChecked = _settings.Locked;
            if (_autoStartMenu != null) _autoStartMenu.IsChecked = _settings.AutoStart || AutoStartManager.IsEnabled();
            BuildGameFilterButtons();
            Render();
        }

        private static Color Blend(Color source, Color target, double amount)
        {
            amount = Math.Max(0, Math.Min(1, amount));
            return Color.FromRgb(
                (byte)Math.Round(source.R + (target.R - source.R) * amount),
                (byte)Math.Round(source.G + (target.G - source.G) * amount),
                (byte)Math.Round(source.B + (target.B - source.B) * amount));
        }

        private Style SlimScrollBarStyle()
        {
            Style style = new Style(typeof(ScrollBar));
            style.Setters.Add(new Setter(FrameworkElement.WidthProperty, 7.0));
            style.Setters.Add(new Setter(UIElement.OpacityProperty, 0.0));
            style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            Trigger hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(UIElement.OpacityProperty, 0.82));
            style.Triggers.Add(hover);
            return style;
        }

        private void AddResizeThumbs(Grid root)
        {
            AddResizeThumb(root, "Left", HorizontalAlignment.Left, VerticalAlignment.Stretch, Cursors.SizeWE, new Thickness(0, 14, 0, 14));
            AddResizeThumb(root, "Right", HorizontalAlignment.Right, VerticalAlignment.Stretch, Cursors.SizeWE, new Thickness(0, 14, 0, 14));
            AddResizeThumb(root, "Top", HorizontalAlignment.Stretch, VerticalAlignment.Top, Cursors.SizeNS, new Thickness(14, 0, 14, 0));
            AddResizeThumb(root, "Bottom", HorizontalAlignment.Stretch, VerticalAlignment.Bottom, Cursors.SizeNS, new Thickness(14, 0, 14, 0));
            AddResizeThumb(root, "TopLeft", HorizontalAlignment.Left, VerticalAlignment.Top, Cursors.SizeNWSE, new Thickness(0));
            AddResizeThumb(root, "TopRight", HorizontalAlignment.Right, VerticalAlignment.Top, Cursors.SizeNESW, new Thickness(0));
            AddResizeThumb(root, "BottomLeft", HorizontalAlignment.Left, VerticalAlignment.Bottom, Cursors.SizeNESW, new Thickness(0));
            AddResizeThumb(root, "BottomRight", HorizontalAlignment.Right, VerticalAlignment.Bottom, Cursors.SizeNWSE, new Thickness(0));
            UpdateResizeThumbs();
        }

        private void AddResizeThumb(Grid root, string edge, HorizontalAlignment horizontal, VerticalAlignment vertical, Cursor cursor, Thickness margin)
        {
            Thumb thumb = new Thumb
            {
                Tag = edge,
                HorizontalAlignment = horizontal,
                VerticalAlignment = vertical,
                Width = horizontal == HorizontalAlignment.Stretch ? double.NaN : 10,
                Height = vertical == VerticalAlignment.Stretch ? double.NaN : 10,
                Margin = margin,
                Background = Brushes.Transparent,
                Opacity = 0.02,
                Cursor = cursor,
                ToolTip = "拖动调整大小"
            };
            thumb.DragDelta += ResizeThumbDragDelta;
            thumb.DragCompleted += delegate { SaveWindowPlacement(); };
            Panel.SetZIndex(thumb, 100);
            root.Children.Add(thumb);
            _resizeThumbs.Add(thumb);
        }

        private void UpdateResizeThumbs()
        {
            bool enabled = !_settings.Locked;
            foreach (Thumb thumb in _resizeThumbs)
            {
                thumb.IsHitTestVisible = enabled;
                thumb.Cursor = enabled ? CursorForEdge(thumb.Tag as string) : Cursors.Arrow;
            }
        }

        private static Cursor CursorForEdge(string edge)
        {
            if (string.Equals(edge, "Left", StringComparison.OrdinalIgnoreCase) || string.Equals(edge, "Right", StringComparison.OrdinalIgnoreCase)) return Cursors.SizeWE;
            if (string.Equals(edge, "Top", StringComparison.OrdinalIgnoreCase) || string.Equals(edge, "Bottom", StringComparison.OrdinalIgnoreCase)) return Cursors.SizeNS;
            if (string.Equals(edge, "TopLeft", StringComparison.OrdinalIgnoreCase) || string.Equals(edge, "BottomRight", StringComparison.OrdinalIgnoreCase)) return Cursors.SizeNWSE;
            return Cursors.SizeNESW;
        }

        private void ResizeThumbDragDelta(object sender, DragDeltaEventArgs e)
        {
            if (_settings.Locked) return;
            Thumb thumb = sender as Thumb;
            string edge = thumb == null ? string.Empty : thumb.Tag as string;
            double dx = e.HorizontalChange;
            double dy = e.VerticalChange;
            if (edge.IndexOf("Left", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                double oldWidth = Width;
                double newWidth = Math.Max(MinWidth, Math.Min(MaxWidth, oldWidth - dx));
                if (Math.Abs(newWidth - oldWidth) > 0.01)
                {
                    Left += oldWidth - newWidth;
                    Width = newWidth;
                }
            }
            else if (edge.IndexOf("Right", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Width = Math.Max(MinWidth, Math.Min(MaxWidth, Width + dx));
            }
            if (edge.IndexOf("Top", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                double oldHeight = Height;
                double newHeight = Math.Max(MinHeight, Math.Min(MaxHeight, oldHeight - dy));
                if (Math.Abs(newHeight - oldHeight) > 0.01)
                {
                    Top += oldHeight - newHeight;
                    Height = newHeight;
                }
            }
            else if (edge.IndexOf("Bottom", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Height = Math.Max(MinHeight, Math.Min(MaxHeight, Height + dy));
            }
            e.Handled = true;
        }

        private void SaveWindowPlacement()
        {
            if (WindowState == WindowState.Normal)
            {
                _settings.Left = Left;
                _settings.Top = Top;
            }
            _settings.Width = Width;
            _settings.Height = Height;
            SaveSettings();
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            _desktopHost.PrepareWindow(this);
            if (_timer != null) return;
            InitializeTray();
            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            _timer.Tick += delegate { CheckSchedule(false); };
            Microsoft.Win32.SystemEvents.PowerModeChanged += OnPowerModeChanged;
            _timer.Start();
            if (_settings.Embedded && !_desktopHost.Embed(this))
            {
                _settings.Embedded = false;
                _desktopHost.Detach();
                Topmost = _settings.Topmost;
            }
            _embeddedMenu.IsChecked = _settings.Embedded;
            UpdateTrayText();
            CheckSchedule(false);
        }

        private void OnClosing(object sender, CancelEventArgs e)
        {
            if (_reallyExit) return;
            e.Cancel = true;
            HideToTray();
        }

        private void OnClosed(object sender, EventArgs e)
        {
            Microsoft.Win32.SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            if (_timer != null) _timer.Stop();
            if (_desktopHost.IsEmbedded) _desktopHost.Detach();
            if (WindowState == WindowState.Normal)
            {
                _settings.Left = Left;
                _settings.Top = Top;
            }
            _settings.Width = Width;
            _settings.Height = Height;
            SaveSettings();
            if (_notifyIcon != null)
            {
                _notifyIcon.Visible = false;
                if (_notifyIcon.Icon != null && _notifyIcon.Icon != Drawing.SystemIcons.Application) _notifyIcon.Icon.Dispose();
                _notifyIcon.Dispose();
                _notifyIcon = null;
            }
        }

        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (_sizeRenderPending) return;
            _sizeRenderPending = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
            {
                _sizeRenderPending = false;
                Render();
            }));
        }

        public void RecoverFromExternalLaunch()
        {
            AppDiagnostics.Log("Manual recovery: " + DesktopVisibilityGuard.Describe(new IntPtr(_desktopHost.WindowHandleValue)));
            _desktopHost.HiddenToTray = false;
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Show();
            if (_settings.Embedded)
            {
                if (!_desktopHost.Reembed(this)) _settings.Embedded = false;
                _desktopHost.MakeVisible(this, false);
            }
            else
            {
                _desktopHost.MakeVisible(this, true);
                DesktopVisibilityGuard.EnsureOnScreen(new IntPtr(_desktopHost.WindowHandleValue), true);
                Activate();
            }
            UpdateTrayText();
        }

        private void WindowPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (_settings.Locked || IsInteractiveSource(e.OriginalSource as DependencyObject))
            {
                _dragCandidate = false;
                return;
            }
            _dragCandidate = true;
            _dragStart = e.GetPosition(this);
        }

        private void WindowPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            _dragCandidate = false;
        }

        private void WindowPreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (!_dragCandidate || _settings.Locked || e.LeftButton != MouseButtonState.Pressed) return;
            Point current = e.GetPosition(this);
            if (Math.Abs(current.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(current.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            _dragCandidate = false;
            try
            {
                DragMove();
                SaveWindowPlacement();
                e.Handled = true;
            }
            catch { }
        }

        private static bool IsInteractiveSource(DependencyObject source)
        {
            DependencyObject current = source;
            while (current != null)
            {
                if (current is ButtonBase || current is TextBoxBase || current is Selector ||
                    current is ScrollBar || current is Slider || current is DatePicker || current is Thumb || current is TabItem)
                    return true;
                if (current is Visual || current is System.Windows.Media.Media3D.Visual3D)
                    current = VisualTreeHelper.GetParent(current);
                else
                {
                    FrameworkContentElement content = current as FrameworkContentElement;
                    current = content == null ? null : content.Parent;
                }
            }
            return false;
        }

        private void RefreshNow(bool force = true)
        {
            if (_refreshing) { _refreshAgain = true; _pendingForce |= force; return; }
            if (_settings.EnabledGames.Count == 0) { Render(); return; }
            _refreshing = true;
            UpdateSyncState();
            _gameEvents.RefreshAsync(SelectedGames(), _servers, SelectedSources(), GameEventService.DefaultRefreshHours, force,
                delegate(GameEventSyncSnapshot snapshot)
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        _refreshing = false;
                        if (_refreshAgain)
                        {
                            _refreshAgain = false;
                            bool forceNext = _pendingForce;
                            _pendingForce = false;
                            RefreshNow(forceNext);
                            return;
                        }
                        _snapshot = snapshot ?? new GameEventSyncSnapshot(new List<GameEvent>());
                        _lastSyncAttempt = DateTime.Now;
                        Render();
                        CheckReminders(DateTime.Now);
                        UpdateTrayText();
                    }));
                });
        }

        private void UpdateSyncState()
        {
            _refreshButton.IsEnabled = !_refreshing && _settings.EnabledGames.Count > 0;
            _refreshButton.Opacity = _refreshButton.IsEnabled ? 1 : 0.52;
            if (_settings.EnabledGames.Count == 0)
            {
                _footerText.Text = "未启用同步    ·    可在「游戏与插件」中添加游戏";
                _footerText.ToolTip = null;
                return;
            }
            string status = _refreshing ? "正在同步活动…" : _snapshot == null ? string.Empty : _snapshot.GetStatusText();
            if (!_refreshing && status.Length == 0 && _lastSyncAttempt.HasValue)
                status = "上次刷新 " + _lastSyncAttempt.Value.ToString("M.d HH:mm");
            _footerText.ToolTip = _snapshot != null && _snapshot.Errors.Count>0 ? string.Join("\n",_snapshot.Errors.Values) : null;
            _footerText.Text = (status.Length == 0 ? "" : status + "   ·   ") +
                (_tabs.SelectedIndex == 2 ? "取消勾选可恢复活动" : "双击活动查看来源");
        }

        private int GetAdaptiveHorizonDays()
        {
            return CalendarViewRules.Horizon(_settings.HorizonDays, Height);
        }

        private string GetAdaptiveHorizonText()
        {
            int days = GetAdaptiveHorizonDays();
            string range = _tabs.SelectedIndex == SoonTab ? "未来 24 小时" :
                days == 1 ? "今天" : "未来 " + days + " 天";
            if (_settings.Category.Length > 0) range += "\n" + (_noticeView ? "全部类型" : _settings.Category);
            return range + "  ▾";
        }

        private List<GameEvent> GetVisibleEvents(DateTime now, HashSet<string> selected)
        {
            DateTime rangeStart = now.Date;
            DateTime rangeEnd = rangeStart.AddDays(GetAdaptiveHorizonDays());
            IEnumerable<GameEvent> source = (_snapshot == null || _snapshot.Events == null ? new List<GameEvent>() : _snapshot.Events)
                .Where(delegate(GameEvent item)
                {
                    return item != null && !item.IsCompleted && selected.Contains(item.Game) &&
                        (_noticeView || _settings.Category.Length == 0 || CalendarViewRules.Category(item) == _settings.Category);
                });
            List<GameEvent> filtered = source.Where(delegate(GameEvent item)
            {
                if (_tabs.SelectedIndex == SoonTab) return CalendarViewRules.EndingSoon(item, now);
                bool active = item.StartAt.HasValue && item.StartAt.Value <= now &&
                    (!item.EndAt.HasValue || item.EndAt.Value >= now);
                bool upcoming = item.StartAt.HasValue && item.StartAt.Value > now && item.StartAt.Value <= rangeEnd;
                bool withoutStart = !item.StartAt.HasValue && (!item.EndAt.HasValue || item.EndAt.Value >= now);
                bool endsInRange = item.EndAt.HasValue && item.EndAt.Value >= now && item.EndAt.Value <= rangeEnd;
                return active || upcoming || withoutStart || endsInRange;
            }).ToList();

            List<GameEvent> deduplicated = new List<GameEvent>();
            foreach (IGrouping<string, GameEvent> group in filtered.GroupBy(delegate(GameEvent item)
            {
                return GameEventMerger.DisplayKey(item);
            }, StringComparer.OrdinalIgnoreCase))
            {
                GameEvent chosen = group.OrderByDescending(delegate(GameEvent item) { return IsEventActive(item, now); })
                    .ThenBy(delegate(GameEvent item) { return item.StartAt ?? DateTime.MaxValue; })
                    .ThenBy(delegate(GameEvent item) { return item.EndAt ?? DateTime.MaxValue; })
                    .FirstOrDefault();
                if (chosen != null) deduplicated.Add(chosen);
            }
            return deduplicated.OrderBy(delegate(GameEvent item) { return item.EndAt ?? DateTime.MaxValue; })
                .ThenBy(delegate(GameEvent item) { return item.Title; })
                .ToList();
        }

        private void Render(bool resumed = false)
        {
            if (_content == null || _listContent == null || _completedContent == null) return;
            DateTime now = DateTime.Now;
            EnsureCurrentCycle(now, resumed);
            HashSet<string> displayedGames = DisplayedGames();
            List<GameEvent> events = GetVisibleEvents(now, displayedGames);
            _content.Children.Clear();
            _listContent.Children.Clear();
            _completedContent.Children.Clear();
            _soonContent.Children.Clear();
            int active = events.Count(delegate(GameEvent item) { return IsEventActive(item, now); });
            UpdateSyncState();
            _clockText.Text = now.ToString("M月d日  ddd", System.Globalization.CultureInfo.GetCultureInfo("zh-CN"));
            _summaryText.Text = (_focusedGame == null ? "" : GameIds.GetDisplayName(_focusedGame) + "    ") +
                events.Count + " 项活动    ·    " + active + " 项进行中";
            _rangeText.Text = GetAdaptiveHorizonText();
            if (_notifyIcon != null) _notifyIcon.Text = "游戏日历 · 当前范围 " + events.Count + " 项活动";

            GameEvent current = events.FirstOrDefault(item => item.EndAt.HasValue && (!item.StartAt.HasValue || item.StartAt <= now));
            GameEvent next = events.Where(delegate(GameEvent item) { return item.StartAt.HasValue && item.StartAt.Value > now; })
                .OrderBy(delegate(GameEvent item) { return item.StartAt.Value; }).FirstOrDefault();
            _stageText.Text = current != null ? "最近截止    " + GetDeadlineText(current, now) + "    ·    " + GameIds.GetDisplayName(current.Game) + "    " + current.Title :
                (next != null ? "即将开始    " + FormatUntil(next.StartAt.Value, now) + "后    ·    " + next.Title : "暂无明确的截止时间");
            _stageText.ToolTip = _stageText.Text;

            if (_tabs.SelectedIndex == 2)
            {
                List<GameEvent> completed = (_snapshot == null ? new List<GameEvent>() : _snapshot.Events)
                    .Where(item => item != null && item.IsCompleted && displayedGames.Contains(item.Game) &&
                        (_noticeView || _settings.Category.Length == 0 || CalendarViewRules.Category(item) == _settings.Category))
                    .OrderBy(item => item.EndAt ?? DateTime.MaxValue)
                    .ThenBy(item => item.Title)
                    .ToList();
                _completedContent.Children.Add(BuildEventListPanel("已完成活动", completed, now, true));
            }
            else if (events.Count == 0)
            {
                StackPanel empty = _tabs.SelectedIndex == SoonTab ? _soonContent :
                    _tabs.SelectedIndex == 1 ? _listContent : _content;
                if (displayedGames.Count == 0)
                {
                    ShowWelcome(empty);
                    return;
                }
                empty.Children.Add(new TextBlock
                {
                    Text = _tabs.SelectedIndex == SoonTab ? "未来 24 小时没有即将截止的活动" :
                        "当前范围没有待办活动\n可切换游戏或刷新活动",
                    TextAlignment = TextAlignment.Center,
                    Margin = new Thickness(0, 45, 0, 45),
                    FontSize = 13,
                    LineHeight = 24,
                    Foreground = SecondaryText()
                });
            }
            else if (_tabs.SelectedIndex == SoonTab)
                _soonContent.Children.Add(BuildEventListPanel("24 小时内截止", events, now, false));
            else if (_tabs.SelectedIndex == 1)
            {
                _listContent.Children.Add(BuildEventListPanel("限时活动", events.Where(item => !item.IsRecurring).ToList(), now, false));
                _listContent.Children.Add(BuildEventListPanel("循环活动", events.Where(item => item.IsRecurring).ToList(), now, false));
            }
            else
            {
                _content.Children.Add(BuildTimeline(events, now));
            }
        }

        private Border BuildTimeline(List<GameEvent> events, DateTime now)
        {
            int days = GetAdaptiveHorizonDays();
            DateTime rangeStart = now.Date;
            DateTime rangeEnd = rangeStart.AddDays(days);
            double width = Math.Max(300, Width - 60);
            const double axisHeight = 34;
            const double rowHeight = 46;
            double height = axisHeight + rowHeight * events.Count;
            Canvas canvas = new Canvas
            {
                Width = width,
                Height = height,
                ClipToBounds = true
            };
            Border frame = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                BorderBrush = Brush(WithSurfaceOpacity(Color.FromArgb(100, 203, 206, 210))),
                Background = IsGlassAppearance
                    ? Brush(WithSurfaceOpacity(Color.FromArgb(220, 18, 30, 48)))
                    : Brush(WithSurfaceOpacity(Color.FromArgb(230, 250, 253, 255))),
                Margin = new Thickness(0, 0, 0, 10),
                Child = canvas
            };

            int ticks = days == 1 ? 6 : days;
            for (int i = 0; i <= ticks; i++)
            {
                double ratio = (double)i / ticks;
                double x = width * ratio;
                Border line = new Border
                {
                    Width = 1,
                    Height = Math.Max(1, height - axisHeight),
                    Background = Brush(Color.FromArgb((byte)(i == 0 || i == ticks ? 35 : 58), 101, 111, 124))
                };
                Canvas.SetLeft(line, Math.Max(0, x - 0.5));
                Canvas.SetTop(line, axisHeight);
                Panel.SetZIndex(line, 1);
                canvas.Children.Add(line);
                bool showLabel = days <= 7 || i % 5 == 0 || i == ticks;
                if (showLabel)
                {
                    DateTime tick = rangeStart.AddTicks((rangeEnd - rangeStart).Ticks * i / ticks);
                    TextBlock label = new TextBlock
                    {
                        Text = days == 1 ? (i == ticks ? "24:00" : tick.ToString("HH:mm")) : tick.ToString("M.d"),
                        FontSize = 11,
                        Width = 40,
                        TextAlignment = TextAlignment.Center,
                        FontWeight = FontWeights.Normal,
                        Foreground = SecondaryText()
                    };
                    Canvas.SetLeft(label, Math.Max(0, Math.Min(width - 40, x - 20)));
                    Canvas.SetTop(label, 10);
                    Panel.SetZIndex(label, 5);
                    canvas.Children.Add(label);
                }
            }
            for (int index = 0; index < events.Count; index++)
            {
                GameEvent item = events[index];
                double top = axisHeight + index * rowHeight;
                Border rowLine = new Border { Width = width, Height = 1, Background = Brush(Color.FromArgb(55, 112, 121, 133)) };
                Canvas.SetLeft(rowLine, 0);
                Canvas.SetTop(rowLine, top + rowHeight - 1);
                Panel.SetZIndex(rowLine, 2);
                canvas.Children.Add(rowLine);

                // A missing start is not an event starting twelve hours before its deadline.
                // Anchor its display to the visible range so far-future deadlines do not
                // move the entire row off canvas; leave the actual StartAt unknown.
                DateTime start = item.StartAt ?? rangeStart;
                DateTime end = item.EndAt ?? rangeEnd;
                DateTime visibleStart = start < rangeStart ? rangeStart : start;
                DateTime visibleEnd = end > rangeEnd ? rangeEnd : end;
                double left = Math.Max(0, Math.Min(width, (visibleStart - rangeStart).TotalSeconds / (rangeEnd - rangeStart).TotalSeconds * width));
                double right = Math.Max(left, Math.Min(width, (visibleEnd - rangeStart).TotalSeconds / (rangeEnd - rangeStart).TotalSeconds * width));
                // If a bar is too short, put the label beside it. The colored
                // span still follows the time axis, including near midnight.
                double span = Math.Max(5, right - left);
                left = Math.Min(left, width - span);
                double after = width - left - span;
                double available = Math.Max(left, after);
                bool outside = span < 225 && available >= 168;
                // On compact timelines a short bar can have little space on
                // either side. Extend its text into the same row, never its time span.
                double labelWidth = outside ? Math.Min(326, available) : Math.Max(204, span);
                double labelLeft = outside ? (after >= left ? left + span : left - labelWidth)
                    : Math.Min(left, width - labelWidth);
                Border bar = BuildTimelineBar(item, now, width, left, span, labelLeft, labelWidth);
                Canvas.SetLeft(bar, 0);
                Canvas.SetTop(bar, top + 4);
                Panel.SetZIndex(bar, 10);
                canvas.Children.Add(bar);
            }

            double nowX = Math.Max(0, Math.Min(width, (now - rangeStart).TotalSeconds / (rangeEnd - rangeStart).TotalSeconds * width));
            Border nowLine = new Border { Width = 2, Height = height - axisHeight + 5, Background = Brush("#CCD06565"), IsHitTestVisible = false };
            Canvas.SetLeft(nowLine, Math.Max(0, Math.Min(width - 2, nowX - 1)));
            Canvas.SetTop(nowLine, axisHeight - 5);
            Panel.SetZIndex(nowLine, 5);
            canvas.Children.Add(nowLine);
            return frame;
        }

        private Border BuildTimelineBar(GameEvent item, DateTime now, double width, double offset, double span,
            double labelLeft, double labelWidth)
        {
            Color color = GetEventColor(item, now);
            if (IsGlassAppearance) color = Blend(color, Color.FromRgb(8, 23, 43), 0.61);
            Color? urgencyColor = GetUrgencyColor(item, now);
            Border bar = new Border
            {
                Width = width,
                Height = 38
            };
            Grid layers = new Grid();
            layers.Children.Add(new Border
            {
                Width = span,
                Margin = new Thickness(offset, 0, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left,
                Background = Brush(WithCardOpacity(color)),
                CornerRadius = new CornerRadius(Math.Min(8, span / 2)),
                BorderBrush = urgencyColor.HasValue ? Brush(urgencyColor.Value) : Brushes.Transparent,
                BorderThickness = urgencyColor.HasValue ? new Thickness(1) : new Thickness(0)
            });
            Grid grid = new Grid
            {
                Margin = new Thickness(labelLeft + 9, 0, 0, 0),
                Width = labelWidth - 15,
                HorizontalAlignment = HorizontalAlignment.Left,
                Background = Brushes.Transparent
            };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            StackPanel text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(new TextBlock
            {
                Text = item.Title,
                FontSize = 12,
                FontWeight = FontWeights.Normal,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = PrimaryText()
            });
            text.Children.Add(new TextBlock
            {
                Text = GameIds.GetDisplayName(item.Game) +
                    " · " + CalendarViewRules.Category(item) + (item.IsStale ? " · 旧缓存" : string.Empty) +
                    (string.IsNullOrWhiteSpace(item.GetGachaDisplay()) ? string.Empty : " · " + item.GetGachaDisplay()),
                FontSize = 10,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = SecondaryText()
            });
            Grid.SetColumn(text, 0);
            grid.Children.Add(text);
            TextBlock countdown = new TextBlock
            {
                Text = item.EndKind == GameEventTimeCertainty.Relative && !string.IsNullOrWhiteSpace(item.EndText)
                    ? item.EndText
                    : (item.EndAt.HasValue ? FormatCountdown(item.EndAt.Value, now) : "待确认"),
                FontSize = 12,
                MaxWidth = labelWidth * 0.35,
                TextTrimming = TextTrimming.CharacterEllipsis,
                FontWeight = FontWeights.Normal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 2, 0),
                Foreground = IsGlassAppearance ? SecondaryText() : Brush("#4B586A")
            };
            Grid.SetColumn(countdown, 1);
            grid.Children.Add(countdown);
            Button done = new Button
            {
                Width = 24,
                Height = 26,
                Padding = new Thickness(0),
                FontSize = 13,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = PrimaryText(),
                ToolTip = "标记本次活动完成",
                Cursor = Cursors.Hand
            };
            SetButtonIcon(done, "M 2.5,9 L 7,13.5 L 15.5,4.5");
            done.Click += delegate(object sender, RoutedEventArgs e)
            {
                e.Handled = true;
                _gameEvents.SetCompleted(item, true);
                _snapshot = _gameEvents.GetSnapshotForDisplay(SelectedGames(), _servers, SelectedSources());
                Render();
            };
            Grid.SetColumn(done, 2);
            grid.Children.Add(done);
            layers.Children.Add(grid);
            bar.Child = layers;
            AttachSource(bar, item);
            return bar;
        }

        private static void AttachSource(FrameworkElement element, GameEvent item)
        {
            element.ToolTip = new TextBlock
            {
                Text = item.Title + "\n" + FormatRange(item) + "\n" + GameEventMerger.Tooltip(item),
                MaxWidth = 430, TextWrapping = TextWrapping.Wrap
            };
            Uri source;
            if (!Uri.TryCreate(item.SourceUrl, UriKind.Absolute, out source) ||
                (source.Scheme != Uri.UriSchemeHttp && source.Scheme != Uri.UriSchemeHttps)) return;
            element.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                if (e.ClickCount == 2)
                {
                    try { System.Diagnostics.Process.Start(source.AbsoluteUri); }
                    catch (Exception ex) { AppDiagnostics.Log("Open activity link failed: " + ex.Message); }
                }
            };
        }

        private Border BuildEventListPanel(string title, List<GameEvent> events, DateTime now, bool completedMode)
        {
            Border panel = new Border
            {
                CornerRadius = new CornerRadius(13),
                Margin = new Thickness(0, 4, 5, 4),
                Background = IsGlassAppearance
                    ? Brush(WithSurfaceOpacity(Color.FromArgb(175, 25, 32, 46)))
                    : Brush(WithSurfaceOpacity(Color.FromArgb(210, 255, 255, 255))),
                BorderBrush = IsGlassAppearance
                    ? Brush(WithSurfaceOpacity(Color.FromArgb(120, 160, 175, 194)))
                    : Brush(WithSurfaceOpacity(Color.FromArgb(90, 207, 210, 214))),
                BorderThickness = new Thickness(1)
            };
            StackPanel stack = new StackPanel();
            TextBlock heading = new TextBlock
            {
                Text = title + "    " + events.Count,
                FontSize = 13,
                FontWeight = FontWeights.Normal,
                Foreground = PrimaryText(),
                Margin = new Thickness(12, 10, 10, 8)
            };
            stack.Children.Add(heading);
            if (events.Count == 0)
            {
                stack.Children.Add(new TextBlock { Text = "暂无", FontSize = 11, Foreground = SecondaryText(), Margin = new Thickness(12, 0, 12, 12) });
            }
            else
            {
                foreach (GameEvent item in events)
                {
                    Grid row = new Grid
                    {
                        MinHeight = 54,
                        Margin = new Thickness(0, 0, 0, 1),
                        Background = Brushes.Transparent
                    };
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(5) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    CheckBox check = new CheckBox
                    {
                        Width = 19,
                        Height = 19,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        IsChecked = completedMode,
                        ToolTip = completedMode ? "恢复到待办" : "标记完成"
                    };
                    check.Click += delegate(object sender, RoutedEventArgs e)
                    {
                        e.Handled = true;
                        _gameEvents.SetCompleted(item, !completedMode);
                        _snapshot = _gameEvents.GetSnapshotForDisplay(SelectedGames(), _servers, SelectedSources());
                        Render();
                    };
                    Grid.SetColumn(check, 0);
                    row.Children.Add(check);
                    Border gameAccent = new Border
                    {
                        Width = 4,
                        Height = 30,
                        CornerRadius = new CornerRadius(2),
                        Background = Brush(WithCardOpacity(GetEventColor(item, now))),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        ToolTip = GameIds.GetDisplayName(item.Game)
                    };
                    Grid.SetColumn(gameAccent, 1);
                    row.Children.Add(gameAccent);
                    StackPanel text = new StackPanel { Margin = new Thickness(9, 8, 10, 7) };
                    text.Children.Add(new TextBlock
                    {
                        Text = item.Title + (string.IsNullOrWhiteSpace(item.GetGachaDisplay()) ? string.Empty : " · " + item.GetGachaDisplay()),
                        FontSize = 12,
                        FontWeight = FontWeights.Normal,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        Foreground = PrimaryText()
                    });
                    text.Children.Add(new TextBlock
                    {
                        Text = GameIds.GetDisplayName(item.Game) + " · " + CalendarViewRules.Category(item) + (item.IsStale ? " · 旧缓存" : "") + "    " + FormatRange(item),
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        FontSize = 11,
                        Margin = new Thickness(0, 3, 0, 0),
                        Foreground = SecondaryText()
                    });
                    Grid.SetColumn(text, 2);
                    row.Children.Add(text);
                    AttachSource(row, item);
                    stack.Children.Add(row);
                    stack.Children.Add(new Border { Height = 1, Background = Brush(Color.FromArgb(45, 120, 128, 138)) });
                }
            }
            panel.Child = stack;
            return panel;
        }

        private static Color GetEventColor(GameEvent item, DateTime now)
        {
            if (string.Equals(item.Game, GameIds.Genshin, StringComparison.OrdinalIgnoreCase)) return Color.FromRgb(158, 190, 221);
            if (string.Equals(item.Game, GameIds.Zzz, StringComparison.OrdinalIgnoreCase)) return Color.FromRgb(229, 184, 138);
            if (string.Equals(item.Game, GameIds.StarRail, StringComparison.OrdinalIgnoreCase)) return Color.FromRgb(184, 177, 218);
            if (string.Equals(item.Game, GameIds.WutheringWaves, StringComparison.OrdinalIgnoreCase)) return Color.FromRgb(151, 201, 207);
            if (string.Equals(item.Game, GameIds.Arknights, StringComparison.OrdinalIgnoreCase)) return Color.FromRgb(147, 188, 177);
            if (string.Equals(item.Game, GameIds.Endfield, StringComparison.OrdinalIgnoreCase)) return Color.FromRgb(178, 205, 150);
            if (string.Equals(item.Game, GameIds.BlueArchive, StringComparison.OrdinalIgnoreCase)) return Color.FromRgb(188, 174, 214);
            return PluginDialog.Tint(item.Game);
        }

        private static Color? GetUrgencyColor(GameEvent item, DateTime now)
        {
            if (!item.EndAt.HasValue) return null;
            TimeSpan remaining = item.EndAt.Value - now;
            if (remaining.TotalSeconds >= 0 && remaining <= TimeSpan.FromHours(24)) return Color.FromRgb(200, 105, 99);
            if (remaining.TotalSeconds >= 0 && remaining <= TimeSpan.FromDays(3)) return Color.FromRgb(203, 165, 92);
            return null;
        }

        private static bool IsEventActive(GameEvent item, DateTime now)
        {
            return item != null && item.StartAt.HasValue && item.StartAt.Value <= now &&
                (!item.EndAt.HasValue || item.EndAt.Value >= now);
        }

        private static string GetDeadlineText(GameEvent item, DateTime now)
        {
            return item.EndAt.HasValue ? item.GetCountdownText(now) : "结束时间待确认";
        }

        private static string FormatCountdown(DateTime deadline, DateTime now)
        {
            TimeSpan difference = deadline - now;
            bool future = difference.TotalSeconds >= 0;
            TimeSpan absolute = difference.Duration();
            int minutes = Math.Max(1, (int)Math.Floor(absolute.TotalMinutes));
            int days = minutes / (24 * 60);
            int hours = (minutes % (24 * 60)) / 60;
            int mins = minutes % 60;
            string value = days > 0 ? days + "天" + (hours > 0 ? hours + "时" : "") :
                (hours > 0 ? hours + "时" + (mins > 0 ? mins + "分" : "") : mins + "分");
            return future ? value : "已过 " + value;
        }

        private static string FormatUntil(DateTime target, DateTime now)
        {
            TimeSpan remaining = target - now;
            if (remaining.TotalSeconds <= 0) return "现在";
            if (remaining.TotalDays >= 1) return Math.Floor(remaining.TotalDays) + "天" + remaining.Hours + "小时";
            if (remaining.TotalHours >= 1) return Math.Floor(remaining.TotalHours) + "小时" + remaining.Minutes + "分";
            return Math.Max(1, (int)Math.Floor(remaining.TotalMinutes)) + "分";
        }

        private static string FormatRange(GameEvent item)
        {
            string start = item.StartAt.HasValue ? item.StartAt.Value.ToString("M.d HH:mm") : "开始待确认";
            string end = item.EndKind == GameEventTimeCertainty.Relative && !string.IsNullOrWhiteSpace(item.EndText)
                ? item.EndText
                : (item.EndAt.HasValue ? item.EndAt.Value.ToString("M.d HH:mm") : "结束待确认");
            return " " + start + "  ～  " + end + " ";
        }

        private static readonly ControlTemplate RoundedButton = CreateRoundedButton();

        private static ControlTemplate CreateRoundedButton()
        {
            return (ControlTemplate)XamlReader.Parse(@"
                <ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                                 xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type Button}'>
                  <Border CornerRadius='8' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}'>
                    <Grid>
                      <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='Center'/>
                      <Border x:Name='feedback' CornerRadius='7' IsHitTestVisible='False'/>
                    </Grid>
                  </Border>
                  <ControlTemplate.Triggers>
                    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='feedback' Property='Background' Value='#254985BE'/></Trigger>
                    <Trigger Property='IsPressed' Value='True'><Setter TargetName='feedback' Property='Background' Value='#464985BE'/></Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>");
        }

        private static void SetButtonIcon(Button button, string path)
        {
            var icon = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(path), Width = 18, Height = 18,
                StrokeThickness = 1.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round, SnapsToDevicePixels = false
            };
            icon.SetBinding(System.Windows.Shapes.Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground") { Source = button });
            button.Content = icon;
            button.Template = RoundedButton;
            System.Windows.Automation.AutomationProperties.SetName(button, button.ToolTip.ToString());
        }

        private Button HeaderButton(string path, string tip)
        {
            Button button = new Button
            {
                Width = 32,
                Height = 32,
                Padding = new Thickness(0),
                Margin = new Thickness(3, 0, 0, 0),
                FontSize = 17,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = PrimaryText(),
                ToolTip = tip,
                Cursor = Cursors.Hand
            };
            SetButtonIcon(button, path);
            return button;
        }

        private Image TryLoadLogo()
        {
            try
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app-logo.png");
                if (!File.Exists(path)) return null;
                BitmapImage image = new BitmapImage();
                image.BeginInit();
                image.UriSource = new Uri(path, UriKind.Absolute);
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.DecodePixelWidth = 64;
                image.EndInit();
                var logo = new Image { Source = image, Width = 22, Height = 22, Stretch = Stretch.Uniform };
                RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
                return logo;
            }
            catch { return null; }
        }

        private void InitializeTray()
        {
            _notifyIcon = new Forms.NotifyIcon();
            try
            {
                using (Stream stream = GetType().Assembly.GetManifestResourceStream("TileIcon"))
                using (var icon = new Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize))
                    _notifyIcon.Icon = (Drawing.Icon)icon.Clone();
            }
            catch { _notifyIcon.Icon = Drawing.SystemIcons.Application; }
            _notifyIcon.Text = "游戏日历";
            _notifyIcon.Visible = true;

            Forms.ContextMenuStrip menu = new Forms.ContextMenuStrip();
            _trayShowItem = new Forms.ToolStripMenuItem("隐藏磁贴");
            Forms.ToolStripMenuItem recover = new Forms.ToolStripMenuItem("找回磁贴");
            Forms.ToolStripMenuItem refresh = new Forms.ToolStripMenuItem("刷新活动");
            Forms.ToolStripMenuItem settings = new Forms.ToolStripMenuItem("设置");
            _trayDesktopItem = new Forms.ToolStripMenuItem("嵌入桌面");
            _trayAutoStartItem = new Forms.ToolStripMenuItem("开机启动");
            Forms.ToolStripMenuItem exit = new Forms.ToolStripMenuItem("退出");

            _trayShowItem.Click += delegate { Dispatcher.BeginInvoke(new Action(ShowOrHide)); };
            recover.Click += delegate { Dispatcher.BeginInvoke(new Action(RecoverFromExternalLaunch)); };
            refresh.Click += delegate { Dispatcher.BeginInvoke(new Action(delegate { RecoverFromExternalLaunch(); RefreshNow(); })); };
            settings.Click += delegate { Dispatcher.BeginInvoke(new Action(delegate { RecoverFromExternalLaunch(); OpenSettingsDialog(); })); };
            _trayDesktopItem.Click += delegate { Dispatcher.BeginInvoke(new Action(ToggleDesktopFromTray)); };
            _trayAutoStartItem.Click += delegate { Dispatcher.BeginInvoke(new Action(ToggleAutoStartFromTray)); };
            exit.Click += delegate { Dispatcher.BeginInvoke(new Action(ExitApplication)); };

            menu.Items.Add(_trayShowItem);
            menu.Items.Add(recover);
            var diagnostics = new Forms.ToolStripMenuItem("复制桌面诊断");
            diagnostics.Click += delegate { Dispatcher.BeginInvoke(new Action(delegate { _desktopHost.CopyDiagnostics(); })); };
            menu.Items.Add(diagnostics);
            menu.Items.Add(ReleaseUpdates.TrayItem(Dispatcher));
            menu.Items.Add(refresh);
            menu.Items.Add(settings);
            var plugins = new Forms.ToolStripMenuItem("游戏与插件");
            plugins.Click += delegate { Dispatcher.BeginInvoke(new Action(delegate { RecoverFromExternalLaunch(); OpenPlugins(); })); };
            menu.Items.Add(plugins);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(_trayDesktopItem);
            menu.Items.Add(_trayAutoStartItem);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(exit);
            menu.Opening += delegate { UpdateTrayText(); };
            _notifyIcon.ContextMenuStrip = menu;
            _notifyIcon.BalloonTipClicked += delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    RecoverFromExternalLaunch();
                    _focusedGame = null;
                    UpdateGameFilterHighlight();
                    _noticeView = true;
                    _tabs.SelectedIndex = SoonTab;
                    Render();
                }));
            };
            _notifyIcon.MouseClick += delegate(object sender, Forms.MouseEventArgs args)
            {
                if (args.Button == Forms.MouseButtons.Left)
                    Dispatcher.BeginInvoke(new Action(RecoverFromExternalLaunch));
            };
            UpdateTrayText();
        }

        private void HideToTray()
        {
            AppDiagnostics.Log("Hide to tray requested.");
            _desktopHost.HiddenToTray = true;
            Hide();
            UpdateTrayText();
        }

        private void ShowOrHide()
        {
            if (_desktopHost.IsShowing) HideToTray();
            else RecoverFromExternalLaunch();
        }

        private void UpdateTrayText()
        {
            if (_notifyIcon == null) return;
            int count = GetVisibleEvents(DateTime.Now, DisplayedGames()).Count;
            _notifyIcon.Text = "游戏日历 · 当前范围 " + count + " 项活动";
            if (_trayShowItem != null) _trayShowItem.Text = _desktopHost.IsShowing ? "隐藏磁贴" : "显示磁贴";
            if (_topmostMenu != null)
            {
                _topmostMenu.IsEnabled = !_settings.Embedded;
                _topmostMenu.IsChecked = !_settings.Embedded && _settings.Topmost;
            }
            if (_trayDesktopItem != null)
            {
                _trayDesktopItem.Checked = _settings.Embedded;
                _trayDesktopItem.Text = DesktopEnvironment.IsThirdPartyDesktopActive() ? "桌面嵌入（酷呆）" : "桌面嵌入";
            }
            if (_trayAutoStartItem != null) _trayAutoStartItem.Checked = AutoStartManager.IsEnabled();
        }

        private void ToggleDesktopFromTray()
        {
            if (_desktopHost.HiddenToTray) RecoverFromExternalLaunch();
            _settings.Embedded = !_settings.Embedded;
            if (_settings.Embedded)
            {
                if (!_desktopHost.Embed(this))
                {
                    _settings.Embedded = false;
                    _desktopHost.Detach();
                    RecoverFromExternalLaunch();
                }
                else _desktopHost.MakeVisible(this, false);
            }
            else
            {
                _desktopHost.Detach();
                RecoverFromExternalLaunch();
            }
            Topmost = !_settings.Embedded && _settings.Topmost;
            if (_embeddedMenu != null) _embeddedMenu.IsChecked = _settings.Embedded;
            SaveSettings();
            UpdateTrayText();
        }

        private void ToggleAutoStartFromTray()
        {
            try
            {
                bool enabled = !AutoStartManager.IsEnabled();
                AutoStartManager.SetEnabled(enabled);
                _settings.AutoStart = enabled;
                SaveSettings();
            }
            catch (Exception ex)
            {
                MessageBox.Show("开机启动设置失败：" + ex.Message, "游戏日历", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            UpdateTrayText();
        }

        private void ExitApplication()
        {
            _reallyExit = true;
            Close();
            Application.Current.Shutdown();
        }

        private CalendarTimelineSettings LoadSettings()
        {
            var defaults = new CalendarTimelineSettings();
            try
            {
                var settings = StorageService.ReadSettings<CalendarTimelineSettings>(_settingsFile);
                if (settings == null) return defaults;
                if (settings.EnabledGames == null)
                    throw new SerializationException("缺少游戏选择。");
                if (double.IsNaN(settings.Width) || settings.Width < 420 || settings.Width > 1200) settings.Width = defaults.Width;
                if (double.IsNaN(settings.Height) || settings.Height < 460 || settings.Height > 1300) settings.Height = defaults.Height;
                if (double.IsNaN(settings.Left) || double.IsInfinity(settings.Left)) settings.Left = defaults.Left;
                if (double.IsNaN(settings.Top) || double.IsInfinity(settings.Top)) settings.Top = defaults.Top;
                return settings;
            }
            catch (Exception ex)
            {
                throw new IOException("无法读取设置，原文件已保留。请解除文件占用后重试，或从 .bak 备份恢复。\n" +
                    _settingsFile + "\n" + ex.Message, ex);
            }
        }

        private bool SaveSettings(bool warn = true)
        {
            try
            {
                StorageService.WriteSettings(_settingsFile, _settings);
                _saveFailed = false;
                return true;
            }
            catch (Exception ex)
            {
                AppDiagnostics.Log("Timeline settings save failed: " + ex.Message);
                if (warn && !_saveFailed)
                {
                    _saveFailed = true;
                    MessageBox.Show("未能保存设置，请检查磁盘空间和目录权限。\n" + _settingsFile,
                        "游戏日历", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                return false;
            }
        }

        private static double SafeLeft(double left, double width)
        {
            double min = SystemParameters.VirtualScreenLeft;
            double max = min + SystemParameters.VirtualScreenWidth - Math.Min(width, 100);
            return double.IsNaN(left) || left < min - width + 100 || left > max ? min + 80 : left;
        }

        private static double SafeTop(double top, double height)
        {
            double min = SystemParameters.VirtualScreenTop;
            double max = min + SystemParameters.VirtualScreenHeight - Math.Min(height, 100);
            return double.IsNaN(top) || top < min - height + 100 || top > max ? min + 80 : top;
        }

        private static SolidColorBrush Brush(string value)
        {
            try { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(value)); }
            catch { return new SolidColorBrush(Colors.Transparent); }
        }

        private static SolidColorBrush Brush(Color value)
        {
            SolidColorBrush brush = new SolidColorBrush(value);
            brush.Freeze();
            return brush;
        }

        [DataContract]
        private sealed class CalendarTimelineSettings
        {
            [DataMember(Order = 1)] public double Left { get; set; }
            [DataMember(Order = 2)] public double Top { get; set; }
            [DataMember(Order = 3)] public double Width { get; set; }
            [DataMember(Order = 4)] public double Height { get; set; }
            [DataMember(Order = 5)] public bool Topmost { get; set; }
            [DataMember(Order = 6)] public bool Embedded { get; set; }
            [DataMember(Order = 7)] public string Appearance { get; set; }
            [DataMember(Order = 8)] public List<string> EnabledGames { get; set; }
            [DataMember(Order = 9)] public bool Locked { get; set; }
            [DataMember(Order = 10)] public bool AutoStart { get; set; }
            [DataMember(Order = 11)] public double? BackgroundOpacity { get; set; }
            [DataMember(Order = 12)] public string BackgroundColor { get; set; }
            [DataMember(Order = 13)] public double? CardOpacity { get; set; }
            [DataMember(Order = 14)] public Dictionary<string, string> GameEventSources { get; set; }
            [DataMember(Order = 15, EmitDefaultValue=false)] public List<CalendarPlugin> Plugins { get; set; }
            [DataMember(Order = 16)] public int SourceDefaultsVersion { get; set; }
            [DataMember(Order = 17)] public int HorizonDays { get; set; }
            [DataMember(Order = 18)] public string Category { get; set; }
            [DataMember(Order = 19)] public List<int> ReminderHours { get; set; }
            [DataMember(Order = 20)] public List<string> MutedGames { get; set; }
            [DataMember(Order = 21)] public Dictionary<string,long> SentReminders { get; set; }
            [DataMember(Order = 22)] public bool SkipWelcome { get; set; }

            public CalendarTimelineSettings()
            {
                Left = 80;
                Top = 70;
                Width = 720;
                Height = 700;
                Topmost = false;
                Embedded = false;
                Appearance = "Glass";
                EnabledGames = new List<string>();
                SourceDefaultsVersion = 1;
                Locked = false;
                AutoStart = false;
                BackgroundOpacity = 0.72;
                BackgroundColor = "#1B2332";
                CardOpacity = 0.72;
                GameEventSources = GameIds.AllGames.ToDictionary(delegate(string game) { return game; }, delegate(string game)
                {
                    return GameEventSourceOptions.DefaultForGame(game);
                }, StringComparer.OrdinalIgnoreCase);
            }
        }
    }

    /// <summary>
    /// The calendar uses the same compact, color-first settings layout as the
    /// countdown tile.  Keeping it here avoids coupling the two executables
    /// while preserving the same 0-100% opacity semantics.
    /// </summary>
    public sealed class CalendarSettingsDialog : Window
    {
        private readonly Slider _backgroundSlider;
        private readonly Slider _cardSlider;
        private readonly TextBlock _backgroundLabel;
        private readonly TextBlock _cardLabel;
        private readonly ComboBox _colorBox;
        private readonly CheckBox _embeddedBox;
        private readonly CheckBox _topmostBox;
        private readonly CheckBox _lockedBox;
        private readonly CheckBox _autoStartBox;
        private readonly Dictionary<string, CheckBox> _gameBoxes;
        private readonly Dictionary<string, List<CheckBox>> _sourceBoxes;

        public double BackgroundOpacity { get; private set; }
        public double CardOpacity { get; private set; }
        public string BackgroundColor { get; private set; }
        public bool IsEmbedded { get; private set; }
        public bool AlwaysOnTop { get; private set; }
        public bool Locked { get; private set; }
        public bool AutoStart { get; private set; }
        public List<string> EnabledGames { get; private set; }
        public Dictionary<string, string> GameEventSources { get; private set; }

        public CalendarSettingsDialog(double backgroundOpacity, double cardOpacity, string backgroundColor,
            bool topmost, bool embedded, bool locked, bool autoStart, IEnumerable<string> enabledGames,
            IDictionary<string, string> gameEventSources)
        {
            Title = "游戏日历设置";
            Width = Math.Min(650, Math.Max(320, SystemParameters.WorkArea.Width - 32));
            Height = Math.Min(760, Math.Max(320, SystemParameters.WorkArea.Height - 32));
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            base.Topmost = true;
            FontFamily = new FontFamily("Microsoft YaHei UI");
            Background = Brush("#FBF8F0");
            Foreground = Brush("#263345");
            _gameBoxes = new Dictionary<string, CheckBox>(StringComparer.OrdinalIgnoreCase);
            _sourceBoxes = new Dictionary<string, List<CheckBox>>(StringComparer.OrdinalIgnoreCase);

            StackPanel root = new StackPanel { Margin = new Thickness(24, 18, 24, 24) };
            root.Children.Add(new TextBlock
            {
                Text = "游戏日历设置",
                FontSize = 22,
                FontWeight = FontWeights.Normal,
                Foreground = Brush("#263345"),
                Margin = new Thickness(0, 0, 0, 2)
            });
            root.Children.Add(new TextBlock
            {
                Text = "调整外观、游戏信息源和桌面行为",
                FontSize = 12,
                Foreground = Brush("#776F5D"),
                Margin = new Thickness(0, 0, 0, 8)
            });
            root.Children.Add(Section("外观"));
            root.Children.Add(Label("背景颜色"));

            _colorBox = new ComboBox
            {
                Height = 36,
                Padding = new Thickness(8, 3, 8, 3),
                Background = Brushes.White,
                BorderBrush = Brush("#DCD2B8"),
                BorderThickness = new Thickness(1)
            };
            List<ColorChoice> choices = new List<ColorChoice>
            {
                new ColorChoice("GameCalendar 深蓝（推荐）", "#1B2332"),
                new ColorChoice("暖白灰", "#F4F1EA"),
                new ColorChoice("米白色", "#F8F5EE"),
                new ColorChoice("暖黄色", "#F4D35E"),
                new ColorChoice("奶油色", "#FFF1B8"),
                new ColorChoice("薄荷绿", "#A8DDB5"),
                new ColorChoice("雾霾蓝", "#AFCBE3"),
                new ColorChoice("淡粉色", "#F3B5C3"),
                new ColorChoice("石墨黑", "#34343A")
            };
            foreach (ColorChoice choice in choices) _colorBox.Items.Add(choice);
            ColorChoice selected = choices.FirstOrDefault(delegate(ColorChoice choice)
            {
                return string.Equals(choice.Value, backgroundColor, StringComparison.OrdinalIgnoreCase);
            });
            _colorBox.SelectedItem = selected ?? choices[0];
            root.Children.Add(_colorBox);

            double safeBackground = ClampOpacity(backgroundOpacity);
            double safeCard = ClampOpacity(cardOpacity);
            _backgroundLabel = Label("背景不透明度  " + Math.Round(safeBackground * 100) + "%");
            root.Children.Add(_backgroundLabel);
            _backgroundSlider = new Slider
            {
                Minimum = 0,
                Maximum = 100,
                Value = safeBackground * 100,
                TickFrequency = 1,
                IsSnapToTickEnabled = true,
                Margin = new Thickness(0, 0, 0, 3)
            };
            _backgroundSlider.ValueChanged += delegate
            {
                _backgroundLabel.Text = "背景不透明度  " + Math.Round(_backgroundSlider.Value) + "%";
            };
            root.Children.Add(_backgroundSlider);

            _cardLabel = Label("卡片不透明度  " + Math.Round(safeCard * 100) + "%");
            root.Children.Add(_cardLabel);
            _cardSlider = new Slider
            {
                Minimum = 0,
                Maximum = 100,
                Value = safeCard * 100,
                TickFrequency = 1,
                IsSnapToTickEnabled = true,
                Margin = new Thickness(0, 0, 0, 3)
            };
            _cardSlider.ValueChanged += delegate
            {
                _cardLabel.Text = "卡片不透明度  " + Math.Round(_cardSlider.Value) + "%";
            };
            root.Children.Add(_cardSlider);

            root.Children.Add(Section("显示游戏与信息源"));
            root.Children.Add(Label("添加游戏、切换区服或测试订阅，请打开主菜单的「游戏与插件」。"));
            HashSet<string> selectedGames = new HashSet<string>(enabledGames ?? GameIds.DefaultGames, StringComparer.OrdinalIgnoreCase);
            foreach (string game in GameIds.AllGames)
            {
                string gameName = game;
                Grid gameRow = new Grid { Margin = new Thickness(0, 2, 0, 2) };
                gameRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(132) });
                gameRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                CheckBox gameBox = new CheckBox
                {
                    Content = new TextBlock {Text=GameIds.GetDisplayName(gameName),MaxWidth=110,TextTrimming=TextTrimming.CharacterEllipsis},
                    ToolTip = GameIds.GetDisplayName(gameName)+" · "+GameServerOptions.GetDisplayName(CalendarCatalog.Server(gameName)),
                    IsChecked = selectedGames.Contains(gameName),
                    VerticalAlignment = VerticalAlignment.Center
                };
                WrapPanel sourcePanel = new WrapPanel { Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                string selectedSources = null;
                if (gameEventSources != null) gameEventSources.TryGetValue(gameName, out selectedSources);
                HashSet<string> selectedSourceSet = new HashSet<string>(
                    GameEventSourceOptions.ParseSelection(gameName, selectedSources), StringComparer.OrdinalIgnoreCase);
                List<CheckBox> sourceBoxes = new List<CheckBox>();
                foreach (string source in GameEventSourceOptions.ForGame(gameName))
                {
                    CheckBox sourceBox = new CheckBox
                    {
                        Content = GameEventSourceOptions.GetDisplayName(source),
                        Tag = source,
                        IsChecked = selectedSourceSet.Contains(source),
                        Margin = new Thickness(0, 0, 12, 2)
                    };
                    sourceBoxes.Add(sourceBox);
                    sourcePanel.Children.Add(sourceBox);
                }
                sourcePanel.IsEnabled = gameBox.IsChecked == true;
                gameBox.Checked += delegate { sourcePanel.IsEnabled = true; };
                gameBox.Unchecked += delegate { sourcePanel.IsEnabled = false; };
                _gameBoxes[gameName] = gameBox;
                _sourceBoxes[gameName] = sourceBoxes;
                gameRow.Children.Add(gameBox);
                Grid.SetColumn(sourcePanel, 1);
                gameRow.Children.Add(sourcePanel);
                Border card = new Border
                {
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(9, 6, 9, 6),
                    Background = Brushes.White,
                    BorderBrush = Brush("#E6DDBF"),
                    Margin = new Thickness(0, 0, 0, 4),
                    BorderThickness = new Thickness(1),
                    Child = gameRow
                };
                root.Children.Add(card);
            }

            root.Children.Add(Section("窗口行为"));
            _embeddedBox = new CheckBox
            {
                Content = "嵌入桌面",
                Margin = new Thickness(0, 0, 0, 7),
                IsChecked = embedded
            };
            _embeddedBox.ToolTip = "让磁贴附着在桌面层；普通窗口会自然显示在它前面。";
            _topmostBox = new CheckBox
            {
                Content = "普通模式下置顶",
                Margin = new Thickness(0, 0, 0, 7),
                IsChecked = topmost
            };
            _lockedBox = new CheckBox
            {
                Content = "锁定位置和大小",
                Margin = new Thickness(0, 0, 0, 7),
                IsChecked = locked
            };
            _autoStartBox = new CheckBox
            {
                Content = "开机自动启动",
                IsChecked = autoStart
            };
            root.Children.Add(_embeddedBox);
            root.Children.Add(_topmostBox);
            root.Children.Add(_lockedBox);
            root.Children.Add(_autoStartBox);

            StackPanel buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(24, 10, 24, 12)
            };
            Button cancel = Button("取消", 78);
            Button save = Button("保存", 88);
            cancel.Background = Brushes.Transparent;
            cancel.BorderThickness = new Thickness(0);
            cancel.Opacity = 0.72;
            save.Background = Brush("#EEDAB4");
            save.Foreground = Brush("#59452F");
            save.BorderThickness = new Thickness(0);
            cancel.IsCancel = true;
            save.IsDefault = true;
            save.Click += delegate
            {
                ColorChoice choice = _colorBox.SelectedItem as ColorChoice;
                BackgroundOpacity = _backgroundSlider.Value / 100.0;
                CardOpacity = _cardSlider.Value / 100.0;
                BackgroundColor = choice == null ? "#1B2332" : choice.Value;
                IsEmbedded = _embeddedBox.IsChecked == true;
                AlwaysOnTop = _topmostBox.IsChecked == true;
                Locked = _lockedBox.IsChecked == true;
                AutoStart = _autoStartBox.IsChecked == true;
                EnabledGames = new List<string>();
                GameEventSources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (string game in GameIds.AllGames)
                {
                    if (_gameBoxes[game].IsChecked == true) EnabledGames.Add(game);
                    string[] selectedSources = _sourceBoxes[game]
                        .Where(delegate(CheckBox source) { return source.IsChecked == true; })
                        .Select(delegate(CheckBox source) { return Convert.ToString(source.Tag); })
                        .ToArray();
                    if (selectedSources.Length == 0 && (_gameBoxes[game].IsChecked == true || !GameIds.BuiltIn.Contains(game)))
                    {
                        if (_gameBoxes[game].IsChecked != true)
                        {
                            string previous;
                            if (gameEventSources.TryGetValue(game,out previous)) GameEventSources[game]=previous;
                            continue;
                        }
                        MessageBox.Show(this,"请至少为「" + GameIds.GetDisplayName(game) + "」选择一个信息源。","游戏日历");
                        return;
                    }
                    GameEventSources[game] = GameEventSourceOptions.NormalizeSelection(game, string.Join(",", selectedSources));
                }
                DialogResult = true;
            };
            buttons.Children.Add(cancel);
            buttons.Children.Add(save);

            ScrollViewer scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(0, 0, 3, 0),
                Content = root
            };
            scroll.Resources.Add(typeof(ScrollBar), SlimScrollBarStyle());
            DockPanel dock = new DockPanel();
            DockPanel.SetDock(buttons, Dock.Bottom);
            dock.Children.Add(buttons);
            dock.Children.Add(scroll);
            Content = dock;
        }

        private static double ClampOpacity(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return 0.72;
            return Math.Max(0, Math.Min(1, value));
        }

        private static TextBlock Label(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 13,
                Margin = new Thickness(0, 7, 0, 5),
                Foreground = Brush("#49463D")
            };
        }

        private static TextBlock Section(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 12,
                FontWeight = FontWeights.Normal,
                Foreground = Brush("#88623B"),
                Margin = new Thickness(0, 16, 0, 5)
            };
        }

        private static Button Button(string text, double width)
        {
            return new Button
            {
                Content = text,
                Width = width,
                Height = 32,
                Margin = new Thickness(5, 0, 0, 0),
                Padding = new Thickness(10, 3, 10, 3),
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                Cursor = Cursors.Hand
            };
        }

        private static Style SlimScrollBarStyle()
        {
            Style style = new Style(typeof(ScrollBar));
            style.Setters.Add(new Setter(FrameworkElement.WidthProperty, 7.0));
            style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            style.Setters.Add(new Setter(UIElement.OpacityProperty, 0.0));
            Trigger hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(UIElement.OpacityProperty, 0.86));
            style.Triggers.Add(hover);
            return style;
        }

        private static SolidColorBrush Brush(string value)
        {
            try { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(value)); }
            catch { return new SolidColorBrush(Colors.Black); }
        }

        private sealed class ColorChoice
        {
            public readonly string Name;
            public readonly string Value;

            public ColorChoice(string name, string value)
            {
                Name = name;
                Value = value;
            }

            public override string ToString()
            {
                return Name;
            }
        }
    }
}
