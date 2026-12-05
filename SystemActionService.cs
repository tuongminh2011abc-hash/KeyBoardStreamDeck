using System;
using System.Runtime.InteropServices;
using System.Windows;

namespace KeyboardStreamDeck
{
    /// <summary>
    /// Thực thi các tác vụ hệ thống Windows: Lock, Sleep, Screenshot, Mute Mic, Always on Top, Window Control, Clipboard Snippet.
    /// </summary>
    public static class SystemActionService
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOPMOST = 0x00000008;
        private static readonly IntPtr HWND_TOPMOST = new(-1);
        private static readonly IntPtr HWND_NOTOPMOST = new(-2);
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOSIZE = 0x0001;
        private const int SW_MAXIMIZE = 3;
        private const int SW_MINIMIZE = 6;
        private const int SW_RESTORE = 9;

        [DllImport("user32.dll")]
        private static extern bool LockWorkStation();

        [DllImport("powrprof.dll", SetLastError = true)]
        private static extern bool SetSuspendState(bool hibernate, bool forceCritical, bool disableWakeEvent);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool IsZoomed(IntPtr hWnd);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool OpenClipboard(IntPtr hWndNewOwner);

        [DllImport("user32.dll")]
        private static extern bool CloseClipboard();

        [DllImport("user32.dll")]
        private static extern bool EmptyClipboard();

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);

        [DllImport("user32.dll")]
        private static extern IntPtr GetOpenClipboardWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GlobalLock(IntPtr hMem);

        [DllImport("kernel32.dll")]
        private static extern bool GlobalUnlock(IntPtr hMem);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GlobalFree(IntPtr hMem);

        private const uint CF_UNICODETEXT = 13;
        private const uint GMEM_MOVEABLE = 0x0002;

        public static string Execute(string action, string? argument = null)
        {
            switch (action)
            {
                case "LockScreen":
                    LockWorkStation();
                    return "Locked Screen";

                case "Sleep":
                    SetSuspendState(false, true, false);
                    return "Sleeping PC";

                case "Screenshot":
                    SendInputHelper.SendHotkey("Win+Shift+S");
                    return "Snipping Tool";

                case "AlwaysOnTop":
                {
                    IntPtr hwnd = GetForegroundWindow();
                    if (hwnd == IntPtr.Zero) return "No active window";
                    bool isTop = (GetWindowLong(hwnd, GWL_EXSTYLE) & WS_EX_TOPMOST) != 0;
                    SetWindowPos(hwnd, isTop ? HWND_NOTOPMOST : HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE);
                    return isTop ? "Always on Top: OFF" : "Always on Top: ON";
                }

                case "MinimizeWindow":
                {
                    IntPtr hwnd = GetForegroundWindow();
                    if (hwnd != IntPtr.Zero) ShowWindow(hwnd, SW_MINIMIZE);
                    return "Window Minimized";
                }

                case "MaximizeWindow":
                {
                    IntPtr hwnd = GetForegroundWindow();
                    if (hwnd != IntPtr.Zero)
                        ShowWindow(hwnd, IsZoomed(hwnd) ? SW_RESTORE : SW_MAXIMIZE);
                    return "Toggled Maximize";
                }

                case "MuteMic":
                {
                    bool muted = ToggleDefaultMicMute();
                    return muted ? "Mic: MUTED 🔇" : "Mic: ACTIVE 🎙";
                }

                case "ClipboardSnippet":
                {
                    string text = argument ?? string.Empty;
                    if (string.IsNullOrEmpty(text))
                        return "ClipboardSnippet: empty text";

                    if (!TrySetClipboardText(text, out string? error))
                        return error ?? "Clipboard busy, failed to paste snippet";

                    // Đợi nhẹ để OS ổn định clipboard rồi mới gửi Ctrl+V
                    System.Threading.Thread.Sleep(20);
                    SendInputHelper.SendHotkey("Ctrl+V");
                    return "Pasted Snippet";
                }

                default:
                    return $"Unknown system action: {action}";
            }
        }

        /// <summary>
        /// Ghi Unicode text trực tiếp vào Windows Clipboard bằng Win32 API (không qua OLE/Dispatcher)
        /// để tránh lỗi CLIPBRD_E_CANT_OPEN và không làm nghẽn UI thread khi retry.
        /// </summary>
        private static bool TrySetClipboardText(string text, out string? error)
        {
            error = null;
            const int maxRetries = 15;
            const int retryDelayMs = 25;

            bool opened = false;
            for (int attempt = 0; attempt < maxRetries; attempt++)
            {
                if (OpenClipboard(IntPtr.Zero))
                {
                    opened = true;
                    break;
                }
                if (attempt < maxRetries - 1)
                    System.Threading.Thread.Sleep(retryDelayMs);
            }

            if (!opened)
            {
                IntPtr owner = GetOpenClipboardWindow();
                if (owner != IntPtr.Zero)
                {
                    GetWindowThreadProcessId(owner, out uint pid);
                    try
                    {
                        string procName = System.Diagnostics.Process.GetProcessById((int)pid).ProcessName;
                        error = $"Clipboard busy (locked by {procName})";
                        return false;
                    }
                    catch { }
                }
                error = "Clipboard busy, failed to paste snippet";
                return false;
            }

            IntPtr hGlobal = IntPtr.Zero;
            try
            {
                EmptyClipboard();
                int byteCount = (text.Length + 1) * 2;
                hGlobal = GlobalAlloc(GMEM_MOVEABLE, (UIntPtr)byteCount);
                if (hGlobal == IntPtr.Zero)
                {
                    error = "Clipboard GlobalAlloc failed";
                    return false;
                }

                IntPtr ptr = GlobalLock(hGlobal);
                if (ptr == IntPtr.Zero)
                {
                    GlobalFree(hGlobal);
                    hGlobal = IntPtr.Zero;
                    error = "Clipboard GlobalLock failed";
                    return false;
                }

                try
                {
                    Marshal.Copy(text.ToCharArray(), 0, ptr, text.Length);
                    Marshal.WriteInt16(ptr, text.Length * 2, 0);
                }
                finally
                {
                    GlobalUnlock(hGlobal);
                }

                if (SetClipboardData(CF_UNICODETEXT, hGlobal) == IntPtr.Zero)
                {
                    GlobalFree(hGlobal);
                    hGlobal = IntPtr.Zero;
                    error = "Clipboard SetClipboardData failed";
                    return false;
                }

                // Hệ thống đã tiếp quản hGlobal sau SetClipboardData thành công
                hGlobal = IntPtr.Zero;
                return true;
            }
            finally
            {
                CloseClipboard();
                if (hGlobal != IntPtr.Zero)
                    GlobalFree(hGlobal);
            }
        }

        public static bool ToggleDefaultMicMute()
        {
            IMMDeviceEnumerator? enumerator = null;
            IMMDevice? device = null;
            IAudioEndpointVolume? volume = null;
            try
            {
                var enumeratorType = Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"));
                if (enumeratorType == null) throw new InvalidOperationException("MMDeviceEnumerator unavailable");

                enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(enumeratorType)!;
                // eCapture = 1, eCommunications = 2 (fallback eMultimedia = 1)
                int hr = enumerator.GetDefaultAudioEndpoint(1, 2, out device);
                if (hr != 0 || device == null)
                    hr = enumerator.GetDefaultAudioEndpoint(1, 1, out device);
                if (hr != 0 || device == null)
                    throw new InvalidOperationException("No microphone capture device found.");

                Guid iidEndpointVolume = new Guid("5CDF2C82-841E-4546-9722-0CF74078229A");
                Marshal.ThrowExceptionForHR(device.Activate(ref iidEndpointVolume, 23, IntPtr.Zero, out object objVol));
                volume = (IAudioEndpointVolume)objVol;

                Marshal.ThrowExceptionForHR(volume.GetMute(out bool isMuted));
                bool nextMuted = !isMuted;
                Guid empty = Guid.Empty;
                Marshal.ThrowExceptionForHR(volume.SetMute(nextMuted, ref empty));
                return nextMuted;
            }
            finally
            {
                if (volume != null) Marshal.ReleaseComObject(volume);
                if (device != null) Marshal.ReleaseComObject(device);
                if (enumerator != null) Marshal.ReleaseComObject(enumerator);
            }
        }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            int EnumAudioEndpoints(int dataFlow, int dwStateMask, out IntPtr ppDevices);
            [PreserveSig]
            int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice? ppEndpoint);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            [PreserveSig]
            int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        }

        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioEndpointVolume
        {
            int RegisterControlChangeNotify(IntPtr pNotify);
            int UnregisterControlChangeNotify(IntPtr pNotify);
            int GetChannelCount(out uint pnChannelCount);
            int SetMasterVolumeLevel(float fLevelDB, ref Guid pguidEventContext);
            int SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventContext);
            int GetMasterVolumeLevel(out float pfLevelDB);
            int GetMasterVolumeLevelScalar(out float pfLevel);
            int SetChannelVolumeLevel(uint nChannel, float fLevelDB, ref Guid pguidEventContext);
            int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, ref Guid pguidEventContext);
            int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
            int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
            [PreserveSig]
            int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid pguidEventContext);
            [PreserveSig]
            int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
        }
    }
}
