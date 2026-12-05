using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace KeyboardStreamDeck
{
    /// <summary>
    /// Hộp thoại nổi hiển thị trực tiếp các phím vừa bấm trong lúc ghi Macro.
    /// </summary>
    public class MacroRecordingOverlayWindow : Window
    {
        private readonly TextBlock _txtCount;
        private readonly TextBlock _txtLastKey;
        private readonly TextBlock _txtPlaceholder;
        private readonly WrapPanel _keysWrap;
        private readonly ScrollViewer _scrollViewer;
        private int _keyDownCount = 0;

        public event EventHandler? StopRequested;
        public event EventHandler? CancelRequested;

        public MacroRecordingOverlayWindow(Window? owner)
        {
            Title = L.T("lib.recording.title");
            Width = 430;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen;
            Owner = owner;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            Background = TryFindResource("BgPanel") as Brush ?? new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x2E));

            var stack = new StackPanel { Margin = new Thickness(18) };

            // Header: title + live counter
            var headerGrid = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var lblTitle = new TextBlock
            {
                Text = L.T("lib.recording.label"),
                Foreground = TryFindResource("AccentRed") as Brush ?? new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44)),
                FontWeight = FontWeights.Bold,
                FontSize = 16,
                VerticalAlignment = VerticalAlignment.Center
            };

            _txtCount = new TextBlock
            {
                Text = L.Pick("0 keys", "0 phím"),
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            };

            Grid.SetColumn(lblTitle, 0);
            Grid.SetColumn(_txtCount, 1);
            headerGrid.Children.Add(lblTitle);
            headerGrid.Children.Add(_txtCount);
            stack.Children.Add(headerGrid);

            stack.Children.Add(new TextBlock
            {
                Text = L.T("lib.recording.hint"),
                Foreground = TryFindResource("TextHint") as Brush ?? new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10)
            });

            // Last pressed key pill
            _txtLastKey = new TextBlock
            {
                Text = L.Pick("Last key: —", "Phím vừa bấm: —"),
                Foreground = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 8)
            };
            stack.Children.Add(_txtLastKey);

            // Live key badges container
            _keysWrap = new WrapPanel { Orientation = Orientation.Horizontal };
            _txtPlaceholder = new TextBlock
            {
                Text = L.Pick("Type keys to see them appear live here...", "Hãy gõ phím để xem hiển thị trực tiếp tại đây..."),
                Foreground = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B)),
                FontSize = 12,
                FontStyle = FontStyles.Italic,
                Margin = new Thickness(4)
            };
            _keysWrap.Children.Add(_txtPlaceholder);

            _scrollViewer = new ScrollViewer
            {
                Height = 140,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = _keysWrap
            };

            var listBorder = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x13, 0x15, 0x20)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x44, 0xFF, 0xFF, 0xFF)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(8),
                Child = _scrollViewer
            };
            stack.Children.Add(listBorder);

            // Bottom buttons: Stop & Save + Cancel
            var btnPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 14, 0, 0)
            };

            var btnStop = new Button
            {
                Content = L.Pick("⏹ Stop & Save (F10)", "⏹ Dừng & Lưu (F10)"),
                MinWidth = 135,
                Margin = new Thickness(0, 0, 10, 0),
                Padding = new Thickness(12, 6, 12, 6),
                Background = new SolidColorBrush(Color.FromRgb(0x25, 0x63, 0xEB)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            btnStop.Click += (_, _) => StopRequested?.Invoke(this, EventArgs.Empty);

            var btnCancel = new Button
            {
                Content = L.T("lib.recording.cancel"),
                MinWidth = 100,
                Padding = new Thickness(12, 6, 12, 6),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            if (TryFindResource("ToolbarButtonStyle") is Style toolbarStyle)
                btnCancel.Style = toolbarStyle;

            btnCancel.Click += (_, _) => CancelRequested?.Invoke(this, EventArgs.Empty);

            btnPanel.Children.Add(btnStop);
            btnPanel.Children.Add(btnCancel);
            stack.Children.Add(btnPanel);

            Content = stack;
        }

        public void AddRecordedKey(string displayName, bool isKeyDown, int delayMs, int totalEvents)
        {
            if (_txtPlaceholder.Visibility == Visibility.Visible)
                _txtPlaceholder.Visibility = Visibility.Collapsed;

            if (isKeyDown)
            {
                _keyDownCount++;
                _txtLastKey.Text = L.Pick($"Last key: ↓ {displayName}", $"Phím vừa bấm: ↓ {displayName}");
            }

            _txtCount.Text = L.Pick($"{_keyDownCount} keys ({totalEvents} events)", $"{_keyDownCount} phím ({totalEvents} sự kiện)");

            string arrow = isKeyDown ? "↓" : "↑";
            string delayText = delayMs > 0 ? $" +{delayMs}ms" : string.Empty;

            var badge = new Border
            {
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(7, 3, 7, 3),
                Margin = new Thickness(3),
                Background = isKeyDown
                    ? new SolidColorBrush(Color.FromArgb(0x38, 0x3B, 0x82, 0xF6))
                    : new SolidColorBrush(Color.FromArgb(0x22, 0x94, 0xA3, 0xB8)),
                BorderBrush = isKeyDown
                    ? new SolidColorBrush(Color.FromArgb(0x99, 0x3B, 0x82, 0xF6))
                    : new SolidColorBrush(Color.FromArgb(0x55, 0x64, 0x74, 0x8B)),
                BorderThickness = new Thickness(1),
                Child = new TextBlock
                {
                    Text = $"{arrow} {displayName}{delayText}",
                    Foreground = isKeyDown
                        ? new SolidColorBrush(Color.FromRgb(0xE0, 0xF2, 0xFE))
                        : new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                    FontFamily = new FontFamily("Consolas, Segoe UI"),
                    FontSize = 11.5,
                    FontWeight = isKeyDown ? FontWeights.SemiBold : FontWeights.Normal
                }
            };

            _keysWrap.Children.Add(badge);
            _scrollViewer.ScrollToEnd();
        }
    }
}
