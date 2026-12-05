using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace KeyboardStreamDeck
{
    // Model đại diện cho 1 USB device tìm được trong Registry
    public class UsbDeviceEntry
    {
        public string DisplayName    { get; set; } = string.Empty; // Tên hiện tại (FriendlyName hoặc DeviceDesc)
        public string VidPid         { get; set; } = string.Empty; // "VID_046D&PID_C31C"
        public string InstanceId     { get; set; } = string.Empty; // Instance key đầy đủ
        public string InstanceShort  { get; set; } = string.Empty; // Rút gọn để hiển thị
        public string RegistryPath   { get; set; } = string.Empty; // Đường dẫn registry đầy đủ
        public string CurrentFriendlyName { get; set; } = string.Empty;

        // GUID của WinUSB device interface — chỉ có khi interface này ĐÃ được cài WinUSB qua Zadig.
        // Nếu vẫn dùng driver HID mặc định thì sẽ không có giá trị này (hiện "—").
        public string DeviceGuid     { get; set; } = string.Empty;
    }

    public partial class UsbDeviceRenameDialog : Window
    {
        private List<UsbDeviceEntry> _devices = new();
        private UsbDeviceEntry? _selectedDevice;

        public UsbDeviceRenameDialog()
        {
            InitializeComponent();
            TxtUsbRenameHint.Text = L.Pick(
                "Rename devices to easily tell them apart in Device Manager. The \"WinUSB GUID\" column shows (—) until WinUSB is installed via Zadig — click Refresh after installing.",
                "Đổi tên để dễ phân biệt trong Device Manager. Cột \"WinUSB GUID\" chỉ hiện giá trị (—) nếu interface đó chưa được cài WinUSB qua Zadig — cài xong bấm Refresh để thấy GUID.");
            LoadDevices();
        }

        // ── Scan Registry để lấy danh sách USB devices ──────────────────────────

        private void LoadDevices()
        {
            _devices.Clear();

            try
            {
                // Lấy danh sách thiết bị ĐANG THỰC SỰ CẮM (không phải ghost trong Registry)
                var presentIds = PresentDeviceScanner.GetPresentInstanceIds();

                // Scan HKLM\SYSTEM\CurrentControlSet\Enum\USB\
                using var usbKey = Registry.LocalMachine.OpenSubKey(
                    @"SYSTEM\CurrentControlSet\Enum\USB");

                if (usbKey == null)
                {
                    ShowError(L.Pick("Unable to read USB Registry. Try running the app as Administrator.", "Không thể đọc Registry USB. Thử chạy app với quyền Administrator."));
                    return;
                }

                foreach (string vidPid in usbKey.GetSubKeyNames())
                {
                    // Chỉ lấy keyboard HID devices — VID_046D là Logitech
                    // Bỏ qua USB hubs, root hubs, v.v.
                    if (vidPid.StartsWith("ROOT_HUB", StringComparison.OrdinalIgnoreCase)) continue;
                    if (vidPid.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase)) continue;

                    using var vidPidKey = usbKey.OpenSubKey(vidPid);
                    if (vidPidKey == null) continue;

                    foreach (string instanceId in vidPidKey.GetSubKeyNames())
                    {
                        // Bỏ qua thiết bị đã rút ra — Registry vẫn giữ record cũ (ghost device)
                        if (!PresentDeviceScanner.IsPresent(presentIds, vidPid, instanceId))
                            continue;

                        using var instanceKey = vidPidKey.OpenSubKey(instanceId);
                        if (instanceKey == null) continue;

                        // Lấy tên thiết bị
                        string friendlyName = instanceKey.GetValue("FriendlyName") as string ?? string.Empty;
                        string deviceDesc   = instanceKey.GetValue("DeviceDesc")   as string ?? string.Empty;

                        // DeviceDesc thường có dạng "@oem12.inf,%string%;Actual Name"
                        // → Lấy phần sau dấu ';' cuối cùng
                        string cleanDesc = CleanDeviceDesc(deviceDesc);

                        string displayName = !string.IsNullOrEmpty(friendlyName)
                            ? friendlyName
                            : cleanDesc;

                        if (string.IsNullOrEmpty(displayName))
                            displayName = $"Unknown Device ({vidPid})";

                        string regPath = $@"SYSTEM\CurrentControlSet\Enum\USB\{vidPid}\{instanceId}";

                        // Đọc GUID nếu interface này đã được cài WinUSB (chỉ tồn tại sau khi cài qua Zadig)
                        string guid = ReadDeviceInterfaceGuid(instanceKey);

                        _devices.Add(new UsbDeviceEntry
                        {
                            DisplayName           = displayName,
                            VidPid                = vidPid,
                            InstanceId            = instanceId,
                            InstanceShort         = instanceId.Length > 28
                                                    ? instanceId[..25] + "..."
                                                    : instanceId,
                            RegistryPath          = regPath,
                            CurrentFriendlyName   = friendlyName,
                            DeviceGuid            = string.IsNullOrEmpty(guid) ? "—" : guid
                        });
                    }
                }

                // Sắp xếp: Logitech lên trên
                _devices.Sort((a, b) =>
                {
                    bool aLogi = a.VidPid.Contains("046D", StringComparison.OrdinalIgnoreCase);
                    bool bLogi = b.VidPid.Contains("046D", StringComparison.OrdinalIgnoreCase);
                    if (aLogi && !bLogi) return -1;
                    if (!aLogi && bLogi) return 1;
                    return string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
                });

                LvDevices.ItemsSource = null;
                LvDevices.ItemsSource = _devices;

                TxtError.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                ShowError(L.Pick($"Registry read error: {ex.Message}", $"Lỗi đọc Registry: {ex.Message}"));
            }
        }

        private static string CleanDeviceDesc(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return raw;

            // Format: "@oem.inf,%strkey%;Display Name"
            int semi = raw.LastIndexOf(';');
            if (semi >= 0 && semi + 1 < raw.Length)
                return raw[(semi + 1)..].Trim();

            // Format: "@system32\drivers\usbhub.sys,-1010"
            int comma = raw.IndexOf(',');
            if (comma >= 0) return raw[..comma].Trim().TrimStart('@');

            return raw.Trim();
        }

        // Đọc GUID của device interface (chỉ có sau khi cài WinUSB qua Zadig)
        // Nằm ở: HKLM\...\Enum\USB\VID_xxxx&PID_xxxx&MI_xx\[instance]\Device Parameters\DeviceInterfaceGUIDs
        private static string ReadDeviceInterfaceGuid(RegistryKey instanceKey)
        {
            try
            {
                using var deviceParams = instanceKey.OpenSubKey("Device Parameters");
                if (deviceParams == null) return string.Empty;

                var value = deviceParams.GetValue("DeviceInterfaceGUIDs");

                // Giá trị này là REG_MULTI_SZ (string[]) — Zadig ghi vào dạng này
                if (value is string[] arr && arr.Length > 0)
                    return arr[0].Trim('{', '}');

                if (value is string s && !string.IsNullOrEmpty(s))
                    return s.Trim('{', '}');

                return string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        // ── Event handlers ───────────────────────────────────────────────────────

        private void LvDevices_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            _selectedDevice = LvDevices.SelectedItem as UsbDeviceEntry;

            if (_selectedDevice != null)
            {
                TxtNewName.IsEnabled = true;
                BtnRename.IsEnabled  = true;

                // Pre-fill tên hiện tại
                TxtNewName.Text = !string.IsNullOrEmpty(_selectedDevice.CurrentFriendlyName)
                    ? _selectedDevice.CurrentFriendlyName
                    : _selectedDevice.DisplayName;

                // Nút Copy GUID chỉ bật khi interface này đã có WinUSB GUID thật (không phải "—")
                BtnCopyGuid.IsEnabled = _selectedDevice.DeviceGuid != "—"
                                        && !string.IsNullOrEmpty(_selectedDevice.DeviceGuid);

                TxtNewName.Focus();
                TxtNewName.SelectAll();
                TxtError.Visibility = Visibility.Collapsed;
            }
            else
            {
                TxtNewName.IsEnabled  = false;
                BtnRename.IsEnabled   = false;
                BtnCopyGuid.IsEnabled = false;
                TxtNewName.Text       = string.Empty;
            }
        }

        private void BtnCopyGuid_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedDevice == null || _selectedDevice.DeviceGuid == "—") return;

            try
            {
                Clipboard.SetText(_selectedDevice.DeviceGuid);
                ShowInfoBriefly(L.Pick($"Copied GUID: {_selectedDevice.DeviceGuid}", $"Đã copy GUID: {_selectedDevice.DeviceGuid}"));
            }
            catch (Exception ex)
            {
                ShowError(L.Pick($"Could not copy: {ex.Message}", $"Không thể copy: {ex.Message}"));
            }
        }

        private void ShowInfoBriefly(string msg)
        {
            TxtError.Text = "✅ " + msg;
            TxtError.Foreground = (System.Windows.Media.SolidColorBrush)FindResource("AccentGreen");
            TxtError.Visibility = Visibility.Visible;
        }

        private void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            _selectedDevice       = null;
            TxtNewName.Text       = string.Empty;
            TxtNewName.IsEnabled  = false;
            BtnRename.IsEnabled   = false;
            BtnCopyGuid.IsEnabled = false;
            LoadDevices();
        }

        private void BtnRename_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedDevice == null) return;

            // Chụp lại tham chiếu local — vì refresh ListView bên dưới sẽ fire
            // lại SelectionChanged và khiến _selectedDevice bị set về null giữa chừng
            var target = _selectedDevice;

            string newName = TxtNewName.Text.Trim();
            if (string.IsNullOrEmpty(newName))
            {
                ShowError(L.Pick("Name cannot be empty.", "Tên không được để trống."));
                return;
            }

            try
            {
                // Ghi FriendlyName vào Registry
                // Cần quyền Admin để ghi vào HKLM
                using var key = Registry.LocalMachine.OpenSubKey(
                    target.RegistryPath, writable: true);

                if (key == null)
                {
                    // Thử elevation nếu chưa có quyền
                    ShowError(L.Pick(
                        "No permission to write to Registry.\nPlease right-click KeyboardStreamDeck → \"Run as administrator\".",
                        "Không có quyền ghi Registry.\n" +
                        "Hãy chạy KeyboardStreamDeck bằng cách chuột phải → \"Run as administrator\"."));
                    return;
                }

                key.SetValue("FriendlyName", newName, RegistryValueKind.String);

                // Cập nhật lại trong danh sách
                target.DisplayName         = newName;
                target.CurrentFriendlyName = newName;

                // Refresh ListView (việc này sẽ fire SelectionChanged và làm mất selection,
                // nên mọi thứ cần _selectedDevice bên dưới phải dùng biến local "target" thay vào)
                LvDevices.ItemsSource = null;
                LvDevices.ItemsSource = _devices;

                MessageBox.Show(
                    L.Pick(
                        $"Renamed successfully!\n\nNew name: {newName}\nDevice: {target.VidPid}\n\nThe new name will appear in Device Manager immediately.\n(You may need to replug the USB device for Windows to refresh everywhere.)",
                        $"Đã đổi tên thành công!\n\n" +
                        $"Tên mới: {newName}\n" +
                        $"Thiết bị: {target.VidPid}\n\n" +
                        "Tên mới sẽ hiển thị trong Device Manager ngay lập tức.\n" +
                        "(Có thể cần cắm lại USB để Windows cập nhật hoàn toàn.)"),
                    L.Pick("Rename Successful", "Đổi tên thành công"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                TxtError.Visibility = Visibility.Collapsed;
            }
            catch (UnauthorizedAccessException)
            {
                ShowError(L.Pick(
                    "Insufficient permission to write to Registry.\nRun the app as Administrator (right-click → Run as administrator).",
                    "Không đủ quyền ghi Registry.\n" +
                    "Chạy app với quyền Administrator (chuột phải → Run as administrator)."));
            }
            catch (Exception ex)
            {
                ShowError(L.Pick($"Error: {ex.Message}", $"Lỗi: {ex.Message}"));
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
            => DialogResult = false;

        private void ShowError(string msg)
        {
            TxtError.Text       = "⚠ " + msg;
            TxtError.Foreground = (System.Windows.Media.SolidColorBrush)FindResource("AccentRed");
            TxtError.Visibility = Visibility.Visible;
        }
    }
}
