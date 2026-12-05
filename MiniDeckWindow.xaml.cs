using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KeyboardStreamDeck.Models;

namespace KeyboardStreamDeck
{
    public partial class MiniDeckWindow : Window
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int WS_EX_TOOLWINDOW = 0x00000080;

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

        public event Action<byte>? VirtualKeyPressed;
        public event Action<int>? PageSwitchClicked;
        public event Action? FolderBackClicked;
        public event Action? ResetCountsClicked;

        private AppSettings? _settings;
        private Action? _saveSettings;
        private MacroProfile? _lastProfile;
        private HashSet<byte> _lastActiveToggles = new();

        private readonly Dictionary<byte, (Button btn, Brush origBg, Brush origBorder, TextBlock? countTb)> _tileMap = new();

        public MiniDeckWindow()
        {
            InitializeComponent();
            var wa = SystemParameters.WorkArea;
            Left = wa.Right - Width - 24;
            Top = wa.Bottom - Height - 24;
        }

        public void BindSettings(AppSettings settings, Action saveSettings)
        {
            _settings = settings;
            _saveSettings = saveSettings;
            if (settings.MiniDeckWidth >= MinWidth) Width = settings.MiniDeckWidth;
            if (settings.MiniDeckHeight >= MinHeight) Height = settings.MiniDeckHeight;
            UpdateControlButtons();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            var hwnd = new WindowInteropHelper(this).Handle;
            int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            SetWindowLong(hwnd, GWL_EXSTYLE, exStyle | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW);
        }

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
                DragMove();
        }

        private void ResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
        {
            if (SizeToContent != SizeToContent.Manual)
            {
                double curW = ActualWidth;
                double curH = ActualHeight;
                SizeToContent = SizeToContent.Manual;
                Width = curW;
                Height = curH;
            }
            bool simple = _settings?.MiniDeckSimpleMode ?? false;
            double minW = simple ? MinWidth : 240;
            double minH = simple ? MinHeight : 140;
            Width = Math.Max(minW, Width + e.HorizontalChange);
            Height = Math.Max(minH, Height + e.VerticalChange);
        }

        private void ResizeThumb_DragCompleted(object sender, DragCompletedEventArgs e)
        {
            if (_settings != null && !(_settings.MiniDeckSimpleMode))
            {
                _settings.MiniDeckWidth = Width;
                _settings.MiniDeckHeight = Height;
                _saveSettings?.Invoke();
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e) => Hide();
        private void BtnPrevPage_Click(object sender, RoutedEventArgs e) => PageSwitchClicked?.Invoke(-1);
        private void BtnNextPage_Click(object sender, RoutedEventArgs e) => PageSwitchClicked?.Invoke(1);
        private void BtnFolderBack_Click(object sender, RoutedEventArgs e) => FolderBackClicked?.Invoke();
        private void BtnResetCount_Click(object sender, RoutedEventArgs e) => ResetCountsClicked?.Invoke();

        private void BtnRtl_Click(object sender, RoutedEventArgs e)
        {
            if (_settings == null) return;
            _settings.MiniDeckRightToLeft = !_settings.MiniDeckRightToLeft;
            _saveSettings?.Invoke();
            UpdateControlButtons();
            if (_lastProfile != null) Refresh(_lastProfile, _lastActiveToggles);
        }

        private void BtnOrient_Click(object sender, RoutedEventArgs e)
        {
            if (_settings == null) return;
            _settings.MiniDeckVertical = !_settings.MiniDeckVertical;
            _saveSettings?.Invoke();
            UpdateControlButtons();
            if (_lastProfile != null) Refresh(_lastProfile, _lastActiveToggles);
        }

        private void BtnCount_Click(object sender, RoutedEventArgs e)
        {
            if (_settings == null) return;
            _settings.MiniDeckShowCount = !_settings.MiniDeckShowCount;
            _saveSettings?.Invoke();
            UpdateControlButtons();
            if (_lastProfile != null) Refresh(_lastProfile, _lastActiveToggles);
        }

        private void BtnSize_Click(object sender, RoutedEventArgs e)
        {
            if (_settings == null) return;
            _settings.MiniDeckKeySize = _settings.MiniDeckKeySize switch
            {
                <= 56 => 68,
                <= 72 => 86,
                _ => 54
            };
            _saveSettings?.Invoke();
            UpdateControlButtons();
            if (_lastProfile != null) Refresh(_lastProfile, _lastActiveToggles);
        }

        private void BtnSimple_Click(object sender, RoutedEventArgs e)
        {
            if (_settings == null) return;
            _settings.MiniDeckSimpleMode = !_settings.MiniDeckSimpleMode;
            _saveSettings?.Invoke();
            UpdateControlButtons();
            if (_lastProfile != null) Refresh(_lastProfile, _lastActiveToggles);
        }

        private void UpdateControlButtons()
        {
            if (_settings == null) return;
            bool simple = _settings.MiniDeckSimpleMode;
            HeaderBar.Visibility = simple ? Visibility.Collapsed : Visibility.Visible;
            OuterBorder.Padding = simple ? new Thickness(6) : new Thickness(10);

            if (simple)
            {
                SizeToContent = SizeToContent.WidthAndHeight;
            }
            else
            {
                SizeToContent = SizeToContent.Manual;
                Width = Math.Max(240, _settings.MiniDeckWidth);
                Height = Math.Max(140, _settings.MiniDeckHeight);
            }

            BtnRtl.Background = new SolidColorBrush(_settings.MiniDeckRightToLeft ? Color.FromRgb(48, 95, 175) : Color.FromRgb(37, 43, 59));
            BtnOrient.Content = _settings.MiniDeckVertical ? "▥" : "▤";
            BtnCount.Background = new SolidColorBrush(_settings.MiniDeckShowCount ? Color.FromRgb(48, 95, 175) : Color.FromRgb(37, 43, 59));
            BtnSize.Content = _settings.MiniDeckKeySize switch
            {
                <= 56 => "S",
                <= 72 => "M",
                _ => "L"
            };
        }

        public async void FlashKey(byte hid)
        {
            if (!_tileMap.TryGetValue(hid, out var tile)) return;
            var flashBg = new SolidColorBrush(Color.FromRgb(56, 132, 244));
            var flashBorder = new SolidColorBrush(Color.FromRgb(140, 200, 255));

            tile.btn.Background = flashBg;
            tile.btn.BorderBrush = flashBorder;
            await Task.Delay(180);

            if (_tileMap.TryGetValue(hid, out var current) && ReferenceEquals(current.btn, tile.btn))
            {
                tile.btn.Background = tile.origBg;
                tile.btn.BorderBrush = tile.origBorder;
            }
        }

        public void UpdateKeyCount(byte hid, int count)
        {
            if (_tileMap.TryGetValue(hid, out var tile) && tile.countTb != null)
            {
                tile.countTb.Text = count.ToString();
            }
        }

        public void Refresh(MacroProfile profile, HashSet<byte> activeToggles)
        {
            _lastProfile = profile;
            _lastActiveToggles = activeToggles;

            KeyFolder? fld = null;
            bool inFolder = profile.CurrentFolderId != null &&
                            profile.Folders != null &&
                            profile.Folders.TryGetValue(profile.CurrentFolderId, out fld);

            BtnFolderBack.Visibility = inFolder ? Visibility.Visible : Visibility.Collapsed;
            BtnPrevPage.IsEnabled = !inFolder && profile.TotalPages > 1;
            BtnNextPage.IsEnabled = !inFolder && profile.TotalPages > 1;

            string loc = inFolder
                ? $"📁 {fld!.Name}"
                : $"{profile.CurrentPageIndex + 1}/{profile.TotalPages}";
            TxtHeader.Text = $"{profile.Name} • {loc}";

            bool rtl = _settings?.MiniDeckRightToLeft ?? false;
            bool vertical = _settings?.MiniDeckVertical ?? false;
            bool simple = _settings?.MiniDeckSimpleMode ?? false;
            bool showCount = simple || (_settings?.MiniDeckShowCount ?? true);
            int tileSize = _settings?.MiniDeckKeySize ?? 68;

            KeysPanel.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            KeysPanel.Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal;
            KeysPanel.HorizontalAlignment = rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left;

            KeysPanel.Children.Clear();
            _tileMap.Clear();

            var bindings = profile.GetActiveBindings()
                .Where(kv => kv.Value.IsActive &&
                             ((kv.Value.ShortPress?.Sequence.Count ?? 0) > 0 ||
                              (kv.Value.LongPress?.Sequence.Count ?? 0) > 0 ||
                              !string.IsNullOrWhiteSpace(kv.Value.Label)))
                .OrderBy(kv => kv.Key)
                .ToList();

            if (bindings.Count == 0)
            {
                KeysPanel.Children.Add(new TextBlock
                {
                    FlowDirection = FlowDirection.LeftToRight,
                    Text = "(No keys assigned on this page/folder)",
                    Foreground = new SolidColorBrush(Color.FromRgb(140, 150, 170)),
                    FontSize = 11,
                    Margin = new Thickness(8)
                });
                return;
            }

            foreach (var (hidInt, b) in bindings)
            {
                byte hid = (byte)hidInt;
                bool toggled = activeToggles.Contains(hid);

                string label = toggled && !string.IsNullOrWhiteSpace(b.ToggleActiveLabel)
                    ? b.ToggleActiveLabel!
                    : (string.IsNullOrWhiteSpace(b.Label) ? HidKeyMap.GetName(hid) : b.Label);

                string? bgHex = toggled && !string.IsNullOrWhiteSpace(b.ToggleActiveKeyColor)
                    ? b.ToggleActiveKeyColor
                    : b.KeyColor;

                string? iconPath = toggled && !string.IsNullOrWhiteSpace(b.ToggleActiveIconPath)
                    ? b.ToggleActiveIconPath
                    : b.IconPath;

                var stack = new StackPanel
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };

                if (!string.IsNullOrWhiteSpace(iconPath))
                {
                    if (File.Exists(iconPath))
                    {
                        try
                        {
                            var bmp = new BitmapImage();
                            bmp.BeginInit();
                            bmp.UriSource = new Uri(Path.GetFullPath(iconPath), UriKind.Absolute);
                            bmp.CacheOption = BitmapCacheOption.OnLoad;
                            bmp.EndInit();
                            stack.Children.Add(new Image
                            {
                                Source = bmp,
                                Width = Math.Max(16, tileSize * 0.34),
                                Height = Math.Max(16, tileSize * 0.34),
                                Margin = new Thickness(0, 0, 0, 2)
                            });
                        }
                        catch { }
                    }
                    else
                    {
                        stack.Children.Add(new TextBlock
                        {
                            Text = iconPath,
                            FontSize = Math.Max(13, tileSize * 0.24),
                            HorizontalAlignment = HorizontalAlignment.Center
                        });
                    }
                }

                stack.Children.Add(new TextBlock
                {
                    Text = label,
                    FontSize = tileSize <= 56 ? 9 : 10,
                    FontWeight = FontWeights.SemiBold,
                    TextAlignment = TextAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxWidth = tileSize - 8
                });

                var tileGrid = new Grid
                {
                    Width = tileSize - 6,
                    Height = tileSize - 12
                };
                tileGrid.Children.Add(stack);

                TextBlock? countTb = null;
                if (showCount)
                {
                    countTb = new TextBlock
                    {
                        Text = b.PressCount.ToString(),
                        FontSize = 8.5,
                        FontWeight = FontWeights.Bold,
                        Foreground = new SolidColorBrush(Color.FromRgb(185, 215, 255))
                    };
                    var badge = new Border
                    {
                        Background = new SolidColorBrush(Color.FromArgb(170, 20, 28, 42)),
                        CornerRadius = new CornerRadius(6),
                        Padding = new Thickness(4, 0, 4, 0),
                        HorizontalAlignment = HorizontalAlignment.Right,
                        VerticalAlignment = VerticalAlignment.Top,
                        Margin = new Thickness(0, 1, 1, 0),
                        Child = countTb
                    };
                    tileGrid.Children.Add(badge);
                }

                Color bgColor = Color.FromRgb(42, 48, 62);
                if (!string.IsNullOrWhiteSpace(bgHex))
                {
                    try { bgColor = (Color)ColorConverter.ConvertFromString(bgHex); }
                    catch { }
                }
                else if (toggled)
                {
                    bgColor = Color.FromRgb(230, 120, 30);
                }

                var origBg = new SolidColorBrush(bgColor);
                var origBorder = new SolidColorBrush(toggled ? Colors.Orange : Color.FromRgb(75, 88, 115));

                var btn = new Button
                {
                    Style = (Style)FindResource("MiniKeyTileBtn"),
                    FlowDirection = FlowDirection.LeftToRight,
                    Width = tileSize,
                    Height = tileSize - 8,
                    Margin = new Thickness(3),
                    Background = origBg,
                    Foreground = Brushes.White,
                    BorderBrush = origBorder,
                    BorderThickness = new Thickness(toggled ? 2 : 1),
                    Content = tileGrid
                };
                btn.Click += (_, _) => VirtualKeyPressed?.Invoke(hid);
                KeysPanel.Children.Add(btn);
                _tileMap[hid] = (btn, origBg, origBorder, countTb);
            }

            if (simple)
            {
                var exitSimpleBtn = new Button
                {
                    Style = (Style)FindResource("MiniHeaderBtn"),
                    FlowDirection = FlowDirection.LeftToRight,
                    Content = "◎",
                    Width = vertical ? tileSize : 26,
                    Height = vertical ? 24 : tileSize - 8,
                    Margin = new Thickness(3),
                    Padding = new Thickness(0),
                    Opacity = 0.72,
                    ToolTip = "Exit Simple Mode"
                };
                exitSimpleBtn.Click += BtnSimple_Click;
                KeysPanel.Children.Add(exitSimpleBtn);
            }
        }
    }
}
