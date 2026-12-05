using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using KeyboardStreamDeck.Models;

namespace KeyboardStreamDeck
{

    public class KeyboardRecorder : IDisposable
    {

        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN     = 0x0100;
        private const int WM_KEYUP       = 0x0101;
        private const int WM_SYSKEYDOWN  = 0x0104;
        private const int WM_SYSKEYUP    = 0x0105;

        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(
            int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(
            IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [StructLayout(LayoutKind.Sequential)]
        private struct KBDLLHOOKSTRUCT
        {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        private IntPtr _hookHandle = IntPtr.Zero;
        private LowLevelKeyboardProc? _hookProc;

        private readonly List<RecordedKeyEvent> _events = new();
        private long _recordStartTick;
        private long _lastEventTick;

        public bool IsRecording => _hookHandle != IntPtr.Zero;

        public uint StopVkCode { get; set; } = 0x79;

        public event EventHandler<string>? KeyRecorded;

        public event EventHandler<(string DisplayName, bool IsKeyDown, int DelayMs, int TotalEvents)>? KeyEventRecorded;

        public event EventHandler? RecordingStopped;

        private struct RecordedKeyEvent
        {
            public uint VkCode;
            public bool IsKeyDown;
            public long TickOffsetMs;
        }

        public void StartRecording()
        {
            if (IsRecording) return;

            _events.Clear();
            _recordStartTick = Environment.TickCount64;
            _lastEventTick = 0;

            _hookProc = HookCallback;
            using var curModule = System.Diagnostics.Process.GetCurrentProcess().MainModule!;
            _hookHandle = SetWindowsHookEx(
                WH_KEYBOARD_LL, _hookProc,
                GetModuleHandle(curModule.ModuleName), 0);

            if (_hookHandle == IntPtr.Zero)
                throw new InvalidOperationException(
                    "Cannot install keyboard hook. Win32Error=" + Marshal.GetLastWin32Error());
        }

        public MacroSequence StopRecording()
        {
            if (_hookHandle != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_hookHandle);
                _hookHandle = IntPtr.Zero;
            }
            _hookProc = null;

            return BuildSequenceFromEvents();
        }

        public void CancelRecording()
        {
            if (_hookHandle != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_hookHandle);
                _hookHandle = IntPtr.Zero;
            }
            _hookProc = null;
            _events.Clear();
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                bool isDown = msg is WM_KEYDOWN or WM_SYSKEYDOWN;
                bool isUp   = msg is WM_KEYUP or WM_SYSKEYUP;

                if (isDown || isUp)
                {
                    var data = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);

                    if (data.vkCode == StopVkCode)
                    {
                        if (isDown)
                        {

                            System.Windows.Application.Current?.Dispatcher?.BeginInvoke(() =>
                            {
                                RecordingStopped?.Invoke(this, EventArgs.Empty);
                            });
                        }

                        return CallNextHookEx(_hookHandle, nCode, wParam, lParam);
                    }

                    long offset = Environment.TickCount64 - _recordStartTick;
                    int gapMs = (int)Math.Min(Math.Max(offset - _lastEventTick, 0), 5000);
                    _lastEventTick = offset;

                    _events.Add(new RecordedKeyEvent
                    {
                        VkCode       = data.vkCode,
                        IsKeyDown    = isDown,
                        TickOffsetMs = offset
                    });

                    string keyName = VkToDisplayName(data.vkCode);
                    int totalCount = _events.Count;

                    if (isDown)
                        KeyRecorded?.Invoke(this, $"[REC] {keyName}");

                    System.Windows.Application.Current?.Dispatcher?.BeginInvoke(() =>
                    {
                        KeyEventRecorded?.Invoke(this, (keyName, isDown, gapMs, totalCount));
                    });
                }
            }

            return CallNextHookEx(_hookHandle, nCode, wParam, lParam);
        }

        private MacroSequence BuildSequenceFromEvents()
        {
            var sequence = new MacroSequence();
            if (_events.Count == 0) return sequence;

            long lastEventTick = 0;

            foreach (var ev in _events)
            {
                int gapMs = (int)Math.Min(Math.Max(ev.TickOffsetMs - lastEventTick, 0), 5000);
                lastEventTick = ev.TickOffsetMs;

                sequence.Steps.Add(new KeyPressStep
                {
                    VkCode      = (ushort)ev.VkCode,
                    IsKeyDown   = ev.IsKeyDown,
                    DisplayName = VkToDisplayName(ev.VkCode),
                    DelayMs     = gapMs
                });
            }

            return sequence;
        }

        private static string VkToDisplayName(uint vk) => vk switch
        {
            >= 0x30 and <= 0x39 => ((char)vk).ToString(),
            >= 0x41 and <= 0x5A => ((char)vk).ToString(),
            0x20 => "Space",
            0x0D => "Enter",
            0x1B => "Escape",
            0x09 => "Tab",
            0x08 => "Backspace",
            0x2E => "Delete",
            0x2D => "Insert",
            0x24 => "Home",
            0x23 => "End",
            0x21 => "PageUp",
            0x22 => "PageDown",
            0x25 => "Left",
            0x26 => "Up",
            0x27 => "Right",
            0x28 => "Down",
            0x10 => "Shift",
            0xA0 => "LShift",
            0xA1 => "RShift",
            0x11 => "Ctrl",
            0xA2 => "LCtrl",
            0xA3 => "RCtrl",
            0x12 => "Alt",
            0xA4 => "LAlt",
            0xA5 => "RAlt",
            0x5B => "LWin",
            0x5C => "RWin",
            0x14 => "CapsLock",
            >= 0x70 and <= 0x87 => $"F{vk - 0x6F}",
            _ => $"VK_0x{vk:X2}"
        };

        public void Dispose() => CancelRecording();
    }
}
