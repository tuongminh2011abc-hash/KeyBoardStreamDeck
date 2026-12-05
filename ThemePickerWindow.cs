using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace KeyboardStreamDeck
{
    /// <summary>
    /// Cửa sổ chọn chủ đề giao diện với xem trước trực tiếp (live preview).
    /// </summary>
    public class ThemePickerWindow : Window
    {
        private readonly string _initialThemeId;
        private readonly Dictionary<string, (Border card, TextBlock badge)> _cards = new();
        private bool _confirmed = false;

        public string SelectedThemeId { get; private set; }

        public ThemePickerWindow(Window? owner, string currentThemeId)
        {
            _initialThemeId = ThemeService.GetTheme(currentThemeId).Id;
            SelectedThemeId = _initialThemeId;

            Title = L.Pick("Select UI Theme", "Chọn Chủ Đề Giao Diện (Themes)");
            Width = 560;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen;
            Owner = owner;
            ResizeMode = ResizeMode.NoResize;
            SetResourceReference(BackgroundProperty, "BgBase");

            var root = new StackPanel { Margin = new Thickness(20) };

            var lblHeader = new TextBlock
            {
                Text = L.Pick("🎨  Choose a theme", "🎨  Chọn chủ đề giao diện"),
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 4)
            };
            lblHeader.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            root.Children.Add(lblHeader);

            var lblSub = new TextBlock
            {
                Text = L.Pick("Click a theme card to preview it live across the app.", "Nhấn vào một chủ đề để xem trước trực tiếp trên phần mềm."),
                FontSize = 12.5,
                Margin = new Thickness(0, 0, 0, 14)
            };
            lblSub.SetResourceReference(TextBlock.ForegroundProperty, "TextHint");
            root.Children.Add(lblSub);

            var grid = new UniformGrid
            {
                Columns = 2,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };

            foreach (var theme in ThemeService.Themes)
                grid.Children.Add(BuildThemeCard(theme));

            root.Children.Add(grid);

            var btnRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 16, 0, 0)
            };

            var btnCancel = new Button
            {
                Content = L.Pick("Cancel", "Hủy"),
                MinWidth = 90,
                Margin = new Thickness(0, 0, 8, 0)
            };
            if (TryFindResource("ToolbarButtonStyle") is Style toolbarStyle)
                btnCancel.Style = toolbarStyle;
            btnCancel.Click += (_, _) =>
            {
                _confirmed = false;
                ThemeService.ApplyTheme(_initialThemeId);
                SelectedThemeId = _initialThemeId;
                DialogResult = false;
                Close();
            };

            var btnApply = new Button
            {
                Content = L.Pick("✓  Apply", "✓  Áp dụng"),
                MinWidth = 110
            };
            if (TryFindResource("AccentButtonStyle") is Style accentStyle)
                btnApply.Style = accentStyle;
            btnApply.Click += (_, _) =>
            {
                _confirmed = true;
                DialogResult = true;
                Close();
            };

            btnRow.Children.Add(btnCancel);
            btnRow.Children.Add(btnApply);
            root.Children.Add(btnRow);

            Closing += (_, _) =>
            {
                if (!_confirmed)
                {
                    ThemeService.ApplyTheme(_initialThemeId);
                    SelectedThemeId = _initialThemeId;
                }
            };

            Content = root;
            UpdateSelectionVisuals();
        }

        private Border BuildThemeCard(ThemeDefinition theme)
        {
            var bgBase = new SolidColorBrush(theme.PreviewBgBase);
            var bgPanel = new SolidColorBrush(theme.PreviewBgPanel);
            var accent = new SolidColorBrush(theme.PreviewAccent);
            var keyAssigned = new SolidColorBrush(theme.PreviewKeyAssigned);
            var textPrimary = new SolidColorBrush(theme.PreviewText);
            var textHint = new SolidColorBrush(theme.Colors["TextHint"]);

            // Mini preview strip using the theme's own palette
            var previewStrip = new Border
            {
                Background = bgPanel,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 7, 8, 7),
                Margin = new Thickness(0, 0, 0, 8)
            };

            var previewRow = new StackPanel { Orientation = Orientation.Horizontal };
            previewRow.Children.Add(new Border
            {
                Width = 22,
                Height = 22,
                CornerRadius = new CornerRadius(4),
                Background = accent,
                Margin = new Thickness(0, 0, 5, 0)
            });
            previewRow.Children.Add(new Border
            {
                Width = 22,
                Height = 22,
                CornerRadius = new CornerRadius(4),
                Background = keyAssigned,
                BorderBrush = accent,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 5, 0)
            });
            previewRow.Children.Add(new Border
            {
                Width = 22,
                Height = 22,
                CornerRadius = new CornerRadius(4),
                Background = bgBase,
                BorderBrush = new SolidColorBrush(theme.Colors["BorderLight"]),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 8, 0)
            });

            var previewLines = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            previewLines.Children.Add(new Border
            {
                Width = 75,
                Height = 5,
                CornerRadius = new CornerRadius(2),
                Background = textPrimary,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 0, 0, 4)
            });
            previewLines.Children.Add(new Border
            {
                Width = 48,
                Height = 4,
                CornerRadius = new CornerRadius(2),
                Background = textHint,
                HorizontalAlignment = HorizontalAlignment.Left
            });
            previewRow.Children.Add(previewLines);
            previewStrip.Child = previewRow;

            // Title + active badge
            var titleRow = new Grid();
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var lblName = new TextBlock
            {
                Text = theme.Name,
                Foreground = textPrimary,
                FontWeight = FontWeights.Bold,
                FontSize = 13.5,
                VerticalAlignment = VerticalAlignment.Center
            };

            var lblBadge = new TextBlock
            {
                Text = L.Pick("✓ Active", "✓ Đang chọn"),
                Foreground = accent,
                FontWeight = FontWeights.SemiBold,
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed
            };

            Grid.SetColumn(lblName, 0);
            Grid.SetColumn(lblBadge, 1);
            titleRow.Children.Add(lblName);
            titleRow.Children.Add(lblBadge);

            var lblDesc = new TextBlock
            {
                Text = theme.GetDescription(),
                Foreground = textHint,
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 3, 0, 0)
            };

            var cardStack = new StackPanel();
            cardStack.Children.Add(previewStrip);
            cardStack.Children.Add(titleRow);
            cardStack.Children.Add(lblDesc);

            var card = new Border
            {
                Background = bgBase,
                BorderBrush = new SolidColorBrush(theme.Colors["BorderLight"]),
                BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10),
                Margin = new Thickness(5),
                Cursor = Cursors.Hand,
                Child = cardStack
            };

            card.MouseLeftButtonDown += (_, e) =>
            {
                SelectedThemeId = theme.Id;
                ThemeService.ApplyTheme(theme.Id);
                UpdateSelectionVisuals();

                if (e.ClickCount == 2)
                {
                    _confirmed = true;
                    DialogResult = true;
                    Close();
                }
            };

            _cards[theme.Id] = (card, lblBadge);
            return card;
        }

        private void UpdateSelectionVisuals()
        {
            foreach (var (id, (card, badge)) in _cards)
            {
                var theme = ThemeService.GetTheme(id);
                bool isSelected = string.Equals(id, SelectedThemeId, StringComparison.OrdinalIgnoreCase);

                card.BorderBrush = new SolidColorBrush(isSelected
                    ? theme.PreviewAccent
                    : theme.Colors["BorderLight"]);
                card.BorderThickness = new Thickness(isSelected ? 2.2 : 1.2);
                badge.Visibility = isSelected ? Visibility.Visible : Visibility.Collapsed;
            }
        }
    }
}
