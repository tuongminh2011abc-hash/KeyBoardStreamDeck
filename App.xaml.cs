using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Collections.Generic;
using System.Windows.Media;

namespace KeyboardStreamDeck
{
    public partial class App : Application
    {
        private static Mutex? _singleInstanceMutex;
        private const string MutexName = "Global\\KeyboardStreamDeck_SingleInstance_Mutex_8278";

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern IntPtr FindWindow(string? lpClassName, string lpWindowName);

        private const int SW_RESTORE = 9;

        protected override void OnStartup(StartupEventArgs e)
        {
            // ── Bẫy crash toàn cục (Global Unhandled Exception Handlers) ──
            this.DispatcherUnhandledException += (s, args) =>
            {
                LogCrash("DispatcherUnhandledException", args.Exception);
                MessageBox.Show(
                    L.Pick($"An unexpected error occurred:\n{args.Exception.Message}\n\nDetails have been written to crash.log",
                           $"Đã xảy ra lỗi không xác định:\n{args.Exception.Message}\n\nChi tiết lỗi đã được ghi vào crash.log"),
                    L.Pick("Application Error", "Lỗi ứng dụng"), MessageBoxButton.OK, MessageBoxImage.Error);
                args.Handled = true;
            };

            AppDomain.CurrentDomain.UnhandledException += (s, args) =>
            {
                if (args.ExceptionObject is Exception ex)
                {
                    LogCrash("AppDomain.UnhandledException", ex);
                }
            };

            TaskScheduler.UnobservedTaskException += (s, args) =>
            {
                LogCrash("TaskScheduler.UnobservedTaskException", args.Exception);
                args.SetObserved();
            };

            // ── Single-Instance Protection: Chống chạy nhiều bản sao trùng lặp ──
            _singleInstanceMutex = new Mutex(true, MutexName, out bool createdNew);
            if (!createdNew)
            {
                IntPtr hWnd = FindWindow(null, "KeyboardStreamDeck");
                if (hWnd != IntPtr.Zero)
                {
                    ShowWindow(hWnd, SW_RESTORE);
                    SetForegroundWindow(hWnd);
                }
                else
                {
                    MessageBox.Show(
                        L.Pick("KeyboardStreamDeck is already running (check the System Tray).",
                               "KeyboardStreamDeck đang chạy trong hệ thống (kiểm tra khay hệ thống System Tray)."),
                        L.Pick("Notice", "Thông báo"), MessageBoxButton.OK, MessageBoxImage.Information);
                }

                Shutdown();
                return;
            }

            base.OnStartup(e);
        }

        protected override void OnExit(ExitEventArgs e)
        {
            if (_singleInstanceMutex != null)
            {
                try { _singleInstanceMutex.ReleaseMutex(); } catch { }
                _singleInstanceMutex.Dispose();
                _singleInstanceMutex = null;
            }
            base.OnExit(e);
        }

        private static void LogCrash(string source, Exception ex)
        {
            try
            {
                string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "crash.log");
                string entry = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{source}] {ex}\n----------------------------------------\n";
                File.AppendAllText(logPath, entry);
            }
            catch { }
        }

        public static void ApplyTheme(bool isDark)
        {
            ThemeService.ApplyTheme(isDark ? "MidnightDark" : "Default");
        }
    }
}
