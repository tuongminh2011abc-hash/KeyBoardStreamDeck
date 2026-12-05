using System;

namespace KeyboardStreamDeck
{
    /// <summary>
    /// Service quản lý kết nối thiết bị USB HID và theo dõi trạng thái nhấn giữ (Long Press).
    /// Đóng gói WinUsbHidReader và LongPressTracker thành một interface thống nhất, an toàn và dễ bảo trì.
    /// </summary>
    public class DeviceConnectionService : IDisposable
    {
        private WinUsbHidReader? _reader;
        private LongPressTracker? _longPress;
        private int _defaultThresholdMs = 400;
        private bool _disposed;

        public event EventHandler<string>? StatusChanged;
        public event EventHandler<byte[]>? RawReportReceived;
        public event EventHandler<HidKeyEventArgs>? KeyDown;
        public event EventHandler<HidKeyEventArgs>? KeyUp;
        public event EventHandler<byte>? LongPressTriggered;
        public event EventHandler<bool>? ConnectionStateChanged;

        public bool IsConnected => _reader?.IsConnected == true;

        public void SetLongPressThreshold(int thresholdMs)
        {
            _defaultThresholdMs = thresholdMs;
            if (_longPress != null)
            {
                _longPress.DefaultThresholdMs = thresholdMs;
            }
        }

        public bool Connect(int vid = WinUsbHidReader.LOGITECH_VID, int pid = WinUsbHidReader.KEYBOARD_PID)
        {
            Disconnect();

            _longPress = new LongPressTracker
            {
                DefaultThresholdMs = _defaultThresholdMs
            };
            _longPress.LongPressTriggered += OnInternalLongPressTriggered;

            _reader = new WinUsbHidReader();
            _reader.StatusChanged += OnInternalStatusChanged;
            _reader.RawReportReceived += OnInternalRawReportReceived;
            _reader.KeyDown += OnInternalKeyDown;
            _reader.KeyUp += OnInternalKeyUp;

            bool ok = _reader.Connect(vid, pid);
            ConnectionStateChanged?.Invoke(this, ok);
            return ok;
        }

        public void Disconnect()
        {
            if (_reader != null)
            {
                _reader.StatusChanged -= OnInternalStatusChanged;
                _reader.RawReportReceived -= OnInternalRawReportReceived;
                _reader.KeyDown -= OnInternalKeyDown;
                _reader.KeyUp -= OnInternalKeyUp;
                _reader.Disconnect();
                _reader.Dispose();
                _reader = null;
            }

            if (_longPress != null)
            {
                _longPress.LongPressTriggered -= OnInternalLongPressTriggered;
                _longPress = null;
            }

            ConnectionStateChanged?.Invoke(this, false);
        }

        public void CheckPendingLongPress(Func<byte, int?>? getThresholdForKey = null)
        {
            _longPress?.CheckPending(getThresholdForKey);
        }

        public bool HandleKeyUpForLongPress(byte hidCode)
        {
            // Trả về true nếu là ShortPress (tức là chưa kích hoạt LongPress)
            return _longPress?.OnKeyUp(hidCode) ?? true;
        }

        private void OnInternalStatusChanged(object? sender, string msg)
            => StatusChanged?.Invoke(this, msg);

        private void OnInternalRawReportReceived(object? sender, byte[] report)
            => RawReportReceived?.Invoke(this, report);

        private void OnInternalKeyDown(object? sender, HidKeyEventArgs e)
        {
            _longPress?.OnKeyDown(e.HidKeyCode);
            KeyDown?.Invoke(this, e);
        }

        private void OnInternalKeyUp(object? sender, HidKeyEventArgs e)
        {
            KeyUp?.Invoke(this, e);
        }

        private void OnInternalLongPressTriggered(object? sender, byte hid)
            => LongPressTriggered?.Invoke(this, hid);

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            Disconnect();
            GC.SuppressFinalize(this);
        }
    }
}
