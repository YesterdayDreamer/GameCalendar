using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace LittleCountdown
{
    internal static class CalendarTimelineTests
    {
        private static int checks;
        private static void Check(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException("Timeline test: " + label);
            ++checks;
        }

        internal static void Run()
        {
            checks = 0;
            DateTime boundary = new DateTime(2026, 12, 28, 4, 0, 0);
            var weekly = new GameEvent { Game = GameIds.Genshin, Title = "周本", RecurrenceId = "weekly",
                RecurrenceText = "每周", EndAt = boundary, EndKind = GameEventTimeCertainty.Explicit };
            var list = new List<GameEvent> { weekly };
            Check(!CalendarViewRules.RefreshLocal(list, boundary.AddSeconds(-10), boundary.AddMinutes(-1)), "early refresh");
            Check(CalendarViewRules.RefreshLocal(list, boundary, boundary.AddMinutes(-1)), "Monday boundary");
            weekly.IsCompleted = true;
            Check(CalendarViewRules.RefreshLocal(list, boundary.AddSeconds(20), boundary.AddSeconds(-10)), "completed cycle rollover");
            Check(CalendarViewRules.RefreshLocal(new List<GameEvent>(), boundary.AddHours(1), boundary), "sleep gap");
            weekly.IsCompleted = false;
            var sent = new Dictionary<string,long>();
            var muted = new List<string>();
            var hours = new List<int> { 1, 6, 24 };
            Func<int,int> notify = remaining => CalendarViewRules.CollectReminders(list, boundary.AddHours(-remaining), hours, muted, sent).Count;
            Check(notify(25) == 0 && notify(24) == 1 && notify(23) == 0, "24h reminder");
            Check(notify(6) == 1 && notify(5) == 0 && notify(1) == 1 && notify(1) == 0, "6h and 1h reminders");
            Check(notify(0) == 0 && sent.Count == 0, "expired cleanup");
            list.Add(weekly.Clone(false));
            GameEvent claim = weekly.Clone(false);
            claim.DeadlineKind = "task-claim";
            list.Add(claim);
            Check(notify(1) == 2 && notify(1) == 0, "merge duplicates but not deadline types");
            sent.Clear();
            muted.Add(weekly.Game);
            Check(notify(1) == 0, "muted game");
            muted.Clear();
            weekly.IsCompleted = true;
            list[1].IsStale = true;
            claim.EndKind = GameEventTimeCertainty.Inferred;
            Check(notify(1) == 0, "completed stale and estimated deadlines");
            Check(CalendarViewRules.Category(claim) == "领奖", "claim category");
            Check(CalendarViewRules.Horizon(7, 460) == 7 && CalendarViewRules.Horizon(0, 460) == 1, "fixed and automatic horizon");

            string path = Path.Combine(Path.GetTempPath(), "GameCalendar-check-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            try
            {
                string locked = Path.Combine(path, "blocked");
                File.WriteAllText(locked, "fixture");
                Check(StorageService.ResolveDirectory(locked, path) == Path.Combine(path, "GameCalendar"), "separate fallback");
                CalendarTimelineWindow.VerifySettings(path, Check);
            }
            finally { Directory.Delete(path, true); }
            Console.WriteLine("TIMELINE_TESTS_OK checks=" + checks);
        }
    }

    public sealed partial class CalendarTimelineWindow
    {
        internal static void VerifySettings(string path, Action<bool,string> check)
        {
            // Never show these windows. No tray, timer or network activity.
            var window = new CalendarTimelineWindow(new StorageService(path));
            check(window.SelectedGames().Count == 0 && !window._refreshButton.IsEnabled, "first launch offline");
            check(window._settings.ReminderHours.Count == 0, "reminders opt in");
            window._settings.EnabledGames.Add(GameIds.Genshin);
            var now = DateTime.Now;
            var expired = new GameEvent { Game = GameIds.Genshin, RecurrenceId = "gamecal-genshin-weekly",
                RecurrenceText = "每周", EndAt = now.AddSeconds(-1), CycleKey = "old-cycle", IsCompleted = true };
            window._snapshot = new GameEventSyncSnapshot(new[] { expired });
            window.Render();
            var weekly = window._snapshot.Events.Single(e => e.RecurrenceId == expired.RecurrenceId);
            check(weekly.EndAt > now && weekly.CycleKey != expired.CycleKey && !weekly.IsCompleted,
                "expired local weekly refreshes without network");
            var oldSnapshot = window._snapshot;
            window.Render(true);
            check(oldSnapshot != window._snapshot, "resume rebuilds local snapshot");
            var game = new GameEvent { Game = GameIds.Genshin, Title = "示例活动", EndAt = now.AddHours(23),
                EndKind = GameEventTimeCertainty.Explicit, Category = GameEventCategories.Shop };
            var future = game.Clone(false);
            future.EndAt = now.AddHours(25);
            window._snapshot = new GameEventSyncSnapshot(new[] { game, future });
            window._tabs.SelectedIndex = SoonTab;
            window._settings.Category = "商店";
            var visible = window.GetVisibleEvents(now, window.DisplayedGames());
            check(visible.Count == 1 && visible[0] == game, "24h deadline tab");
            window._settings.Category = "领奖";
            check(window.GetVisibleEvents(now, window.DisplayedGames()).Count == 0, "category filter");
            window._noticeView = true;
            check(window.GetVisibleEvents(now, window.DisplayedGames()).Count == 1, "balloon shows matching deadlines");
            window._tabs.SelectedIndex = 0;
            check(!window._noticeView && window._settings.Category == "领奖", "notification preserves saved filter");
            window._settings.Category = "";
            window.BuildGameFilterButtons();
            window.Render();
            var root = (Grid)window.Content;
            var compact = new Size(420, 460);
            root.Measure(compact);
            root.Arrange(new Rect(compact));
            root.UpdateLayout();
            check(window._tabs.Items.OfType<TabItem>().All(tab => tab.ActualWidth > 0 &&
                tab.TranslatePoint(new Point(tab.ActualWidth, 0), root).X <= compact.Width),
                "compact view displays all tabs");
            window._settings.HorizonDays = 7;
            window._settings.ReminderHours.Add(6);
            string file = window._settingsFile;
            StorageService.WriteSettings(file, window._settings);
            window._settings.HorizonDays = 30;
            StorageService.WriteSettings(file, window._settings);
            var restored = window.LoadSettings();
            check(restored.EnabledGames.Contains(GameIds.Genshin) && restored.HorizonDays == 30 &&
                restored.ReminderHours.Contains(6), "settings round trip");
            check(StorageService.ReadSettings<CalendarTimelineSettings>(file + ".bak").HorizonDays == 7, "backup");
            bool refused = false;
            using (File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                try { window.LoadSettings(); }
                catch (IOException) { refused = true; }
            }
            check(refused && window.LoadSettings().HorizonDays == 30, "locked file remains intact");
            File.WriteAllText(file, "{");
            refused = false;
            try { window.LoadSettings(); }
            catch (IOException) { refused = true; }
            check(refused && File.ReadAllText(file) == "{", "corrupt file remains intact");
            var settings = new CalendarSettingsDialog(.7, .7, "#1B2332", false, false, false, false,
                window.SelectedGames(), window.SelectedSources());
            var dock = (DockPanel)settings.Content;
            var size = new Size(610, 480);
            dock.Measure(size);
            dock.Arrange(new Rect(size));
            dock.UpdateLayout();
            var buttons = (StackPanel)dock.Children[0];
            check(buttons.ActualHeight >= 30 && buttons.TranslatePoint(new Point(0, buttons.ActualHeight), dock).Y <= 480 &&
                ((ScrollViewer)dock.Children[1]).ScrollableHeight > 0, "settings scroll preserves buttons");
        }
    }
}
