using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace LittleCountdown
{
    public sealed partial class CalendarTimelineWindow
    {
        private bool _pendingForce;
        // Opening a notification temporarily shows all types. Leave saved filters intact.
        private bool _noticeView;
        private bool _saveFailed;
        private StackPanel _soonContent;
        private DateTime _lastCheck = DateTime.Now;
        private const int SoonTab = 3;

        private void EnsureCurrentCycle(DateTime now, bool resumed)
        {
            if (resumed || CalendarViewRules.RefreshLocal(_snapshot.Events, now, _lastCheck))
                _snapshot = _gameEvents.GetSnapshotForDisplay(SelectedGames(), _servers, SelectedSources());
            _lastCheck = now;
        }

        private void CheckSchedule(bool resumed)
        {
            if (_reallyExit) return;
            DateTime now = DateTime.Now;
            Render(resumed);
            CheckReminders(now);
            if (!_refreshing && _settings.EnabledGames.Count > 0 &&
                _gameEvents.ShouldRefresh(SelectedGames(), _servers, SelectedSources(), GameEventService.DefaultRefreshHours, now))
                RefreshNow(false);
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs args)
        {
            if (args.Mode == PowerModes.Resume && !Dispatcher.HasShutdownStarted)
                Dispatcher.BeginInvoke(new Action(() => CheckSchedule(true)));
        }

        private void CheckReminders(DateTime now)
        {
            if (_notifyIcon == null || _settings.ReminderHours.Count == 0) return;
            var history = new Dictionary<string,long>(_settings.SentReminders);
            var due = CalendarViewRules.CollectReminders(_snapshot.Events, now, _settings.ReminderHours,
                _settings.MutedGames, history);
            if (due.Count == 0) return;
            var item = due[0];
            string title = due.Count == 1 ? GameIds.GetDisplayName(item.Game) + " · 即将截止" :
                "游戏日历 · " + due.Count + " 项即将截止";
            string body = string.Join("\n", due.Take(3).Select(e =>
                e.EndAt.Value.ToString("M.d HH:mm") + "  " + (due.Count > 1 ? GameIds.GetDisplayName(e.Game) + " · " : "") + e.Title));
            if (body.Length > 215) body = body.Substring(0, 214) + "…";
            if (due.Count > 3) body += "\n点击查看全部";
            _notifyIcon.ShowBalloonTip(9000, title, body, Forms.ToolTipIcon.Info);
            _settings.SentReminders = history;
            SaveSettings();
        }

        private MenuItem BuildReminderMenu()
        {
            var menu = new MenuItem { Header = "截止提醒", ToolTip = "仅提醒未完成且截止明确的活动。旧缓存与时间冲突项不会通知。" };
            foreach (int h in CalendarViewRules.ReminderHours)
            {
                int hours = h;
                var option = new MenuItem { Header = "提前 " + hours + " 小时", IsCheckable = true,
                    StaysOpenOnClick = true, IsChecked = _settings.ReminderHours.Contains(hours) };
                option.Click += delegate
                {
                    _settings.ReminderHours.Remove(hours);
                    if (option.IsChecked) _settings.ReminderHours.Add(hours);
                    SaveSettings();
                };
                menu.Items.Add(option);
            }
            var games = new MenuItem { Header = "接收提醒的游戏" };
            foreach (string code in _games)
            {
                string game = code;
                var toggle = new MenuItem { Header = GameIds.GetDisplayName(game), IsCheckable = true,
                    Tag = game, IsChecked = !_settings.MutedGames.Contains(game), StaysOpenOnClick = true };
                toggle.Click += delegate
                {
                    _settings.MutedGames.Remove(game);
                    if (!toggle.IsChecked) _settings.MutedGames.Add(game);
                    SaveSettings();
                };
                games.Items.Add(toggle);
            }
            menu.SubmenuOpened += delegate
            {
                games.IsEnabled = _settings.EnabledGames.Count > 0;
                foreach (var toggle in games.Items.OfType<MenuItem>())
                    toggle.Visibility = _settings.EnabledGames.Contains((string)toggle.Tag) ? Visibility.Visible : Visibility.Collapsed;
            };
            menu.Items.Add(new Separator());
            menu.Items.Add(games);
            return menu;
        }

        private MenuItem BuildFilterMenu()
        {
            var menu = new MenuItem { Header = "范围与类型" };
            AddFilterChoices(menu.Items);
            return menu;
        }

        private void AddFilterChoices(ItemCollection items)
        {
            foreach (int days in CalendarViewRules.Horizons)
            {
                int choice = days;
                string label = days == 0 ? "随窗口高度" : days == 1 ? "今天" : "未来 " + days + " 天";
                var option = new MenuItem { Header = label, IsCheckable = true, IsChecked = _settings.HorizonDays == days };
                option.Click += delegate
                {
                    _settings.HorizonDays = choice;
                    if (_tabs.SelectedIndex == SoonTab) _tabs.SelectedIndex = 0;
                    ApplyFilter();
                };
                items.Add(option);
            }
            items.Add(new Separator());
            foreach (string filter in CalendarViewRules.Filters)
            {
                string choice = filter;
                var option = new MenuItem { Header = choice.Length == 0 ? "全部类型" : choice, IsCheckable = true,
                    IsChecked = _settings.Category == choice };
                option.Click += delegate
                {
                    _settings.Category = choice;
                    ApplyFilter();
                };
                items.Add(option);
            }
        }

        private void ApplyFilter()
        {
            _noticeView = false;
            SaveSettings();
            BuildContextMenu();
            UpdateTrayText();
            Render();
        }

        private void OpenFilters(Button button)
        {
            var menu = new ContextMenu { PlacementTarget = button, Placement = PlacementMode.Bottom,
                Background = Brush("#F7F8FA"), Foreground = Brush("#263345"), FontSize = 12, Padding = new Thickness(6) };
            menu.Resources.Add(typeof(MenuItem), BuildMenuItemStyle());
            menu.Resources.Add(typeof(Separator), BuildSeparatorStyle());
            AddFilterChoices(menu.Items);
            menu.IsOpen = true;
        }

        private Button WelcomeAction(string title, Action action)
        {
            var button = new Button { Content = title, MinWidth = 112, Height = 32, Margin = new Thickness(5, 5, 5, 0),
                Foreground = PrimaryText(), Background = Brush(IsGlassAppearance ? "#435E78" : "#D6EAFB"),
                Template = RoundedButton, FontSize = 12, Cursor = Cursors.Hand };
            button.Click += delegate { action(); };
            return button;
        }

        private void ShowWelcome(StackPanel panel)
        {
            panel.Children.Add(new TextBlock { Text = _settings.SkipWelcome ? "还没有启用游戏" : "选择想跟踪的游戏与区服",
                TextAlignment = TextAlignment.Center, FontSize = 15, Foreground = PrimaryText(), Margin = new Thickness(0, 22, 0, 8) });
            panel.Children.Add(new TextBlock { Text = "在「游戏与插件」中勾选「在日历中显示」。\n保存后将定期访问所选信息源，可随时停用。",
                TextWrapping = TextWrapping.Wrap, LineHeight = 21, TextAlignment = TextAlignment.Center, FontSize = 12,
                Foreground = SecondaryText(), Margin = new Thickness(8, 0, 8, 12) });
            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            actions.Children.Add(WelcomeAction("选择游戏与区服", OpenPlugins));
            if (!_settings.SkipWelcome)
                actions.Children.Add(WelcomeAction("暂时跳过", delegate
                {
                    _settings.SkipWelcome = true;
                    SaveSettings();
                    Render();
                }));
            panel.Children.Add(actions);
        }
    }
}
