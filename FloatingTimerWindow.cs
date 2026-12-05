using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace KeyboardStreamDeck
{
    /// <summary>
    /// Đồng hồ đếm ngược nhỏ nổi trên màn hình (Always on Top), có thể kéo thả tự do.
    /// </summary>
    public class FloatingTimerWindow : Window
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

        private sealed class TimerRow
        {
            public Guid Id { get; init; }
            public int TotalSeconds { get; init; }
            public Border Container { get; init; } = null!;
            public TextBlock TimeText { get; init; } = null!;
            public Border ProgressFill { get; init; } = null!;
            public DispatcherTimer? AutoRemoveTimer { get; set; }
        }

        private readonly StackPanel _rowsPanel;
        private readonly Dictionary<Guid, TimerRow> _rows = new();
        private bool _hasCustomPosition = false;

        public FloatingTimerWindow()
        {
            Title = "Countdown Timer";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;

            _rowsPanel = new StackPanel
            {
                Orientation = Orientation.Vertical
            };

            var rootBorder = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0xEC, 0x16, 0x18, 0x22)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x88, 0x3B, 0x82, 0xF6)),
                BorderThickness = new Thickness(1.2),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 9, 12, 10),
                Margin = new Thickness(8),
                MinWidth = 178,
                Cursor = Cursors.SizeAll,
                Child = _rowsPanel,
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 14,
                    ShadowDepth = 3,
                    Opacity = 0.55
                }
            };

            rootBorder.MouseLeftButtonDown += (_, e) =>
            {
                if (e.LeftButton == MouseButtonState.Pressed)
                {
                    DragMove();
                    _hasCustomPosition = true;
                }
            };

            Content = rootBorder;
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            var hwnd = new WindowInteropHelper(this).Handle;
            int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            SetWindowLong(hwnd, GWL_EXSTYLE, exStyle | WS_EX_TOOLWINDOW);
        }

        public void AddOrStartTimer(Guid id, string label, int totalSeconds)
        {
            if (_rows.ContainsKey(id))
                RemoveTimerRow(id);

            var txtLabel = new TextBlock
            {
                Text = $"⏱ {label}",
                Foreground = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 135,
                VerticalAlignment = VerticalAlignment.Center
            };

            var btnClose = new Button
            {
                Content = "✕",
                Width = 18,
                Height = 18,
                FontSize = 10,
                Padding = new Thickness(0),
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = L.Pick("Hide timer", "Ẩn đồng hồ")
            };
            btnClose.Click += (_, _) => RemoveTimerRow(id);

            var headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(txtLabel, 0);
            Grid.SetColumn(btnClose, 1);
            headerGrid.Children.Add(txtLabel);
            headerGrid.Children.Add(btnClose);

            var txtTime = new TextBlock
            {
                Text = FormatRemaining(totalSeconds),
                Foreground = Brushes.White,
                FontFamily = new FontFamily("Consolas, Segoe UI"),
                FontSize = 24,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 3, 0, 6)
            };

            var progressFill = new Border
            {
                Height = 4,
                CornerRadius = new CornerRadius(2),
                Background = new SolidColorBrush(Color.FromRgb(0x3B, 0x82, 0xF6)),
                HorizontalAlignment = HorizontalAlignment.Left,
                Width = 154
            };

            var progressTrack = new Border
            {
                Height = 4,
                Width = 154,
                CornerRadius = new CornerRadius(2),
                Background = new SolidColorBrush(Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF)),
                Child = progressFill
            };

            var rowStack = new StackPanel();
            rowStack.Children.Add(headerGrid);
            rowStack.Children.Add(txtTime);
            rowStack.Children.Add(progressTrack);

            var rowBorder = new Border
            {
                Padding = new Thickness(0, _rows.Count > 0 ? 8 : 0, 0, 0),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x28, 0xFF, 0xFF, 0xFF)),
                BorderThickness = new Thickness(0, _rows.Count > 0 ? 1 : 0, 0, 0),
                Margin = new Thickness(0, _rows.Count > 0 ? 8 : 0, 0, 0),
                Child = rowStack
            };

            var row = new TimerRow
            {
                Id = id,
                TotalSeconds = Math.Max(1, totalSeconds),
                Container = rowBorder,
                TimeText = txtTime,
                ProgressFill = progressFill
            };

            _rows[id] = row;
            _rowsPanel.Children.Add(rowBorder);

            if (!IsVisible)
            {
                Show();
                if (!_hasCustomPosition)
                {
                    UpdateLayout();
                    var workArea = SystemParameters.WorkArea;
                    Left = workArea.Right - ActualWidth - 20;
                    Top = workArea.Top + 20;
                }
            }
        }

        public void UpdateTimer(Guid id, int remainingSeconds)
        {
            if (!_rows.TryGetValue(id, out var row)) return;

            int clamped = Math.Max(0, remainingSeconds);
            row.TimeText.Text = FormatRemaining(clamped);

            double ratio = Math.Clamp((double)clamped / row.TotalSeconds, 0.0, 1.0);
            row.ProgressFill.Width = 154.0 * ratio;

            if (clamped <= 5 && clamped > 0)
            {
                var warnBrush = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B));
                row.TimeText.Foreground = warnBrush;
                row.ProgressFill.Background = warnBrush;
            }
        }

        public void FinishTimer(Guid id, bool cancelled)
        {
            if (!_rows.TryGetValue(id, out var row)) return;

            if (cancelled)
            {
                RemoveTimerRow(id);
                return;
            }

            var doneBrush = new SolidColorBrush(Color.FromRgb(0x22, 0xC5, 0x5E));
            row.TimeText.Text = L.Pick("0s — Time's up!", "0s — Hết giờ!");
            row.TimeText.FontSize = 17;
            row.TimeText.Foreground = doneBrush;
            row.ProgressFill.Background = doneBrush;
            row.ProgressFill.Width = 154;

            row.AutoRemoveTimer?.Stop();
            row.AutoRemoveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2500) };
            row.AutoRemoveTimer.Tick += (_, _) =>
            {
                row.AutoRemoveTimer?.Stop();
                RemoveTimerRow(id);
            };
            row.AutoRemoveTimer.Start();
        }

        private void RemoveTimerRow(Guid id)
        {
            if (!_rows.TryGetValue(id, out var row)) return;
            row.AutoRemoveTimer?.Stop();
            _rows.Remove(id);
            _rowsPanel.Children.Remove(row.Container);

            if (_rows.Count == 0 && IsVisible)
                Hide();
        }

        private static string FormatRemaining(int seconds)
        {
            if (seconds < 60)
                return $"{seconds}s";

            int mins = seconds / 60;
            int secs = seconds % 60;
            return $"{mins:D2}:{secs:D2} ({seconds}s)";
        }
    }
}
