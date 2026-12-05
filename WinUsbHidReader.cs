using System;
using System.Buffers;
using System.Runtime.InteropServices;
using System.Threading;

namespace KeyboardStreamDeck
{

    public class WinUsbHidReader : IDisposable
    {

        public const int LOGITECH_VID = 0x046D;
        public const int KEYBOARD_PID = 0xC31C;

        // ── Fallback pipe ID nếu auto-detect thất bại ──
        private const byte PIPE_ID_FALLBACK = 0x81;
        // ── Giá trị pipe được phát hiện động trong Connect() ──
        private byte _pipeId            = PIPE_ID_FALLBACK;
        // ── Kích thước gói tối đa, được cập nhật sau khi tìm thấy pipe ──
        private int  _maxPacketSize     = 8;

        // ── Chế độ phân tích HID report ──
        private enum HidReportMode { Unknown, Standard6KRO, BitmapNKRO }
        private HidReportMode _hidMode = HidReportMode.Unknown;

        // ── Win32 error codes for structured error handling ──
        private const int ERROR_ACCESS_DENIED            = 5;
        private const int ERROR_SHARING_VIOLATION        = 32;
        private const int ERROR_OPERATION_ABORTED        = 995;
        private const int ERROR_DEVICE_NOT_CONNECTED     = 1167;
        private const int ERROR_SEM_TIMEOUT              = 121;

        // ── Native resource handles wrapped in SafeHandle ──
        private SafeDeviceHandle?  _deviceHandle;
        private SafeWinUsbHandle?  _usbHandle;

        private Thread?        _readThread;
        private volatile bool  _running;

        // ── Pre-allocated buffer for key state comparison (zero-allocation) ──
        // Khởi tạo đủ lớn cho NKRO Bitmap (tối đa 32 byte payload)
        private byte[] _prevKeys = new byte[32];

        public event EventHandler<HidKeyEventArgs>? KeyDown;
        public event EventHandler<HidKeyEventArgs>? KeyUp;
        public event EventHandler<byte[]>?          RawReportReceived;
        public event EventHandler<string>?          StatusChanged;

        private bool _disposed;

        public bool IsConnected => _usbHandle is { IsInvalid: false, IsClosed: false } && _running;

        public bool Connect(int vid = LOGITECH_VID, int pid = KEYBOARD_PID)
        {
            Disconnect();

            try
            {

                RaiseStatus(" Searching for device path... ");
                string? path = FindDevicePath(vid, pid);

                if (path == null)
                {
                    RaiseStatus($" Could not find VID=0x{vid:X4} PID=0x{pid:X4}");
                    RaiseStatus("    Verify that Zadig has installed the WinUSB driver.");
                    return false;
                }

                RaiseStatus($" Device path: ...{path[Math.Max(0, path.Length - 50)..]}");

                var deviceHandle = new SafeDeviceHandle(WinUsbNative.CreateFile(
                    path,
                    WinUsbNative.GENERIC_READ | WinUsbNative.GENERIC_WRITE,
                    WinUsbNative.FILE_SHARE_READ | WinUsbNative.FILE_SHARE_WRITE,
                    IntPtr.Zero,
                    WinUsbNative.OPEN_EXISTING,
                    WinUsbNative.FILE_FLAG_OVERLAPPED,
                    IntPtr.Zero));

                if (deviceHandle.IsInvalid)
                {
                    int err = Marshal.GetLastWin32Error();
                    RaiseStatus($" CreateFile failed. Win32Error={err}");
                    if (err == ERROR_ACCESS_DENIED)       RaiseStatus("    Error 5 = Access Denied: try running the app as Administrator");
                    if (err == ERROR_SHARING_VIOLATION)    RaiseStatus("    Error 32 = Sharing Violation: device is in use by another process");
                    deviceHandle.Dispose();
                    return false;
                }
                RaiseStatus(" CreateFile succeeded");

                if (!WinUsbNative.WinUsb_Initialize(deviceHandle.DangerousGetHandle(), out IntPtr usbPtr))
                {
                    int err = Marshal.GetLastWin32Error();
                    RaiseStatus($" WinUsb_Initialize failed. Win32Error={err}");
                    deviceHandle.Dispose();
                    return false;
                }
                var usbHandle = new SafeWinUsbHandle(usbPtr);
                RaiseStatus(" WinUsb_Initialize succeeded");

                _deviceHandle = deviceHandle;
                _usbHandle    = usbHandle;

                // ── Auto-detect Interrupt IN pipe trước khi gọi SetPipePolicy ──
                DiscoverInterruptInPipe();

                SendSetIdle();

                SetPipePolicy();

                SetPowerPolicy();

                _running    = true;
                _readThread = new Thread(ReadLoop)
                {
                    IsBackground = true,
                    Name         = "WinUSB-ReadPipe",
                    Priority     = ThreadPriority.AboveNormal
                };
                _readThread.Start();

                RaiseStatus($" Listening on PipeID=0x{_pipeId:X2}. Press a key!");
                return true;
            }
            catch (Exception ex)
            {
                RaiseStatus($" Exception: {ex.Message}");
                Disconnect();
                return false;
            }
        }

        private void SendSetIdle()
        {
            if (_usbHandle == null || _usbHandle.IsInvalid) return;

            var pkt = new WinUsbNative.WINUSB_SETUP_PACKET
            {
                RequestType = 0x21,
                Request     = 0x0A,
                Value       = 0x0000,
                Index       = 0x0000,
                Length      = 0
            };

            bool ok = WinUsbNative.WinUsb_ControlTransfer(
                _usbHandle.DangerousGetHandle(),
                pkt,
                IntPtr.Zero,
                0,
                out _,
                IntPtr.Zero);

            if (ok)
                RaiseStatus($" SET_IDLE sent  keyboard is awake");
            else
            {
                int err = Marshal.GetLastWin32Error();

                RaiseStatus($" SET_IDLE returned Win32Error={err} " +
                            $"(22/31 is normal, continuing)");
            }
        }

        private void SetPipePolicy()
        {
            if (_usbHandle == null || _usbHandle.IsInvalid) return;

            byte val = 1;

            WinUsbNative.WinUsb_SetPipePolicy(
                _usbHandle.DangerousGetHandle(), _pipeId,
                WinUsbNative.AUTO_CLEAR_STALL, 1, ref val);

            RaiseStatus(" Pipe policy: AUTO_CLEAR_STALL");
        }

        private void SetPowerPolicy()
        {
            if (_usbHandle == null || _usbHandle.IsInvalid) return;

            // ── Vô hiệu hóa vĩnh viễn AUTO_SUSPEND: giữ cổng USB luôn hoạt động 24/7 ──
            // Tránh việc Windows đưa thiết bị vào chế độ ngủ sau 5s, gây mất phím bấm đầu tiên
            byte autoSuspend = 0;
            if (WinUsbNative.WinUsb_SetPowerPolicy(
                _usbHandle.DangerousGetHandle(),
                WinUsbNative.AUTO_SUSPEND,
                1,
                ref autoSuspend))
            {
                RaiseStatus(" Power policy: AUTO_SUSPEND disabled (always awake)");
            }
            else
            {
                int err = Marshal.GetLastWin32Error();
                RaiseStatus($" Power policy: AUTO_SUSPEND notice (err={err})");
            }
        }

        // ══════════════════════════════════════════════════════════════════════════
        //  Pipe Discovery — tự động tìm Interrupt IN endpoint
        // ══════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Dùng WinUsb_QueryInterfaceSettings + WinUsb_QueryPipe để tìm pipe
        /// có PipeType=Interrupt và hướng IN (bit7 của PipeId = 1).
        /// Nếu tìm không được, giữ nguyên fallback 0x81 và ghi log cảnh báo.
        /// </summary>
        private void DiscoverInterruptInPipe()
        {
            if (_usbHandle == null || _usbHandle.IsInvalid) return;

            IntPtr usbPtr = _usbHandle.DangerousGetHandle();

            var ifaceDesc = new WinUsbNative.USB_INTERFACE_DESCRIPTOR();
            if (!WinUsbNative.WinUsb_QueryInterfaceSettings(usbPtr, 0, ref ifaceDesc))
            {
                int err = Marshal.GetLastWin32Error();
                RaiseStatus($" WinUsb_QueryInterfaceSettings failed (err={err}), fallback pipe=0x{_pipeId:X2}");
                return;
            }

            RaiseStatus($" Interface has {ifaceDesc.bNumEndpoints} endpoint(s)");

            for (byte idx = 0; idx < ifaceDesc.bNumEndpoints; idx++)
            {
                var pipeInfo = new WinUsbNative.WINUSB_PIPE_INFORMATION();
                if (!WinUsbNative.WinUsb_QueryPipe(usbPtr, 0, idx, ref pipeInfo)) continue;

                bool isInterrupt = pipeInfo.PipeType == WinUsbNative.USBD_PIPE_TYPE_INTERRUPT;
                bool isIn        = (pipeInfo.PipeId & 0x80) != 0;

                RaiseStatus($"   Pipe[{idx}]: Type={pipeInfo.PipeType} Id=0x{pipeInfo.PipeId:X2} " +
                            $"MaxPkt={pipeInfo.MaximumPacketSize} Interval={pipeInfo.Interval}ms");

                if (isInterrupt && isIn)
                {
                    _pipeId        = pipeInfo.PipeId;
                    _maxPacketSize = pipeInfo.MaximumPacketSize > 0
                                     ? pipeInfo.MaximumPacketSize
                                     : 8;

                    // Resize _prevKeys nếu NKRO (gói lớn hơn 8 byte)
                    if (_maxPacketSize > _prevKeys.Length)
                        _prevKeys = new byte[_maxPacketSize];

                    RaiseStatus($" ✓ Discovered Interrupt IN pipe: 0x{_pipeId:X2}, MaxPacket={_maxPacketSize}");
                    return;
                }
            }

            // Không tìm thấy → fallback
            RaiseStatus($" No Interrupt IN pipe found, using fallback 0x{_pipeId:X2}");
        }

        private void ReadLoop()
        {
            // ── Buffer size PHẢI bằng đúng MaximumPacketSize của endpoint (thường là 8 byte) ──
            // Nếu đặt lớn hơn (VD 64 byte), WinUSB sẽ gom nhiều gói 8-byte liên tiếp mới trả về 1 lần → bị delay/nhiều raw!
            int bufferSize = _maxPacketSize > 0 ? _maxPacketSize : 8;
            byte[] buffer = new byte[bufferSize];

            // ── Rent a reusable report buffer from ArrayPool instead of new byte[] each read ──
            byte[] rentedReport = ArrayPool<byte>.Shared.Rent(bufferSize);
            try
            {
                while (_running)
                {
                    try
                    {
                        IntPtr usbPtr = _usbHandle?.DangerousGetHandle() ?? IntPtr.Zero;
                        if (usbPtr == IntPtr.Zero) break;

                        bool ok = WinUsbNative.WinUsb_ReadPipe(
                            usbPtr,
                            _pipeId,
                            buffer,
                            (uint)buffer.Length,
                            out uint transferred,
                            IntPtr.Zero);

                        if (!_running) break;

                        if (!ok)
                        {
                            int err = Marshal.GetLastWin32Error();

                            // ERROR_OPERATION_ABORTED: handle was closed, exit gracefully
                            if (err == ERROR_OPERATION_ABORTED) break;

                            // ERROR_DEVICE_NOT_CONNECTED: device was unplugged
                            if (err == ERROR_DEVICE_NOT_CONNECTED)
                            {
                                RaiseStatus(" Device disconnected (unplugged).");
                                break;
                            }

                            // ERROR_SEM_TIMEOUT: transient USB timeout, retry immediately
                            if (err == ERROR_SEM_TIMEOUT) continue;

                            RaiseStatus($" ReadPipe error={err}");
                            Thread.Sleep(50);
                            continue;
                        }

                        if (transferred == 0) continue;

                        // ── Zero-allocation path: copy into rented buffer, raise events ──
                        int len = (int)transferred;
                        Buffer.BlockCopy(buffer, 0, rentedReport, 0, len);

                        // RawReportReceived still needs its own copy because subscribers
                        // may hold onto the array beyond this iteration.
                        if (RawReportReceived != null)
                        {
                            byte[] reportCopy = new byte[len];
                            Buffer.BlockCopy(buffer, 0, reportCopy, 0, len);
                            RawReportReceived.Invoke(this, reportCopy);
                        }

                        // ProcessReport works on the rented buffer (read-only within this scope)
                        ProcessReport(rentedReport, len);
                    }
                    catch (Exception) when (!_running) { break; }
                    catch (ObjectDisposedException) { break; }
                    catch (Exception ex)
                    {
                        if (_running)
                        {
                            RaiseStatus($" ReadLoop exception: {ex.Message}");
                            Thread.Sleep(50);
                        }
                    }
                }
            }
            finally
            {
                // ── Return rented buffer to pool ──
                ArrayPool<byte>.Shared.Return(rentedReport);
            }
        }

        private void ProcessReport(byte[] report, int reportLength)
        {
            // ══════════════════════════════════════════════════════════════
            //  Auto-detect HID report mode khi nhận gói đầu tiên khác 0
            // ══════════════════════════════════════════════════════════════
            if (_hidMode == HidReportMode.Unknown)
            {
                // Bitmap NKRO: gói ≥ 16 byte (Gaming keyboard với N-Key Rollover)
                // Standard 6KRO: gói 8 hoặc 9 byte (đa số bàn phím thông thường)
                _hidMode = reportLength >= 16 ? HidReportMode.BitmapNKRO : HidReportMode.Standard6KRO;
                RaiseStatus($" HID mode detected: {_hidMode} (reportLength={reportLength})");
            }

            if (_hidMode == HidReportMode.BitmapNKRO)
                ProcessReportBitmap(report, reportLength);
            else
                ProcessReportStandard(report, reportLength);
        }

        // ── Standard 6KRO (8/9 byte): [Modifier][Reserved][Key1..Key6] ──
        private void ProcessReportStandard(byte[] report, int reportLength)
        {
            // Report ID prefix: nếu byte đầu là 0x01 hoặc 0x02 → offset 1
            int offset = (reportLength >= 9 &&
                         (report[0] == 0x01 || report[0] == 0x02)) ? 1 : 0;

            if (reportLength < offset + 2) return;

            byte modifier = report[offset];

            // ── Stack-allocated key buffer: 6 bytes, zero heap allocation ──
            Span<byte> currentKeys = stackalloc byte[6];

            for (int i = 0; i < 6; i++)
            {
                int idx = offset + 2 + i;
                currentKeys[i] = idx < reportLength ? report[idx] : (byte)0;
            }

            foreach (byte key in currentKeys)
            {
                if (key == 0x00 || key == 0x01) continue;
                if (!InArray(_prevKeys.AsSpan(0, 6), key))
                    KeyDown?.Invoke(this, new HidKeyEventArgs(key, modifier, true, report));
            }

            foreach (byte key in _prevKeys.AsSpan(0, 6))
            {
                if (key == 0x00 || key == 0x01) continue;
                if (!InArray(currentKeys, key))
                    KeyUp?.Invoke(this, new HidKeyEventArgs(key, modifier, false, report));
            }

            currentKeys.CopyTo(_prevKeys.AsSpan(0, 6));
        }

        // ── NKRO Bitmap: mỗi bit đại diện cho 1 key (USB HID Usage ID) ──
        // Byte 0 thường là Modifier, byte 1 là Reserved, byte 2 trở đi là bitmap keys.
        // Một số bàn phím bắt đầu bitmap từ byte 0 (không có modifier riêng).
        // Ta sử dụng XOR để tìm các bit thay đổi giữa report mới và report cũ.
        private void ProcessReportBitmap(byte[] report, int reportLength)
        {
            // Đảm bảo _prevKeys đủ lớn
            if (_prevKeys.Length < reportLength)
                Array.Resize(ref _prevKeys, reportLength);

            // byte[0]=Modifier, byte[1]=Reserved, byte[2..N]=bitmap keys
            byte modifier = reportLength > 0 ? report[0] : (byte)0;

            // Vùng bitmap bắt đầu từ byte 2
            int bitmapStart = 2;

            for (int byteIdx = bitmapStart; byteIdx < reportLength; byteIdx++)
            {
                byte current = report[byteIdx];
                byte prev    = byteIdx < _prevKeys.Length ? _prevKeys[byteIdx] : (byte)0;
                byte changed = (byte)(current ^ prev);

                if (changed == 0) continue;

                for (int bit = 0; bit < 8; bit++)
                {
                    if ((changed >> bit & 1) == 0) continue;

                    // HID Usage ID: bitmap byte 2 bit 0 = key usage 16 (0x10 = Q row start)
                    // Thực tế: Usage = (byteIdx - bitmapStart) * 8 + bit + offset
                    // Offset chuẩn USB HID: key usage bắt đầu từ 4 (0x04 = 'a')
                    // Bitmap byte 0 (byteIdx=2) bit 0 → usage 4 (a), bit 1 → usage 5 (b)...
                    byte hidUsage = (byte)((byteIdx - bitmapStart) * 8 + bit + 4);
                    bool pressed  = (current >> bit & 1) != 0;

                    if (pressed)
                        KeyDown?.Invoke(this, new HidKeyEventArgs(hidUsage, modifier, true,  report));
                    else
                        KeyUp?.Invoke(this,   new HidKeyEventArgs(hidUsage, modifier, false, report));
                }
            }

            // Cập nhật _prevKeys cho lần sau
            Buffer.BlockCopy(report, 0, _prevKeys, 0, Math.Min(reportLength, _prevKeys.Length));
        }

        private static bool InArray(ReadOnlySpan<byte> arr, byte val)
        {
            foreach (byte b in arr) if (b == val) return true;
            return false;
        }

        private static string? FindDevicePath(int vid, int pid)
        {
            var    guid      = WinUsbNative.GUID_DEVINTERFACE_USB_DEVICE;
            string vidFilter = $"vid_{vid:x4}";
            string pidFilter = $"pid_{pid:x4}";

            IntPtr devInfo = WinUsbNative.SetupDiGetClassDevs(
                ref guid, null, IntPtr.Zero,
                WinUsbNative.DIGCF_PRESENT | WinUsbNative.DIGCF_DEVICEINTERFACE);

            if (devInfo == WinUsbNative.INVALID_HANDLE_VALUE) return null;

            try
            {
                var idata = new WinUsbNative.SP_DEVICE_INTERFACE_DATA();
                idata.cbSize = (uint)Marshal.SizeOf<WinUsbNative.SP_DEVICE_INTERFACE_DATA>();

                for (uint i = 0; ; i++)
                {

                    if (!WinUsbNative.SetupDiEnumDeviceInterfaces(
                        devInfo, IntPtr.Zero, ref guid, i, ref idata))
                        break;

                    WinUsbNative.SetupDiGetDeviceInterfaceDetail(
                        devInfo, ref idata, IntPtr.Zero, 0, out uint needed, IntPtr.Zero);

                    if (needed == 0) continue;

                    IntPtr buf = Marshal.AllocHGlobal((int)needed);
                    try
                    {

                        int headerSize = IntPtr.Size == 8 ? 8 : 6;
                        Marshal.WriteInt32(buf, headerSize);

                        if (!WinUsbNative.SetupDiGetDeviceInterfaceDetail(
                            devInfo, ref idata, buf, needed, out _, IntPtr.Zero))
                            continue;

                        string path = Marshal.PtrToStringAuto(
                            IntPtr.Add(buf, 4)) ?? string.Empty;

                        if (path.Contains(vidFilter, StringComparison.OrdinalIgnoreCase) &&
                            path.Contains(pidFilter, StringComparison.OrdinalIgnoreCase))
                        {
                            return path;
                        }
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(buf);
                    }
                }
            }
            finally
            {
                WinUsbNative.SetupDiDestroyDeviceInfoList(devInfo);
            }

            return null;
        }

        public void Disconnect()
        {
            _running = false;

            // Free WinUSB interface first (this unblocks WinUsb_ReadPipe)
            if (_usbHandle is { IsInvalid: false, IsClosed: false })
            {
                _usbHandle.Dispose();
            }
            _usbHandle = null;

            // Wait for read thread to finish
            _readThread?.Join(1000);
            _readThread = null;

            // Then close the underlying device handle
            if (_deviceHandle is { IsInvalid: false, IsClosed: false })
            {
                _deviceHandle.Dispose();
            }
            _deviceHandle = null;

            // Reset previous key state & discovered device state
            Array.Clear(_prevKeys, 0, _prevKeys.Length);
            _pipeId        = PIPE_ID_FALLBACK;
            _maxPacketSize = 8;
            _hidMode       = HidReportMode.Unknown;

            RaiseStatus(" Disconnected");
        }

        private void RaiseStatus(string msg) => StatusChanged?.Invoke(this, msg);

        // ── Standard Dispose pattern with destructor safety net ──
        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (_disposed) return;
            _disposed = true;

            if (disposing)
            {
                // Managed cleanup
                Disconnect();
            }
            // Unmanaged resources are cleaned by SafeHandle automatically
        }

        ~WinUsbHidReader()
        {
            Dispose(disposing: false);
        }
    }

    // ══════════════════════════════════════════════════════════════
    //  SafeHandle wrappers — CLR guarantees release even on crash
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// SafeHandle for a Win32 HANDLE opened via CreateFile.
    /// Automatically calls CloseHandle on release.
    /// </summary>
    internal sealed class SafeDeviceHandle : Microsoft.Win32.SafeHandles.SafeHandleMinusOneIsInvalid
    {
        public SafeDeviceHandle(IntPtr handle) : base(ownsHandle: true)
        {
            SetHandle(handle);
        }

        protected override bool ReleaseHandle()
        {
            return WinUsbNative.CloseHandle(handle);
        }
    }

    /// <summary>
    /// SafeHandle for a WinUSB interface handle.
    /// Automatically calls WinUsb_Free on release.
    /// </summary>
    internal sealed class SafeWinUsbHandle : Microsoft.Win32.SafeHandles.SafeHandleZeroOrMinusOneIsInvalid
    {
        public SafeWinUsbHandle(IntPtr handle) : base(ownsHandle: true)
        {
            SetHandle(handle);
        }

        protected override bool ReleaseHandle()
        {
            return WinUsbNative.WinUsb_Free(handle);
        }
    }
}
