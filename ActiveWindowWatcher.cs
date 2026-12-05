using System;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace KeyboardStreamDeck
{
    /// <summary>
    /// Theo dõi cửa sổ đang được focus trên Windows để tự động chuyển Profile (Smart Profiles).
    /// </summary>
    public sealed class ActiveWindowWatcher : IDisposable
    {
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool QueryFullProcessImageName(IntPtr hProcess, uint dwFlags, System.Text.StringBuilder lpExeName, ref uint lpdwSize);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

        private readonly DispatcherTimer _timer;
        private IntPtr _lastHwnd = IntPtr.Zero;
        private string _lastProcessName = string.Empty;

        public event EventHandler<string>? ForegroundProcessChanged;

        public ActiveWindowWatcher()
        {
            _timer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromMilliseconds(350)
            };
            _timer.Tick += Timer_Tick;
        }

        public bool IsRunning => _timer.IsEnabled;

        public void Start()
        {
            _lastHwnd = IntPtr.Zero;
            _lastProcessName = string.Empty;
            _timer.Start();
        }

        public void Stop()
        {
            _timer.Stop();
        }

        private void Timer_Tick(object? sender, EventArgs e)
        {
            try
            {
                IntPtr hwnd = GetForegroundWindow();
                if (hwnd == IntPtr.Zero || hwnd == _lastHwnd) return;
                _lastHwnd = hwnd;

                GetWindowThreadProcessId(hwnd, out uint pid);
                if (pid == 0) return;

                string? procName = GetProcessNameById(pid);
                if (string.IsNullOrEmpty(procName) || procName == _lastProcessName) return;

                _lastProcessName = procName;
                ForegroundProcessChanged?.Invoke(this, procName);
            }
            catch
            {
                // Ignore protected/exited processes
            }
        }

        private static string? GetProcessNameById(uint pid)
        {
            IntPtr hProcess = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (hProcess == IntPtr.Zero) return null;

            try
            {
                uint capacity = 1024;
                var exePath = new System.Text.StringBuilder((int)capacity);
                if (!QueryFullProcessImageName(hProcess, 0, exePath, ref capacity))
                    return null;

                string fileName = System.IO.Path.GetFileNameWithoutExtension(exePath.ToString());
                return string.IsNullOrEmpty(fileName) ? null : fileName.ToLowerInvariant();
            }
            finally
            {
                CloseHandle(hProcess);
            }
        }

        public void Dispose()
        {
            _timer.Stop();
            _timer.Tick -= Timer_Tick;
        }
    }
}
