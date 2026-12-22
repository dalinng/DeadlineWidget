using System;
using System.IO;
using System.Runtime;
using System.Threading;
using System.Windows;
using DeadlineWidget.Services;

namespace DeadlineWidget.App
{
    public static class Program
    {
        private const string MutexName = "Local\\DeadlineWidget_SingleInstance_App";
        private const string WakeEventName = "Local\\DeadlineWidget_WakeSignal_App";

        private static volatile bool _stopping = false;
        private static EventWaitHandle _wakeSignal;

        [STAThread]
        public static void Main(string[] args)
        {
            // Enable .NET Multicore JIT startup profile (accelerates warm launches in parallel across CPU cores)
            try
            {
                string cacheDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data");
                if (!Directory.Exists(cacheDir)) Directory.CreateDirectory(cacheDir);
                ProfileOptimization.SetProfileRoot(cacheDir);
                ProfileOptimization.StartProfile("startup.jit");
            }
            catch { }

            Win32Service.EnableDpiAwareness();

            bool createdNew;
            using (var mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    // Another instance is already running -> wake & bring its single window to front, then exit
                    try
                    {
                        using (EventWaitHandle ev = EventWaitHandle.OpenExisting(WakeEventName))
                        {
                            ev.Set();
                        }
                    }
                    catch { }
                    return;
                }

                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                var app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

                var controller = new AppController(baseDir);

                _stopping = false;
                _wakeSignal = new EventWaitHandle(false, EventResetMode.AutoReset, WakeEventName);
                var listener = new Thread((ThreadStart)delegate
                {
                    while (!_stopping)
                    {
                        try
                        {
                            _wakeSignal.WaitOne();
                            if (_stopping) break;
                            app.Dispatcher.BeginInvoke((Action)delegate { controller.BringToFront(); });
                        }
                        catch { break; }
                    }
                });
                listener.IsBackground = true;
                listener.Start();

                app.Startup += delegate { controller.Start(); };
                app.Exit += delegate { StopWakeListener(); };
                app.Run();
            }
        }

        public static void StopWakeListener()
        {
            _stopping = true;
            try
            {
                if (_wakeSignal != null)
                {
                    _wakeSignal.Set();
                    _wakeSignal.Dispose();
                    _wakeSignal = null;
                }
            }
            catch { }
        }
    }
}
