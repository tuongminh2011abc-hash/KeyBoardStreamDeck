using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using KeyboardStreamDeck.Models;

using Button = System.Windows.Controls.Button;
using Color = System.Windows.Media.Color;

namespace KeyboardStreamDeck
{
    public partial class MainWindow : Window
    {
        private void OnKeyToggleVisualChanged(object? sender, (byte HidCode, bool IsActive) ev)
        {
            Dispatcher.BeginInvoke(() =>
            {
                if (ev.IsActive) _activeToggleHids.Add(ev.HidCode);
                else _activeToggleHids.Remove(ev.HidCode);

                RefreshKeyVisuals(_profileManager.GetActiveProfile());
            });
        }


        private void OnToggleStateChanged(object? sender, string? label)
        {
            Dispatcher.Invoke(() =>
            {
                if (label == null)
                {
                    BannerToggle.Visibility = Visibility.Collapsed;
                    TxtToggleBanner.Text = L.F("banner.runningtoggle", "—");
                }
                else
                {
                    TxtToggleBanner.Text = L.F("banner.runningtoggle", label);
                    BannerToggle.Visibility = Visibility.Visible;
                }
            });
        }

        private void BtnStopToggle_Click(object sender, RoutedEventArgs e)
            => _execEngine.CancelAll();


        private void BtnConnect_Click(object sender, RoutedEventArgs e)
        {
            if (_deviceService.IsConnected) DoDisconnect();
            else DoConnect();
        }

        private void DoConnect()
        {
            int vid = _profileManager.Settings.TargetVid;
            int pid = _profileManager.Settings.TargetPid;
            _deviceService.SetLongPressThreshold(_profileManager.Settings.LongPressThresholdMs);
            AppendLog(L.F("log.connecting", vid, pid));

            bool ok = _deviceService.Connect(vid, pid);
            if (ok)
            {
                BtnConnect.Content = L.T("btn.disconnect");
                BtnConnect.Style = (Style)FindResource("DangerButtonStyle");
                TxtStatus.Text = L.T("status.active");
                TxtStatus.Foreground = (SolidColorBrush)FindResource("AccentGreen");
                if (_trayIcon != null) _trayIcon.Text = "KeyboardStreamDeck - Running";
                RefreshKeyVisuals(_profileManager.GetActiveProfile());
            }
            else
            {
                TxtStatus.Text = L.T("status.failed");
                TxtStatus.Foreground = (SolidColorBrush)FindResource("AccentRed");
            }
        }

        private void DoDisconnect()
        {
            _execEngine.CancelAll();
            _deviceService.Disconnect();

            BtnConnect.Content = L.T("btn.connect");
            BtnConnect.Style = (Style)FindResource("AccentButtonStyle");
            TxtStatus.Text = L.T("status.connecting");
            TxtStatus.Foreground = (SolidColorBrush)FindResource("AccentOrange");
            if (_trayIcon != null) _trayIcon.Text = "KeyboardStreamDeck - Running";
        }


        private void OnLongPressTriggered(object? sender, byte hid)
        {
            Dispatcher.Invoke(() =>
            {
                var profile = _profileManager.GetActiveProfile();
                if (profile.GetActiveBindings().TryGetValue(hid, out var binding)
                    && binding.IsActive && binding.LongPress != null)
                {
                    _execEngine.OnLongPressActivated(hid, binding.LongPress, binding.Label);
                }
            });
        }

        private void OnRawReport(object? sender, byte[] report)
        {
            _deviceService.CheckPendingLongPress(hid =>
            {
                var profile = _profileManager.GetActiveProfile();
                if (profile.GetActiveBindings().TryGetValue(hid, out var b) && b.LongPress != null)
                    return b.LongPress.ThresholdMs;
                return null;
            });

            // Chỉ format & vẽ Raw hex khi cửa sổ đang hiển thị, dùng BeginInvoke để không chặn luồng đọc USB
            if (IsVisible)
            {
                string rawText;
                lock (_rawReportSb)
                {
                    _rawReportSb.Clear();
                    _rawReportSb.Append("Raw: ");
                    for (int i = 0; i < report.Length; i++)
                    {
                        _rawReportSb.AppendFormat("{0:X2}", report[i]);
                        if (i < report.Length - 1) _rawReportSb.Append(' ');
                    }
                    rawText = _rawReportSb.ToString();
                }
                Dispatcher.BeginInvoke(() => TxtRaw.Text = rawText);
            }
        }


        private void OnHidKeyDown(object? sender, HidKeyEventArgs e)
        {
            string name = HidKeyMap.GetName(e.HidKeyCode);
            string mod = HidKeyMap.GetModifierString(e.Modifier);
            string full = mod.Length > 0 ? $"[{mod}] + {name}" : name;
            byte hid = e.HidKeyCode;

            Dispatcher.BeginInvoke(() =>
            {
                if (IsVisible)
                {
                    TxtLastKey.Text = $"  {full}  (HID 0x{hid:X2})";
                    FlashKey(hid);
                }

                var profile = _profileManager.GetActiveProfile();
                if (profile.GetActiveBindings().TryGetValue(hid, out var b) && b.IsActive)
                {
                    b.PressCount++;
                    MarkProfileDirty();
                    if (_miniDeck != null && _miniDeck.IsVisible)
                        _miniDeck.UpdateKeyCount(hid, b.PressCount);
                }

                if (_miniDeck != null && _miniDeck.IsVisible)
                    _miniDeck.FlashKey(hid);

                AppendLog($"[KEY] {full}");
            });
        }

        private void OnHidKeyUp(object? sender, HidKeyEventArgs e)
        {
            bool isShortPress = _deviceService.HandleKeyUpForLongPress(e.HidKeyCode);

            if (!isShortPress)
                _execEngine.OnLongPressReleased(e.HidKeyCode);

            if (!isShortPress) return;

            byte hid = e.HidKeyCode;
            Dispatcher.BeginInvoke(() =>
            {
                var profile = _profileManager.GetActiveProfile();
                if (profile.GetActiveBindings().TryGetValue(hid, out var binding)
                    && binding.IsActive
                    && binding.ShortPress != null)
                {
                    _execEngine.OnShortPress(
                        hid,
                        binding.ShortPress,
                        binding.Label);
                }
            });
        }

    }
}
