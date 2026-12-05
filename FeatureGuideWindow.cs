using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace KeyboardStreamDeck
{
    /// <summary>
    /// Cửa sổ Thông tin & Hướng dẫn toàn bộ tính năng, nút bấm có trong phần mềm.
    /// Hỗ trợ phân loại theo mục và tìm kiếm trực tiếp theo cả Tiếng Việt & Tiếng Anh.
    /// </summary>
    public class FeatureGuideWindow : Window
    {
        private sealed class GuideEntry
        {
            public string CategoryVi { get; init; } = string.Empty;
            public string CategoryEn { get; init; } = string.Empty;
            public string Name { get; init; } = string.Empty;
            public string PurposeVi { get; init; } = string.Empty;
            public string PurposeEn { get; init; } = string.Empty;
            public string HowToVi { get; init; } = string.Empty;
            public string HowToEn { get; init; } = string.Empty;
            public string TipsVi { get; init; } = string.Empty;
            public string TipsEn { get; init; } = string.Empty;

            public string Category => L.Pick(CategoryEn, CategoryVi);
            public string Purpose => L.Pick(PurposeEn, PurposeVi);
            public string HowTo => L.Pick(HowToEn, HowToVi);
            public string Tips => L.Pick(TipsEn, TipsVi);
        }

        private readonly List<GuideEntry> _entries;
        private readonly TextBox _txtSearch;
        private readonly StackPanel _categoriesPanel;
        private readonly StackPanel _contentPanel;
        private readonly TextBlock _txtResultCount;
        private string _selectedCategory = "ALL";

        public FeatureGuideWindow(Window? owner)
        {
            _entries = BuildEntries();

            Title = L.Pick("Feature Guide & Information", "Thông Tin & Hướng Dẫn Tính Năng");
            Width = 920;
            Height = 660;
            MinWidth = 720;
            MinHeight = 500;
            WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen;
            Owner = owner;
            SetResourceReference(BackgroundProperty, "BgBase");

            var rootGrid = new Grid { Margin = new Thickness(16) };
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // ── Header ──
            var headerStack = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            var lblTitle = new TextBlock
            {
                Text = L.Pick("ℹ  Feature Guide & Reference", "ℹ  Thông Tin & Hướng Dẫn Toàn Bộ Tính Năng"),
                FontSize = 19,
                FontWeight = FontWeights.Bold
            };
            lblTitle.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");

            var lblSub = new TextBlock
            {
                Text = L.Pick(
                    "Browse all buttons, actions, and tools by category or search for any feature below.",
                    "Tổng hợp toàn bộ nút bấm, hành động và công cụ theo từng mục. Dùng thanh tìm kiếm để tra cứu nhanh."),
                FontSize = 12.5,
                Margin = new Thickness(0, 3, 0, 0)
            };
            lblSub.SetResourceReference(TextBlock.ForegroundProperty, "TextHint");
            headerStack.Children.Add(lblTitle);
            headerStack.Children.Add(lblSub);
            Grid.SetRow(headerStack, 0);
            rootGrid.Children.Add(headerStack);

            // ── Search Bar ──
            var searchBorder = new Border
            {
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(0, 0, 0, 12)
            };
            searchBorder.SetResourceReference(Border.BackgroundProperty, "BgPanel");
            searchBorder.SetResourceReference(Border.BorderBrushProperty, "BorderLight");

            var searchGrid = new Grid();
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var lblSearchIcon = new TextBlock
            {
                Text = "🔍",
                FontSize = 14,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };

            _txtSearch = new TextBox
            {
                FontSize = 13,
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                VerticalAlignment = VerticalAlignment.Center
            };
            _txtSearch.SetResourceReference(TextBox.ForegroundProperty, "TextPrimary");
            _txtSearch.SetResourceReference(TextBox.CaretBrushProperty, "TextPrimary");

            var lblPlaceholder = new TextBlock
            {
                Text = L.Pick("Search features, buttons, actions (e.g. Timer, OBS, Clipboard, Macro...)",
                              "Tìm kiếm tính năng, nút bấm, hành động (VD: Timer, OBS, Clipboard, Macro...)"),
                FontSize = 12.5,
                IsHitTestVisible = false,
                VerticalAlignment = VerticalAlignment.Center
            };
            lblPlaceholder.SetResourceReference(TextBlock.ForegroundProperty, "TextHint");

            var searchInputHost = new Grid();
            searchInputHost.Children.Add(lblPlaceholder);
            searchInputHost.Children.Add(_txtSearch);

            _txtResultCount = new TextBlock
            {
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 8, 0)
            };
            _txtResultCount.SetResourceReference(TextBlock.ForegroundProperty, "TextHint");

            var btnClearSearch = new Button
            {
                Content = "✕",
                Width = 24,
                Height = 24,
                FontSize = 11,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                Visibility = Visibility.Collapsed,
                ToolTip = L.Pick("Clear search", "Xóa tìm kiếm")
            };
            btnClearSearch.SetResourceReference(Button.ForegroundProperty, "TextHint");
            btnClearSearch.Click += (_, _) => _txtSearch.Text = string.Empty;

            _txtSearch.TextChanged += (_, _) =>
            {
                bool empty = string.IsNullOrEmpty(_txtSearch.Text);
                lblPlaceholder.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
                btnClearSearch.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
                RenderContent();
            };

            Grid.SetColumn(lblSearchIcon, 0);
            Grid.SetColumn(searchInputHost, 1);
            Grid.SetColumn(_txtResultCount, 2);
            Grid.SetColumn(btnClearSearch, 3);
            searchGrid.Children.Add(lblSearchIcon);
            searchGrid.Children.Add(searchInputHost);
            searchGrid.Children.Add(_txtResultCount);
            searchGrid.Children.Add(btnClearSearch);
            searchBorder.Child = searchGrid;

            Grid.SetRow(searchBorder, 1);
            rootGrid.Children.Add(searchBorder);

            // ── Body: Left Categories + Right Cards ──
            var bodyGrid = new Grid();
            bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(225) });
            bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _categoriesPanel = new StackPanel();
            var catScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = _categoriesPanel
            };
            var catBorder = new Border
            {
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8),
                Child = catScroll
            };
            catBorder.SetResourceReference(Border.BackgroundProperty, "BgPanel");
            catBorder.SetResourceReference(Border.BorderBrushProperty, "BorderLight");
            Grid.SetColumn(catBorder, 0);
            bodyGrid.Children.Add(catBorder);

            _contentPanel = new StackPanel();
            var contentScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(0, 0, 6, 0),
                Content = _contentPanel
            };
            Grid.SetColumn(contentScroll, 2);
            bodyGrid.Children.Add(contentScroll);

            Grid.SetRow(bodyGrid, 2);
            rootGrid.Children.Add(bodyGrid);

            Content = rootGrid;

            RenderCategories();
            RenderContent();
        }

        private void RenderCategories()
        {
            _categoriesPanel.Children.Clear();

            var categories = new List<string> { "ALL" };
            categories.AddRange(_entries.Select(e => e.Category).Distinct());

            foreach (string cat in categories)
            {
                bool isSelected = _selectedCategory == cat;
                string label = cat == "ALL"
                    ? L.Pick($"All Features ({_entries.Count})", $"Tất cả tính năng ({_entries.Count})")
                    : $"{cat} ({_entries.Count(e => e.Category == cat)})";

                var btn = new Button
                {
                    Content = new TextBlock
                    {
                        Text = label,
                        TextWrapping = TextWrapping.Wrap,
                        FontSize = 12,
                        FontWeight = isSelected ? FontWeights.SemiBold : FontWeights.Normal
                    },
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(10, 8, 10, 8),
                    Margin = new Thickness(0, 0, 0, 4),
                    BorderThickness = new Thickness(1),
                    Cursor = Cursors.Hand
                };
                btn.SetResourceReference(Button.BackgroundProperty, isSelected ? "AccentBlueBg" : "BgBase");
                btn.SetResourceReference(Button.BorderBrushProperty, isSelected ? "AccentBlue" : "BorderLight");
                btn.SetResourceReference(Button.ForegroundProperty, isSelected ? "AccentBlue" : "TextPrimary");

                btn.Click += (_, _) =>
                {
                    _selectedCategory = cat;
                    RenderCategories();
                    RenderContent();
                };

                _categoriesPanel.Children.Add(btn);
            }
        }

        private void RenderContent()
        {
            _contentPanel.Children.Clear();

            string query = _txtSearch.Text.Trim();
            var filtered = _entries.Where(e =>
            {
                if (_selectedCategory != "ALL" && e.Category != _selectedCategory)
                    return false;

                if (string.IsNullOrEmpty(query))
                    return true;

                return e.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || e.Category.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || e.Purpose.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || e.HowTo.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || e.Tips.Contains(query, StringComparison.OrdinalIgnoreCase);
            }).ToList();

            _txtResultCount.Text = L.Pick($"{filtered.Count} items", $"{filtered.Count} mục");

            if (filtered.Count == 0)
            {
                var emptyTxt = new TextBlock
                {
                    Text = L.Pick("No matching features found. Try another keyword.", "Không tìm thấy tính năng phù hợp. Hãy thử từ khóa khác."),
                    FontSize = 13,
                    FontStyle = FontStyles.Italic,
                    Margin = new Thickness(12, 24, 12, 12)
                };
                emptyTxt.SetResourceReference(TextBlock.ForegroundProperty, "TextHint");
                _contentPanel.Children.Add(emptyTxt);
                return;
            }

            foreach (var group in filtered.GroupBy(e => e.Category))
            {
                var groupHeader = new TextBlock
                {
                    Text = group.Key,
                    FontSize = 14.5,
                    FontWeight = FontWeights.Bold,
                    Margin = new Thickness(2, 6, 0, 8)
                };
                groupHeader.SetResourceReference(TextBlock.ForegroundProperty, "AccentBlue");
                _contentPanel.Children.Add(groupHeader);

                foreach (var entry in group)
                    _contentPanel.Children.Add(BuildEntryCard(entry));
            }
        }

        private Border BuildEntryCard(GuideEntry entry)
        {
            var stack = new StackPanel();

            var lblName = new TextBlock
            {
                Text = entry.Name,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 6)
            };
            lblName.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            stack.Children.Add(lblName);

            stack.Children.Add(BuildSectionRow(
                L.Pick("1. What it does:", "1. Dùng để làm gì:"),
                entry.Purpose));

            stack.Children.Add(BuildSectionRow(
                L.Pick("2. How to use:", "2. Cách dùng:"),
                entry.HowTo));

            if (!string.IsNullOrWhiteSpace(entry.Tips))
            {
                stack.Children.Add(BuildSectionRow(
                    L.Pick("3. Tips & Notes:", "3. Mẹo & Lưu ý:"),
                    entry.Tips,
                    isTip: true));
            }

            var card = new Border
            {
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 11, 14, 11),
                Margin = new Thickness(0, 0, 0, 10),
                Child = stack
            };
            card.SetResourceReference(Border.BackgroundProperty, "BgPanel");
            card.SetResourceReference(Border.BorderBrushProperty, "BorderLight");
            return card;
        }

        private StackPanel BuildSectionRow(string label, string body, bool isTip = false)
        {
            var row = new StackPanel { Margin = new Thickness(0, 2, 0, 4) };

            var lbl = new TextBlock
            {
                Text = label,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold
            };
            lbl.SetResourceReference(TextBlock.ForegroundProperty, isTip ? "AccentOrange" : "TextSecondary");

            var txt = new TextBlock
            {
                Text = body,
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(10, 1, 0, 0)
            };
            txt.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");

            row.Children.Add(lbl);
            row.Children.Add(txt);
            return row;
        }

        private static List<GuideEntry> BuildEntries() => new()
        {
            // ── 1. Thanh công cụ chính (Main Toolbar) ──
            new()
            {
                CategoryVi = "1. Thanh công cụ chính",
                CategoryEn = "1. Main Toolbar",
                Name = "▶ Connect / ⏹ Disconnect",
                PurposeVi = "Kết nối hoặc ngắt kết nối với bàn phím phụ (USB WinUSB) để nhận sự kiện bấm phím và thực thi macro.",
                PurposeEn = "Connects to or disconnects from your secondary USB WinUSB keyboard to capture key presses and run macros.",
                HowToVi = "Bấm \"Connect\" để mở kết nối thiết bị theo VID/PID trong Settings. Bấm \"Disconnect\" để tạm dừng nhận phím từ bàn phím phụ.",
                HowToEn = "Click \"Connect\" to open the device matching the VID/PID in Settings. Click \"Disconnect\" to stop listening.",
                TipsVi = "Nếu kết nối thất bại, kiểm tra lại VID/PID trong Settings và đảm bảo đã cài driver WinUSB qua Zadig.",
                TipsEn = "If connection fails, verify VID/PID in Settings and make sure the WinUSB driver is installed via Zadig."
            },
            new()
            {
                CategoryVi = "1. Thanh công cụ chính",
                CategoryEn = "1. Main Toolbar",
                Name = "Profile & Quản lý Profile (＋, ✎, 🗑, ⭳, ⭱)",
                PurposeVi = "Quản lý nhiều bộ cấu hình phím khác nhau cho từng game, phần mềm hoặc nhu cầu công việc.",
                PurposeEn = "Manages multiple key-mapping profiles for different games, apps, or workflows.",
                HowToVi = "Chọn profile ở ô thả xuống; bấm ＋ để tạo mới, ✎ để đổi tên, 🗑 để xóa, ⭳ để xuất ra file .json, ⭱ để nhập từ file .json.",
                HowToEn = "Pick a profile from the dropdown; click ＋ to create, ✎ to rename, 🗑 to delete, ⭳ to export to .json, or ⭱ to import from .json.",
                TipsVi = "Nên xuất (Export) các profile quan trọng ra file .json để sao lưu hoặc chuyển sang máy khác.",
                TipsEn = "Export important profiles to .json files as backups or to share across machines."
            },
            new()
            {
                CategoryVi = "1. Thanh công cụ chính",
                CategoryEn = "1. Main Toolbar",
                Name = "🎯 Bind Target App & 🔄 Auto-App",
                PurposeVi = "Gắn một ứng dụng (.exe) vào Profile và tự động chuyển Profile khi bạn chuyển sang cửa sổ ứng dụng đó.",
                PurposeEn = "Links an application (.exe) to a Profile and automatically switches to it when that app becomes active.",
                HowToVi = "Chọn Profile → bấm 🎯 để chọn file .exe hoặc tiến trình đang chạy → bật 🔄 Auto-App: ON.",
                HowToEn = "Select a Profile → click 🎯 to bind an .exe or running process → turn on 🔄 Auto-App.",
                TipsVi = "Rất tiện khi dùng Photoshop, Premiere, OBS hoặc VS Code: chỉ cần Alt+Tab sang app là bộ phím tự đổi theo.",
                TipsEn = "Great for Photoshop, Premiere, OBS, or VS Code—simply Alt+Tab to the app and your keys switch automatically."
            },
            new()
            {
                CategoryVi = "1. Thanh công cụ chính",
                CategoryEn = "1. Main Toolbar",
                Name = "Keyboard Layout (Nav + Numpad / Numpad / StreamDeck 3x5 / TKL 87 / Full 104)",
                PurposeVi = "Thay đổi sơ đồ bàn phím hiển thị trên giao diện cho khớp với bàn phím vật lý bạn đang dùng.",
                PurposeEn = "Changes the visual keyboard layout to match the physical keyboard or macro pad you are using.",
                HowToVi = "Chọn kiểu bàn phím phù hợp từ danh sách thả xuống trên thanh công cụ.",
                HowToEn = "Select your preferred layout from the layout dropdown on the toolbar.",
                TipsVi = "Dùng bàn phím số rời thì chọn Numpad; muốn gọn như Stream Deck thì chọn StreamDeck 3x5.",
                TipsEn = "Use Numpad for numeric keypads, or StreamDeck 3x5 for a compact 15-key Stream Deck view."
            },
            new()
            {
                CategoryVi = "1. Thanh công cụ chính",
                CategoryEn = "1. Main Toolbar",
                Name = "⚙ Config",
                PurposeVi = "Ẩn hoặc hiện bảng cấu hình chi tiết ở bên phải màn hình.",
                PurposeEn = "Toggles the visibility of the right-hand key configuration panel.",
                HowToVi = "Bấm \"Config\" để thu gọn bảng cấu hình khi chỉ cần xem sơ đồ phím, bấm lần nữa để mở lại.",
                HowToEn = "Click \"Config\" to collapse the right panel when you only need the key map, and click again to reopen.",
                TipsVi = "Bạn cũng có thể kéo thanh ngăn dọc giữa sơ đồ phím và bảng Config để chỉnh độ rộng tùy ý.",
                TipsEn = "You can also drag the vertical splitter between the key map and Config panel to resize it."
            },
            new()
            {
                CategoryVi = "1. Thanh công cụ chính",
                CategoryEn = "1. Main Toolbar",
                Name = "🚀 Auto-start",
                PurposeVi = "Bật hoặc tắt chế độ tự động khởi chạy KeyboardStreamDeck cùng Windows.",
                PurposeEn = "Enables or disables launching KeyboardStreamDeck automatically when Windows starts.",
                HowToVi = "Bấm nút \"Auto-start\" trên thanh công cụ để chuyển trạng thái ON / OFF.",
                HowToEn = "Click \"Auto-start\" on the toolbar to toggle ON / OFF.",
                TipsVi = "Khi đóng cửa sổ chính bằng nút X, app sẽ thu nhỏ xuống khay hệ thống (System Tray) để tiếp tục chạy nền.",
                TipsEn = "Closing the main window with X minimizes the app to the System Tray so macros keep running in the background."
            },
            new()
            {
                CategoryVi = "1. Thanh công cụ chính",
                CategoryEn = "1. Main Toolbar",
                Name = "🎨 Theme Picker (Chủ đề giao diện)",
                PurposeVi = "Đổi bảng màu giao diện phần mềm giữa Default và nhiều chủ đề thiết kế sẵn.",
                PurposeEn = "Switches the application color theme between Default and curated themes.",
                HowToVi = "Bấm nút 🎨 trên thanh công cụ → bấm vào từng thẻ chủ đề để xem trước trực tiếp → bấm Áp dụng (Apply).",
                HowToEn = "Click the 🎨 button on the toolbar → click any theme card for a live preview → click Apply.",
                TipsVi = "Chủ đề \"Default\" giữ nguyên giao diện sáng ban đầu. Giao diện bạn chọn sẽ được lưu tự động cho lần mở sau.",
                TipsEn = "The \"Default\" theme preserves the original light look. Your selection is saved automatically."
            },
            new()
            {
                CategoryVi = "1. Thanh công cụ chính",
                CategoryEn = "1. Main Toolbar",
                Name = "🌐 Language (VI / EN)",
                PurposeVi = "Chuyển đổi ngôn ngữ hiển thị toàn phần mềm giữa Tiếng Việt và Tiếng Anh.",
                PurposeEn = "Switches the entire application UI between Vietnamese and English.",
                HowToVi = "Bấm nút 🌐 trên thanh công cụ để chuyển đổi ngay lập tức.",
                HowToEn = "Click the 🌐 button on the toolbar to switch languages immediately.",
                TipsVi = "Ngôn ngữ được lưu lại vào cài đặt để tự áp dụng mỗi khi khởi động app.",
                TipsEn = "Your language choice is saved in settings and restored on startup."
            },
            new()
            {
                CategoryVi = "1. Thanh công cụ chính",
                CategoryEn = "1. Main Toolbar",
                Name = "🔧 Settings",
                PurposeVi = "Cấu hình thông số kết nối USB (GUID, VID, PID), ngưỡng giữ phím Long-Press, đổi tên thiết bị USB và liên kết Zadig.",
                PurposeEn = "Configures USB connection parameters (GUID, VID, PID), Long-Press threshold, USB device renaming, and Zadig shortcut.",
                HowToVi = "Bấm \"Settings\", chỉnh sửa thông số rồi bấm Save.",
                HowToEn = "Click \"Settings\", adjust values as needed, and click Save.",
                TipsVi = "Ngưỡng Long-Press mặc định là 400ms; giảm xuống ~250ms nếu muốn kích hoạt giữ phím nhanh hơn.",
                TipsEn = "Default Long-Press threshold is 400ms; lower it to ~250ms if you want faster long-press triggers."
            },
            new()
            {
                CategoryVi = "1. Thanh công cụ chính",
                CategoryEn = "1. Main Toolbar",
                Name = "📚 Macro Library",
                PurposeVi = "Mở thư viện lưu trữ, ghi lại (Record) và quản lý các chuỗi phím macro tái sử dụng nhiều lần.",
                PurposeEn = "Opens the library to record, organize, and reuse saved keyboard macro sequences.",
                HowToVi = "Bấm \"Macro Library\" → bấm nút Record để gõ phím cần lưu → bấm F10 hoặc nút Dừng & Lưu.",
                HowToEn = "Click \"Macro Library\" → click Record and type your keys → press F10 or click Stop & Save.",
                TipsVi = "Trong lúc Record, màn hình sẽ hiện trực tiếp từng phím bạn vừa bấm kèm độ trễ (ms) để dễ kiểm tra.",
                TipsEn = "While recording, a live overlay displays every key you press along with its delay (ms)."
            },
            new()
            {
                CategoryVi = "1. Thanh công cụ chính",
                CategoryEn = "1. Main Toolbar",
                Name = "🖥 Mini Deck",
                PurposeVi = "Mở cửa sổ Stream Deck ảo nhỏ gọn luôn nổi trên màn hình để bấm macro bằng chuột hoặc màn hình cảm ứng.",
                PurposeEn = "Opens a compact always-on-top virtual deck so you can trigger macros with a mouse or touchscreen.",
                HowToVi = "Bấm \"Mini Deck\" trên thanh công cụ. Bạn có thể kéo viền để đổi kích thước, chuyển trang và xem số lần bấm.",
                HowToEn = "Click \"Mini Deck\" on the toolbar. Resize it freely, switch pages, and monitor press counts.",
                TipsVi = "Rất hữu ích khi test macro mà chưa cần cầm tới bàn phím phụ.",
                TipsEn = "Super handy for testing macros without reaching for your secondary keyboard."
            },
            new()
            {
                CategoryVi = "1. Thanh công cụ chính",
                CategoryEn = "1. Main Toolbar",
                Name = "🔇 Stop Audio",
                PurposeVi = "Dừng ngay lập tức tất cả âm thanh đang phát từ tính năng Soundboard.",
                PurposeEn = "Immediately stops all currently playing Soundboard audio.",
                HowToVi = "Bấm \"Stop Audio\" bất cứ lúc nào khi cần ngắt file âm thanh dài.",
                HowToEn = "Click \"Stop Audio\" anytime to cut off long audio clips.",
                TipsVi = "Nếu bạn thường xuyên phát nhạc nền hoặc meme dài, nên gắn thêm một phím tắt riêng hoặc dùng nút này để ngắt nhanh.",
                TipsEn = "Great for stopping long sound effects or background clips immediately."
            },

            // ── 2. Chế độ thực thi & Cấu hình phím (Execution & Key Config) ──
            new()
            {
                CategoryVi = "2. Chế độ thực thi & Cấu hình phím",
                CategoryEn = "2. Execution & Key Config",
                Name = "Short Press & Long Press",
                PurposeVi = "Cho phép một phím vật lý thực hiện 2 hành động khác nhau: bấm nhanh (Short Press) và nhấn giữ (Long Press).",
                PurposeEn = "Lets a single physical key trigger two different actions: a quick tap (Short Press) and a hold (Long Press).",
                HowToVi = "Chọn phím → chuyển qua lại giữa tab SHORT PRESS và LONG PRESS trong bảng bên phải để gán chuỗi hành động riêng.",
                HowToEn = "Select a key → switch between the SHORT PRESS and LONG PRESS tabs in the right panel to configure each.",
                TipsVi = "Nếu không gán gì cho Long Press, bấm nhanh vẫn kích hoạt Short Press ngay mà không cần đợi hết ngưỡng giữ.",
                TipsEn = "If Long Press is empty, Short Press triggers with zero delay."
            },
            new()
            {
                CategoryVi = "2. Chế độ thực thi & Cấu hình phím",
                CategoryEn = "2. Execution & Key Config",
                Name = "Execution Mode (Once / Hold / Toggle / Repeat / Sequence)",
                PurposeVi = "Quyết định cách chuỗi macro chạy khi bấm phím: chạy 1 lần, lặp khi giữ, bật/tắt liên tục, lặp N lần, hoặc chạy xoay vòng.",
                PurposeEn = "Controls how the macro runs: Once, Hold (repeat while held), Toggle (on/off loop), Repeat N times, or Sequence (cycle).",
                HowToVi = "Chọn chế độ trong mục \"Mode\" ở bảng cấu hình bên phải; chỉnh Repeat Count hoặc Interval nếu dùng Repeat/Toggle.",
                HowToEn = "Choose a mode under \"Mode\" in the right panel; set Repeat Count or Interval when using Repeat/Toggle.",
                TipsVi = "Khi có phím đang chạy Toggle, biểu ngữ màu cam sẽ hiện phía trên để bạn bấm \"Stop All\" ngắt nhanh nếu cần.",
                TipsEn = "When a Toggle macro is active, a banner appears at the top with a \"Stop All\" button."
            },
            new()
            {
                CategoryVi = "2. Chế độ thực thi & Cấu hình phím",
                CategoryEn = "2. Execution & Key Config",
                Name = "Page Navigation (◀ Page X/Y ▶, ＋ Page, 🗑 Page)",
                PurposeVi = "Chia một Profile thành nhiều trang (Page) khác nhau để mở rộng số lượng phím macro không giới hạn.",
                PurposeEn = "Organizes a Profile into multiple pages so you can have unlimited macro layouts.",
                HowToVi = "Dùng ◀ / ▶ để chuyển trang, bấm ＋ Page để thêm trang mới, bấm 🗑 Page để xóa trang hiện tại.",
                HowToEn = "Use ◀ / ▶ to switch pages, ＋ Page to add a new page, and 🗑 Page to delete the current page.",
                TipsVi = "Có thể gán action \"Switch Page\" lên 2 phím bất kỳ trên bàn phím để lật trang trực tiếp mà không cần dùng chuột.",
                TipsEn = "Bind \"Switch Page\" to two physical keys to flip pages directly without touching your mouse."
            },
            new()
            {
                CategoryVi = "2. Chế độ thực thi & Cấu hình phím",
                CategoryEn = "2. Execution & Key Config",
                Name = "Key Icon, Color & Toggle Active State",
                PurposeVi = "Tùy biến biểu tượng (Emoji hoặc ảnh), màu nền, màu viền của phím và màu trạng thái khi bật Toggle.",
                PurposeEn = "Customizes key icons (Emoji or image path), background/border colors, and active Toggle colors.",
                HowToVi = "Chọn phím → nhập Emoji hoặc chọn ảnh ở \"Key Icon\" → chọn màu ở \"Key Background/Border Color\" → bấm Save Binding.",
                HowToEn = "Select a key → set an Emoji or image in \"Key Icon\" → pick colors → click Save Binding.",
                TipsVi = "Chuột phải lên một phím trên sơ đồ để Copy, Paste hoặc Clear nhanh toàn bộ cấu hình của phím đó.",
                TipsEn = "Right-click any key on the map to quickly Copy, Paste, or Clear its entire binding."
            },

            // ── 3. Các loại hành động Macro (Macro Action Steps) ──
            new()
            {
                CategoryVi = "3. Các loại hành động Macro",
                CategoryEn = "3. Macro Action Steps",
                Name = "Hotkey (Tổ hợp phím)",
                PurposeVi = "Gửi một tổ hợp phím tắt bất kỳ như Ctrl+C, Alt+Tab, Win+Shift+S...",
                PurposeEn = "Sends any keyboard shortcut combination such as Ctrl+C, Alt+Tab, or Win+Shift+S.",
                HowToVi = "Bấm \"+ Add Macro\" → chọn Hotkey → nhập hoặc nhấn tổ hợp phím muốn gán.",
                HowToEn = "Click \"+ Add Macro\" → select Hotkey → enter or record the shortcut combination.",
                TipsVi = "Nên đặt Delay After khoảng 30–50ms nếu phía sau còn các bước gõ chữ hoặc chuyển cửa sổ.",
                TipsEn = "Add a 30–50ms Delay After if another step follows immediately."
            },
            new()
            {
                CategoryVi = "3. Các loại hành động Macro",
                CategoryEn = "3. Macro Action Steps",
                Name = "Launch App (Mở ứng dụng)",
                PurposeVi = "Khởi chạy nhanh một phần mềm, file thực thi (.exe) hoặc script kèm tham số dòng lệnh.",
                PurposeEn = "Launches an application (.exe) or script with optional command-line arguments.",
                HowToVi = "Chọn loại Launch App → nhập hoặc duyệt đường dẫn tới file .exe → điền Arguments nếu cần.",
                HowToEn = "Select Launch App → browse or enter the .exe path → optionally specify Arguments.",
                TipsVi = "Có thể dùng để mở nhanh trình duyệt kèm profile, mở VS Code vào một thư mục cụ thể, v.v.",
                TipsEn = "Useful for opening a browser profile or launching an IDE directly into a specific folder."
            },
            new()
            {
                CategoryVi = "3. Các loại hành động Macro",
                CategoryEn = "3. Macro Action Steps",
                Name = "Type Text (Gõ văn bản)",
                PurposeVi = "Tự động gõ một đoạn văn bản cố định tại vị trí con trỏ chuột hiện tại.",
                PurposeEn = "Automatically types a fixed text string at the current cursor position.",
                HowToVi = "Chọn loại Type Text → nhập nội dung văn bản cần gõ.",
                HowToEn = "Select Type Text → enter the text you want typed.",
                TipsVi = "Nếu đoạn văn bản dài hoặc có nhiều tiếng Việt có dấu / xuống dòng, hãy dùng System Action → ClipboardSnippet để dán tức thì và chuẩn xác hơn.",
                TipsEn = "For long, multi-line, or accented text, System Action → ClipboardSnippet pastes faster and more reliably."
            },
            new()
            {
                CategoryVi = "3. Các loại hành động Macro",
                CategoryEn = "3. Macro Action Steps",
                Name = "Open URL (Mở đường dẫn Web)",
                PurposeVi = "Mở một trang web bất kỳ bằng trình duyệt mặc định của Windows.",
                PurposeEn = "Opens any web URL in your default Windows browser.",
                HowToVi = "Chọn Open URL → dán đường dẫn (ví dụ https://youtube.com).",
                HowToEn = "Select Open URL → paste the target URL (e.g., https://youtube.com).",
                TipsVi = "Nhớ điền đầy đủ tiền tố https:// để Windows mở đúng bằng trình duyệt.",
                TipsEn = "Include the https:// prefix so Windows opens it reliably in your browser."
            },
            new()
            {
                CategoryVi = "3. Các loại hành động Macro",
                CategoryEn = "3. Macro Action Steps",
                Name = "Media Key (Điều khiển Media)",
                PurposeVi = "Điều khiển phát nhạc/video (Play/Pause, Next, Previous, Volume Up/Down, Mute).",
                PurposeEn = "Controls media playback (Play/Pause, Next, Previous, Volume Up/Down, Mute).",
                HowToVi = "Chọn Media Key → chọn hành động Media mong muốn từ danh sách.",
                HowToEn = "Select Media Key → pick the desired media control action.",
                TipsVi = "Hoạt động toàn cục kể cả khi bạn đang chơi game hoặc ở trong ứng dụng khác.",
                TipsEn = "Works globally even while you are in full-screen games or other apps."
            },
            new()
            {
                CategoryVi = "3. Các loại hành động Macro",
                CategoryEn = "3. Macro Action Steps",
                Name = "Soundboard (Phát âm thanh)",
                PurposeVi = "Phát một file âm thanh (.mp3, .wav...) với mức âm lượng tùy chỉnh.",
                PurposeEn = "Plays an audio file (.mp3, .wav, etc.) with customizable volume.",
                HowToVi = "Chọn Soundboard → chọn đường dẫn file âm thanh, chỉnh Volume (0–100%) và tùy chọn Stop Others.",
                HowToEn = "Select Soundboard → choose the audio file, adjust Volume (0–100%), and optionally enable Stop Others.",
                TipsVi = "Bật \"Stop Others\" nếu muốn mỗi lần bấm chỉ phát 1 âm thanh, tự ngắt tiếng trước đó.",
                TipsEn = "Enable \"Stop Others\" to automatically stop any previous sound before playing the new one."
            },
            new()
            {
                CategoryVi = "3. Các loại hành động Macro",
                CategoryEn = "3. Macro Action Steps",
                Name = "Timer / Countdown (Hẹn giờ đếm ngược)",
                PurposeVi = "Đếm ngược số giây cho một công việc và hiển thị thông báo khi hết giờ, kèm đồng hồ nhỏ nổi trên màn hình.",
                PurposeEn = "Counts down a specified number of seconds, notifies you when time is up, and optionally shows a floating clock.",
                HowToVi = "Chọn Timer → đặt tên (Timer Label), nhập số giây (Duration) và tích chọn \"Hiện đồng hồ đếm ngược nổi trên màn hình\" nếu muốn theo dõi trực tiếp.",
                HowToEn = "Select Timer → set Timer Label, Duration (seconds), and check \"Show floating countdown clock on screen\" if desired.",
                TipsVi = "Bạn có thể kéo thả chiếc đồng hồ đếm ngược đi bất kỳ đâu trên màn hình; nó sẽ tự nhớ vị trí và tự ẩn sau khi hết giờ.",
                TipsEn = "You can drag the floating clock anywhere on screen; it remembers its position and auto-hides after finishing."
            },
            new()
            {
                CategoryVi = "3. Các loại hành động Macro",
                CategoryEn = "3. Macro Action Steps",
                Name = "OBS Action (Điều khiển OBS Studio)",
                PurposeVi = "Điều khiển OBS Studio từ xa qua OBS WebSocket (ToggleStream, ToggleRecord, SwitchScene, MuteSource).",
                PurposeEn = "Controls OBS Studio via OBS WebSocket (ToggleStream, ToggleRecord, SwitchScene, MuteSource).",
                HowToVi = "Bật WebSocket Server trong OBS (Tools → WebSocket Server Settings) → điền Host, Port (mặc định 4455), Password và Action tương ứng.",
                HowToEn = "Enable WebSocket Server in OBS (Tools → WebSocket Server Settings) → enter Host, Port (default 4455), Password, and Action.",
                TipsVi = "Khi dùng SwitchScene hoặc MuteSource, phải nhập chính xác tên Scene/Source như trong OBS.",
                TipsEn = "For SwitchScene or MuteSource, enter the exact Scene/Source name as shown in OBS."
            },
            new()
            {
                CategoryVi = "3. Các loại hành động Macro",
                CategoryEn = "3. Macro Action Steps",
                Name = "Switch Page / Switch Profile / Open Folder",
                PurposeVi = "Điều hướng giữa các trang (Page), chuyển nhanh sang Profile khác, hoặc mở/quay lại thư mục phím con (Folder).",
                PurposeEn = "Navigates between pages, switches to another Profile, or opens/exits a nested key Folder.",
                HowToVi = "Chọn loại tương ứng (Switch Page, Switch Profile, hoặc Open Folder) và chọn đích đến.",
                HowToEn = "Choose Switch Page, Switch Profile, or Open Folder and select the target.",
                TipsVi = "Dùng Folder giúp bạn gom nhóm 10–15 phím chuyên dụng vào 1 nút duy nhất mà vẫn giữ trang chính gọn gàng.",
                TipsEn = "Folders let you group 10–15 specialized keys behind a single button while keeping your main page clean."
            },

            // ── 4. Tác vụ hệ thống (System Actions) ──
            new()
            {
                CategoryVi = "4. Tác vụ hệ thống (System Actions)",
                CategoryEn = "4. System Actions",
                Name = "ClipboardSnippet",
                PurposeVi = "Copy sẵn một đoạn văn bản mẫu vào Clipboard và tự động bấm Ctrl+V để dán ngay lập tức.",
                PurposeEn = "Copies a preset text snippet to the Windows Clipboard and immediately pastes it with Ctrl+V.",
                HowToVi = "Chọn System Action → chọn \"ClipboardSnippet\" → nhập đoạn văn bản mẫu vào ô phía dưới.",
                HowToEn = "Select System Action → choose \"ClipboardSnippet\" → enter your snippet text in the box below.",
                TipsVi = "Dán cực nhanh cả đoạn dài, giữ nguyên xuống dòng và tiếng Việt có dấu. Lưu ý: thao tác này sẽ ghi đè nội dung Clipboard hiện tại.",
                TipsEn = "Pastes long or multi-line text instantly. Note: this replaces your current Clipboard contents."
            },
            new()
            {
                CategoryVi = "4. Tác vụ hệ thống (System Actions)",
                CategoryEn = "4. System Actions",
                Name = "MuteMic",
                PurposeVi = "Bật / tắt tiếng Micro mặc định của Windows chỉ với 1 lần bấm.",
                PurposeEn = "Toggles mute on your default Windows microphone with a single key press.",
                HowToVi = "Chọn System Action → chọn \"MuteMic\".",
                HowToEn = "Select System Action → choose \"MuteMic\".",
                TipsVi = "Rất tiện khi họp Zoom/Meet/Discord; thông báo HUD sẽ báo rõ Mic: MUTED hoặc Mic: ACTIVE.",
                TipsEn = "Ideal for Zoom/Meet/Discord calls; the HUD overlay confirms Mic: MUTED or Mic: ACTIVE."
            },
            new()
            {
                CategoryVi = "4. Tác vụ hệ thống (System Actions)",
                CategoryEn = "4. System Actions",
                Name = "AlwaysOnTop / MinimizeWindow / MaximizeWindow",
                PurposeVi = "Ghim cửa sổ đang mở luôn nổi trên cùng (AlwaysOnTop), thu nhỏ xuống taskbar hoặc phóng to/khôi phục cửa sổ.",
                PurposeEn = "Pins the active window always-on-top, minimizes it, or toggles maximize/restore.",
                HowToVi = "Chọn System Action → chọn AlwaysOnTop, MinimizeWindow hoặc MaximizeWindow.",
                HowToEn = "Select System Action → choose AlwaysOnTop, MinimizeWindow, or MaximizeWindow.",
                TipsVi = "Dùng AlwaysOnTop để ghim cửa sổ ghi chú, máy tính hoặc video hướng dẫn đè lên trên khi làm việc.",
                TipsEn = "Use AlwaysOnTop to keep notes, a calculator, or a reference video pinned while working."
            },
            new()
            {
                CategoryVi = "4. Tác vụ hệ thống (System Actions)",
                CategoryEn = "4. System Actions",
                Name = "Screenshot / LockScreen / Sleep",
                PurposeVi = "Mở công cụ chụp màn hình Windows (Win+Shift+S), khóa màn hình ngay lập tức, hoặc đưa máy vào chế độ ngủ (Sleep).",
                PurposeEn = "Opens Windows Snipping Tool (Win+Shift+S), locks the PC immediately, or puts the PC to sleep.",
                HowToVi = "Chọn System Action → chọn Screenshot, LockScreen hoặc Sleep.",
                HowToEn = "Select System Action → choose Screenshot, LockScreen, or Sleep.",
                TipsVi = "Nên đặt LockScreen hoặc Sleep ở chế độ Long Press để tránh bấm nhầm.",
                TipsEn = "Consider assigning LockScreen or Sleep to Long Press to prevent accidental triggers."
            },

            // ── 5. Công cụ nâng cao (Advanced Tools) ──
            new()
            {
                CategoryVi = "5. Công cụ nâng cao",
                CategoryEn = "5. Advanced Tools",
                Name = "Rename USB Device (Đổi tên bàn phím USB)",
                PurposeVi = "Đổi tên hiển thị (FriendlyName) của từng bàn phím USB trong Windows Device Manager để dễ phân biệt khi dùng nhiều bàn phím.",
                PurposeEn = "Renames USB keyboards (FriendlyName) in Windows Device Manager so multiple identical keyboards are easy to tell apart.",
                HowToVi = "Mở Settings → bấm \"Open →\" ở mục Rename USB Device → chọn thiết bị → nhập tên mới → bấm Rename.",
                HowToEn = "Open Settings → click \"Open →\" under Rename USB Device → select a device → enter a new name → click Rename.",
                TipsVi = "Cần chạy phần mềm bằng quyền Administrator (Run as administrator) để ghi được vào Windows Registry.",
                TipsEn = "Requires running the app as Administrator to write the FriendlyName into the Windows Registry."
            },
            new()
            {
                CategoryVi = "5. Công cụ nâng cao",
                CategoryEn = "5. Advanced Tools",
                Name = "Zadig (WinUSB Driver Tool)",
                PurposeVi = "Liên kết và mở nhanh công cụ Zadig để cài driver WinUSB cho bàn phím phụ.",
                PurposeEn = "Links and launches Zadig with Administrator privileges to install the WinUSB driver for your secondary keyboard.",
                HowToVi = "Mở Settings → bấm \"Add Zadig\" để chọn file zadig.exe → các lần sau chỉ cần bấm \"Open Zadig\".",
                HowToEn = "Open Settings → click \"Add Zadig\" to locate zadig.exe → afterwards click \"Open Zadig\" to launch it.",
                TipsVi = "Cẩn thận chọn đúng interface của bàn phím phụ trong Zadig trước khi cài WinUSB để không làm mất phím chính.",
                TipsEn = "Be careful to select only your secondary keyboard interface in Zadig before installing WinUSB."
            }
        };
    }
}
