using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace KeyboardStreamDeck
{

    public class ColorPickerDialog : Window
    {
        public string? ResultHex { get; private set; }

        private readonly ProfileManager _profileManager;
        private byte _r, _g, _b;

        private Border _preview = null!;
        private TextBox _txtHex = null!;
        private Slider _sliderR = null!, _sliderG = null!, _sliderB = null!;
        private TextBlock _rgbLabel = null!;

        private static readonly string[] PresetColors =
        {
            "#E03131", "#F08C00", "#F5C518", "#66A80F", "#2F9E44", "#0C8599",
            "#1971C2", "#4263EB", "#7048E8", "#9C36B5", "#D6336C", "#495057",
            "#FA5252", "#FF922B", "#FFD43B", "#94D82D", "#40C057", "#22B8CF",
            "#339AF0", "#5C7CFA", "#845EF7", "#BE4BDB", "#F06595", "#868E96",
            "#C92A2A", "#E8590C", "#2B8A3E", "#087F5B", "#1864AB", "#364FC7",
            "#5F3DC4", "#212529"
        };

        public ColorPickerDialog(ProfileManager profileManager, string? currentHex, Window owner)
        {
            _profileManager = profileManager;
            Owner = owner;
            Title = "Select Color";
            Width = 360;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;
            Background = TryFindAppResource("BgPanel", Brushes.White);
            Foreground = TryFindAppResource("TextPrimary", Brushes.Black);

            var initial = ParseOrDefault(currentHex);
            _r = initial.R; _g = initial.G; _b = initial.B;

            BuildUI();
        }

        private static SolidColorBrush TryFindAppResource(string key, SolidColorBrush fallback)
        {
            try
            {
                if (Application.Current?.Resources[key] is SolidColorBrush b) return b;
            }
            catch { }
            return fallback;
        }

        private static Color ParseOrDefault(string? hex)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(hex))
                    return (Color)ColorConverter.ConvertFromString(hex);
            }
            catch {  }
            return Color.FromRgb(0x3A, 0x3A, 0x3A);
        }

        private void BuildUI()
        {
            var root = new StackPanel { Margin = new Thickness(16) };

            var previewRow = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            _preview = new Border
            {
                Width = 44,
                Height = 44,
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                BorderBrush = TryFindAppResource("BorderMedium", Brushes.Gray),
                Margin = new Thickness(0, 0, 12, 0)
            };
            DockPanel.SetDock(_preview, Dock.Left);
            previewRow.Children.Add(_preview);

            _rgbLabel = new TextBlock { VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
            previewRow.Children.Add(_rgbLabel);
            root.Children.Add(previewRow);

            var recent = _profileManager.Settings.RecentColors;
            if (recent.Count > 0)
            {
                root.Children.Add(MakeSectionLabel("Recent Colors"));
                var recentWrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
                foreach (var hex in recent)
                    recentWrap.Children.Add(MakeSwatch(hex, 26));
                root.Children.Add(recentWrap);
            }

            root.Children.Add(MakeSectionLabel("Preset Colors"));
            var wrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 14) };
            foreach (var hex in PresetColors)
                wrap.Children.Add(MakeSwatch(hex, 26));
            root.Children.Add(wrap);

            root.Children.Add(MakeSectionLabel("Custom RGB"));
            _sliderR = MakeColorSlider("R", root, v => _r = (byte)v);
            _sliderG = MakeColorSlider("G", root, v => _g = (byte)v);
            _sliderB = MakeColorSlider("B", root, v => _b = (byte)v);

            root.Children.Add(MakeSectionLabel("Or enter hex code"));
            var hexRow = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            _txtHex = new TextBox
            {
                VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            var btnApplyHex = new Button { Content = "✓ Apply", Padding = new Thickness(8, 2, 8, 2) };
            btnApplyHex.Click += (s, e) =>
            {
                try
                {
                    var c = (Color)ColorConverter.ConvertFromString(_txtHex.Text.Trim());
                    _r = c.R; _g = c.G; _b = c.B;
                    RefreshFromRgb();
                }
                catch
                {
                    System.Windows.MessageBox.Show(
                        "Invalid hex code. Example: #3A7BD5",
                        "Invalid Hex", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            };
            DockPanel.SetDock(btnApplyHex, Dock.Right);
            hexRow.Children.Add(btnApplyHex);
            hexRow.Children.Add(_txtHex);
            root.Children.Add(hexRow);

            var btnRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            var btnOk = new Button
            {
                Content = "Select This Color",
                IsDefault = true,
                MinWidth = 120,
                Padding = new Thickness(8, 4, 8, 4),
                Margin = new Thickness(0, 0, 8, 0)
            };
            var btnCancel = new Button
            {
                Content = "Cancel",
                IsCancel = true,
                MinWidth = 70,
                Padding = new Thickness(8, 4, 8, 4)
            };
            btnOk.Click += (s, e) =>
            {
                ResultHex = ToHex(_r, _g, _b);
                PushRecentColor(ResultHex);
                DialogResult = true;
            };
            btnCancel.Click += (s, e) => DialogResult = false;

            btnRow.Children.Add(btnOk);
            btnRow.Children.Add(btnCancel);
            root.Children.Add(btnRow);

            Content = root;
            RefreshFromRgb();
        }

        private TextBlock MakeSectionLabel(string text) => new()
        {
            Text = text,
            FontSize = 11,
            Foreground = TryFindAppResource("TextHint", Brushes.Gray),
            Margin = new Thickness(0, 0, 0, 4)
        };

        private UIElement MakeSwatch(string hex, double size)
        {
            Color c;
            try { c = (Color)ColorConverter.ConvertFromString(hex); }
            catch { c = Colors.Gray; }

            var btn = new Button
            {
                Width = size,
                Height = size,
                Margin = new Thickness(3),
                Background = new SolidColorBrush(c),
                BorderBrush = TryFindAppResource("BorderMedium", Brushes.Gray),
                BorderThickness = new Thickness(1),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = hex,
                Padding = new Thickness(0)
            };
            btn.Click += (s, e) =>
            {
                _r = c.R; _g = c.G; _b = c.B;
                RefreshFromRgb();
            };
            return btn;
        }

        private Slider MakeColorSlider(string label, StackPanel parent, Action<double> onChange)
        {
            var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
            var lbl = new TextBlock
            {
                Text = label,
                Width = 18,
                VerticalAlignment = VerticalAlignment.Center,
                FontWeight = FontWeights.SemiBold
            };
            DockPanel.SetDock(lbl, Dock.Left);
            row.Children.Add(lbl);

            byte startVal = label == "R" ? _r : label == "G" ? _g : _b;
            var slider = new Slider
            {
                Minimum = 0,
                Maximum = 255,
                Value = startVal,
                VerticalAlignment = VerticalAlignment.Center,
                IsMoveToPointEnabled = true
            };

            slider.ValueChanged += (s, e) =>
            {
                onChange(slider.Value);
                UpdatePreviewOnly();
            };
            row.Children.Add(slider);
            parent.Children.Add(row);
            return slider;
        }

        private void RefreshFromRgb()
        {
            _sliderR.Value = _r;
            _sliderG.Value = _g;
            _sliderB.Value = _b;
            UpdatePreviewOnly();
            _txtHex.Text = ToHex(_r, _g, _b);
        }

        private void UpdatePreviewOnly()
        {
            _preview.Background = new SolidColorBrush(Color.FromRgb(_r, _g, _b));
            _rgbLabel.Text = $"R {_r}  G {_g}  B {_b}\n{ToHex(_r, _g, _b)}";
        }

        private static string ToHex(byte r, byte g, byte b) => $"#{r:X2}{g:X2}{b:X2}";

        private void PushRecentColor(string hex)
        {
            var list = _profileManager.Settings.RecentColors;
            list.RemoveAll(x => string.Equals(x, hex, StringComparison.OrdinalIgnoreCase));
            list.Insert(0, hex);
            while (list.Count > 8) list.RemoveAt(list.Count - 1);
            _profileManager.SaveSettings();
        }
    }
}
