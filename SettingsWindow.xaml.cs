using System;
using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace KeyboardStreamDeck
{
    public partial class SettingsWindow : Window
    {
        private readonly ProfileManager _profileManager;

        public event EventHandler<string>? GuidChanged;

        public SettingsWindow(ProfileManager profileManager)
        {
            InitializeComponent();
            _profileManager = profileManager;

            TxtGuid.Text = WinUsbNative.GUID_DEVINTERFACE_USB_DEVICE.ToString();
            TxtVid.Text = $"{_profileManager.Settings.TargetVid:X4}";
            TxtPid.Text = $"{_profileManager.Settings.TargetPid:X4}";
            TxtLongPressThreshold.Text = _profileManager.Settings.LongPressThresholdMs.ToString();
            TxtRenameDeviceHint.Text = L.Pick("Assign a friendly name to each USB keyboard.", "Đặt tên dễ nhận biết cho từng bàn phím USB.");

            RefreshZadigUi();

            TxtGuid.Focus();
        }

        private void ShowError(string message)
        {
            TxtError.Text = message;
            TxtError.Visibility = Visibility.Visible;
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            TxtError.Visibility = Visibility.Collapsed;

            string newGuidText = TxtGuid.Text.Trim();
            if (!Guid.TryParse(newGuidText, out Guid parsed))
            {
                ShowError(L.Pick("Invalid GUID. Example: A62E6EE1-CEA5-40EE-AB83-F8F33416CB6B", "GUID không hợp lệ. Ví dụ: A62E6EE1-CEA5-40EE-AB83-F8F33416CB6B"));
                return;
            }

            if (!int.TryParse(TxtVid.Text.Trim(), System.Globalization.NumberStyles.HexNumber, null, out int vid) || vid <= 0 || vid > 0xFFFF)
            {
                ShowError(L.Pick("Invalid VID. Please enter a 4-character hex value (e.g. 046D).", "VID không hợp lệ. Vui lòng nhập số Hex 4 ký tự (ví dụ: 046D)."));
                return;
            }

            if (!int.TryParse(TxtPid.Text.Trim(), System.Globalization.NumberStyles.HexNumber, null, out int pid) || pid <= 0 || pid > 0xFFFF)
            {
                ShowError(L.Pick("Invalid PID. Please enter a 4-character hex value (e.g. C31C).", "PID không hợp lệ. Vui lòng nhập số Hex 4 ký tự (ví dụ: C31C)."));
                return;
            }

            if (!int.TryParse(TxtLongPressThreshold.Text.Trim(), out int threshold)
                || threshold < 50 || threshold > 5000)
            {
                ShowError(L.Pick("Long-press threshold must be an integer between 50 and 5000 (ms).", "Ngưỡng Long-press phải là số nguyên từ 50 đến 5000 (ms)."));
                return;
            }

            _profileManager.Settings.TargetVid = vid;
            _profileManager.Settings.TargetPid = pid;
            _profileManager.Settings.LongPressThresholdMs = threshold;
            _profileManager.SaveSettings();

            if (WinUsbNative.GUID_DEVINTERFACE_USB_DEVICE != parsed)
            {
                try
                {
                    WinUsbNative.UpdateDeviceGuid(newGuidText);
                    GuidChanged?.Invoke(this, newGuidText);
                }
                catch (Exception ex)
                {
                    ShowError(L.Pick($"Failed to update GUID: {ex.Message}", $"Lỗi cập nhật GUID: {ex.Message}"));
                    return;
                }
            }

            DialogResult = true;
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }

        // Mở dialog đổi tên USB device
        private void BtnOpenRenameDevice_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new UsbDeviceRenameDialog
            {
                Owner = this
            };
            dlg.ShowDialog();
        }

        // ── Zadig integration ────────────────────────────────────────────────

        private void RefreshZadigUi()
        {
            string? path = _profileManager.Settings.ZadigPath;
            bool linked = !string.IsNullOrEmpty(path) && File.Exists(path);

            if (linked)
            {
                TxtZadigStatus.Text = L.Pick($"Linked: {path}", $"Đã liên kết: {path}");
                BtnZadigAction.Content = "Open Zadig";
            }
            else
            {
                TxtZadigStatus.Text = L.Pick("No Zadig.exe linked.", "Chưa liên kết file Zadig.exe.");
                BtnZadigAction.Content = "Add Zadig";
            }
        }

        private void BtnZadigAction_Click(object sender, RoutedEventArgs e)
        {
            string? path = _profileManager.Settings.ZadigPath;
            bool linked = !string.IsNullOrEmpty(path) && File.Exists(path);

            if (linked)
            {
                // Đã liên kết → mở Zadig trực tiếp
                OpenZadig(path!);
            }
            else
            {
                // Chưa liên kết → mở hộp thoại chọn file Zadig.exe
                var dlg = new OpenFileDialog
                {
                    Title = L.Pick("Select Zadig.exe", "Chọn file Zadig.exe"),
                    Filter = L.Pick("Zadig executable (*.exe)|*.exe|All files (*.*)|*.*", "Zadig executable (*.exe)|*.exe|Tất cả file (*.*)|*.*"),
                    CheckFileExists = true
                };

                if (dlg.ShowDialog() != true) return;

                string selected = dlg.FileName;

                if (!string.Equals(
                        System.IO.Path.GetFileNameWithoutExtension(selected),
                        "zadig", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(
                        System.IO.Path.GetFileNameWithoutExtension(selected),
                        "zadig-2.9", StringComparison.OrdinalIgnoreCase))
                {
                    // Không chặn cứng, chỉ cảnh báo nhẹ vì Zadig có nhiều tên bản build (zadig-2.8, zadig-2.9...)
                    var confirm = System.Windows.MessageBox.Show(
                        L.Pick(
                            $"The selected file is \"{System.IO.Path.GetFileName(selected)}\", " +
                            "which doesn't look like \"zadig\". Use this file anyway?",
                            $"File bạn chọn là \"{System.IO.Path.GetFileName(selected)}\", " +
                            "không có tên giống \"zadig\". Vẫn dùng file này?"),
                        L.Pick("Confirm File", "Xác nhận file"), MessageBoxButton.YesNo, MessageBoxImage.Question);

                    if (confirm != MessageBoxResult.Yes) return;
                }

                _profileManager.Settings.ZadigPath = selected;
                _profileManager.SaveSettings();
                RefreshZadigUi();
            }
        }

        private void OpenZadig(string path)
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = path,
                    UseShellExecute = true,

                    // Zadig cần quyền Admin để cài driver — yêu cầu elevation khi mở
                    Verb = "runas"
                };
                System.Diagnostics.Process.Start(psi);
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // Người dùng bấm "No" ở hộp thoại UAC
                ShowError(L.Pick("Cancelled opening Zadig (Administrator privileges are required to install drivers).", "Đã hủy mở Zadig (cần quyền Administrator để cài driver)."));
            }
            catch (Exception ex)
            {
                ShowError(L.Pick($"Could not open Zadig: {ex.Message}", $"Không thể mở Zadig: {ex.Message}"));
            }
        }
    }
}
