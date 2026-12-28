using System;
using System.IO;
using System.Threading;
using System.Windows;

namespace LittleCountdown
{
    internal static class AppDiagnostics
    {
        internal static void Log(string message)
        {
            try
            {
                string directory = StorageService.ApplicationDirectory;
                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, "runtime.log");
                if (File.Exists(path) && new FileInfo(path).Length > 524288)
                    File.WriteAllText(path, string.Empty);
                File.AppendAllText(path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + message + Environment.NewLine);
            }
            catch { }
        }
    }

    internal static class Program
    {
        private const string MutexName = "Local\\LittleCountdown.GameCalendar.SingleInstance";
        private const string ActivateEventName = "Local\\LittleCountdown.GameCalendar.Activate";

        [STAThread]
        public static int Main(string[] args)
        {
            if (args != null && args.Length > 0 && string.Equals(args[0], "--self-test", StringComparison.OrdinalIgnoreCase))
                return RunSelfTest();

            if (args != null && args.Length == 2 && args[0] == "--merge-probe") return GameEventMergeTests.Probe(args[1]);
            bool created;
            using (EventWaitHandle activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName))
            using (Mutex mutex = new Mutex(true, MutexName, out created))
            {
                if (!created)
                {
                    try { activateEvent.Set(); }
                    catch { }
                    return 0;
                }

                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                app.DispatcherUnhandledException += delegate(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs eventArgs)
                {
                    AppDiagnostics.Log("Dispatcher error: " + eventArgs.Exception);
                    MessageBox.Show("游戏日历遇到错误：\n" + eventArgs.Exception.Message,
                        "游戏日历", MessageBoxButton.OK, MessageBoxImage.Error);
                    eventArgs.Handled = true;
                };

                try
                {
                    CalendarTimelineWindow window = new CalendarTimelineWindow();
                    RegisteredWaitHandle registration = ThreadPool.RegisterWaitForSingleObject(
                        activateEvent,
                        delegate
                        {
                            try { window.Dispatcher.BeginInvoke(new Action(window.RecoverFromExternalLaunch)); }
                            catch { }
                        },
                        null,
                        Timeout.Infinite,
                        false);
                    app.MainWindow = window;
                    window.Show();
                    AppDiagnostics.Log("GameCalendar started.");
                    try { app.Run(); }
                    finally { registration.Unregister(null); }
                    return 0;
                }
                catch (Exception ex)
                {
                    AppDiagnostics.Log("Startup error: " + ex);
                    MessageBox.Show("游戏日历无法启动：\n" + ex.Message,
                        "游戏日历", MessageBoxButton.OK, MessageBoxImage.Error);
                    return 1;
                }
            }
        }

        private static int RunSelfTest()
        {
            try
            {
                GameEventMergeTests.Run();
                GameEventRefreshTests.Run();
                PluginTests.Run();
                HoyoAnnouncementTests.Run();
                HypergryphAnnouncementTests.Run();
                ExtraGamesTests.Run();
                CalendarTimelineTests.Run();
                CommunityCatalogTests.Run();
                ReleaseUpdateTests.Run();
            }
            catch (Exception e) { Console.Error.WriteLine("Self test failed: " + e); return 1; }
            if (string.IsNullOrWhiteSpace(GameIds.Genshin) || GameIds.BuiltIn.Length == 0)
                return 1;
            GameEvent sample = new GameEvent
            {
                Game = GameIds.Genshin,
                Title = "测试活动",
                StartAt = DateTime.Now.AddHours(-1),
                EndAt = DateTime.Now.AddHours(2)
            };
            if (!sample.StartAt.HasValue || !sample.EndAt.HasValue || sample.EndAt.Value <= sample.StartAt.Value)
                return 1;
            Console.WriteLine("GAME_CALENDAR_SELF_TEST_OK");
            return 0;
        }
    }
}
