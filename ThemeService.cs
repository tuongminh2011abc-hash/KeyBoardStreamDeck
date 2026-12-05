using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace KeyboardStreamDeck
{
    public sealed class ThemeDefinition
    {
        public string Id { get; init; } = "Default";
        public string Name { get; init; } = "Default";
        public string Description { get; init; } = string.Empty;
        public string DescriptionEn { get; init; } = string.Empty;
        public bool IsDark { get; init; }
        public Dictionary<string, Color> Colors { get; init; } = new();

        public string GetDescription()
            => L.Pick(string.IsNullOrEmpty(DescriptionEn) ? Description : DescriptionEn, Description);

        public Color PreviewBgBase => Colors.GetValueOrDefault("BgBase");
        public Color PreviewBgPanel => Colors.GetValueOrDefault("BgPanel");
        public Color PreviewAccent => Colors.GetValueOrDefault("AccentBlue");
        public Color PreviewKeyAssigned => Colors.GetValueOrDefault("KeyAssigned");
        public Color PreviewText => Colors.GetValueOrDefault("TextPrimary");
    }

    /// <summary>
    /// Quản lý danh sách chủ đề giao diện và áp dụng màu sắc động lên toàn bộ ứng dụng.
    /// </summary>
    public static class ThemeService
    {
        private static Color Hex(string hex) => (Color)ColorConverter.ConvertFromString(hex);

        public static IReadOnlyList<ThemeDefinition> Themes { get; } = new List<ThemeDefinition>
        {
            new ThemeDefinition
            {
                Id = "Default",
                Name = "Default",
                Description = "Giao diện sáng nguyên bản, tối giản và sắc nét",
                DescriptionEn = "Original crisp light design, clean and minimal",
                IsDark = false,
                Colors = new()
                {
                    ["BgBase"]              = Hex("#FFFFFF"),
                    ["BgPanel"]             = Hex("#F7F7F5"),
                    ["BgHover"]             = Hex("#EFEFED"),
                    ["BgSelected"]          = Hex("#E9E9E7"),
                    ["BgDeep"]              = Hex("#F1F1EF"),
                    ["TextPrimary"]         = Hex("#0A0A0A"),
                    ["TextSecondary"]       = Hex("#1A1A1A"),
                    ["TextHint"]            = Hex("#555555"),
                    ["TextOnAccent"]        = Hex("#FFFFFF"),
                    ["AccentBlue"]          = Hex("#2383E2"),
                    ["AccentBlueBg"]        = Hex("#E8F3FF"),
                    ["AccentGreen"]         = Hex("#0F9B58"),
                    ["AccentRed"]           = Hex("#E03E3E"),
                    ["AccentOrange"]        = Hex("#D9730D"),
                    ["TextLabel"]           = Hex("#2383E2"),
                    ["BorderLight"]         = Hex("#C0C0BC"),
                    ["BorderMedium"]        = Hex("#8A8A85"),
                    ["KeyUnassigned"]       = Hex("#F7F7F5"),
                    ["KeyUnassignedBorder"] = Hex("#8A8A85"),
                    ["KeyAssigned"]         = Hex("#E8F3FF"),
                    ["KeyAssignedBorder"]   = Hex("#2383E2"),
                    ["KeyActive"]           = Hex("#2383E2"),
                    ["KeyActiveBorder"]     = Hex("#1A6BC9"),
                    ["KeyInactive"]         = Hex("#F7F7F5"),
                    ["KeyInactiveBorder"]   = Hex("#C0C0BC"),
                }
            },
            new ThemeDefinition
            {
                Id = "MidnightDark",
                Name = "Midnight Dark",
                Description = "Tối hiện đại kiểu studio, dịu mắt khi làm việc ban đêm",
                DescriptionEn = "Modern dark studio palette, easy on the eyes at night",
                IsDark = true,
                Colors = new()
                {
                    ["BgBase"]              = Hex("#12141C"),
                    ["BgPanel"]             = Hex("#1A1D29"),
                    ["BgHover"]             = Hex("#242938"),
                    ["BgSelected"]          = Hex("#2D3346"),
                    ["BgDeep"]              = Hex("#0D0E14"),
                    ["TextPrimary"]         = Hex("#F1F5F9"),
                    ["TextSecondary"]       = Hex("#CBD5E1"),
                    ["TextHint"]            = Hex("#94A3B8"),
                    ["TextOnAccent"]        = Hex("#FFFFFF"),
                    ["AccentBlue"]          = Hex("#3B82F6"),
                    ["AccentBlueBg"]        = Hex("#1E3A5F"),
                    ["AccentGreen"]         = Hex("#22C55E"),
                    ["AccentRed"]           = Hex("#EF4444"),
                    ["AccentOrange"]        = Hex("#F59E0B"),
                    ["TextLabel"]           = Hex("#60A5FA"),
                    ["BorderLight"]         = Hex("#2E3446"),
                    ["BorderMedium"]        = Hex("#475569"),
                    ["KeyUnassigned"]       = Hex("#1E2230"),
                    ["KeyUnassignedBorder"] = Hex("#334155"),
                    ["KeyAssigned"]         = Hex("#1E3A5F"),
                    ["KeyAssignedBorder"]   = Hex("#3B82F6"),
                    ["KeyActive"]           = Hex("#3B82F6"),
                    ["KeyActiveBorder"]     = Hex("#2563EB"),
                    ["KeyInactive"]         = Hex("#1A1D29"),
                    ["KeyInactiveBorder"]   = Hex("#2E3446"),
                }
            },
            new ThemeDefinition
            {
                Id = "NordicFrost",
                Name = "Nordic Frost",
                Description = "Tông xám xanh Bắc Âu thanh lịch, tương phản êm dịu",
                DescriptionEn = "Cool Arctic slate-blue palette with soft contrast",
                IsDark = true,
                Colors = new()
                {
                    ["BgBase"]              = Hex("#2E3440"),
                    ["BgPanel"]             = Hex("#3B4252"),
                    ["BgHover"]             = Hex("#434C5E"),
                    ["BgSelected"]          = Hex("#4C566A"),
                    ["BgDeep"]              = Hex("#242933"),
                    ["TextPrimary"]         = Hex("#ECEFF4"),
                    ["TextSecondary"]       = Hex("#D8DEE9"),
                    ["TextHint"]            = Hex("#9AA5B8"),
                    ["TextOnAccent"]        = Hex("#1E222A"),
                    ["AccentBlue"]          = Hex("#88C0D0"),
                    ["AccentBlueBg"]        = Hex("#364D59"),
                    ["AccentGreen"]         = Hex("#A3BE8C"),
                    ["AccentRed"]           = Hex("#BF616A"),
                    ["AccentOrange"]        = Hex("#EBCB8B"),
                    ["TextLabel"]           = Hex("#88C0D0"),
                    ["BorderLight"]         = Hex("#4C566A"),
                    ["BorderMedium"]        = Hex("#616E88"),
                    ["KeyUnassigned"]       = Hex("#3B4252"),
                    ["KeyUnassignedBorder"] = Hex("#4C566A"),
                    ["KeyAssigned"]         = Hex("#364D59"),
                    ["KeyAssignedBorder"]   = Hex("#88C0D0"),
                    ["KeyActive"]           = Hex("#88C0D0"),
                    ["KeyActiveBorder"]     = Hex("#5E81AC"),
                    ["KeyInactive"]         = Hex("#2E3440"),
                    ["KeyInactiveBorder"]   = Hex("#434C5E"),
                }
            },
            new ThemeDefinition
            {
                Id = "CyberpunkNeon",
                Name = "Cyberpunk Neon",
                Description = "Nền tím đậm kết hợp điểm nhấn neon rực rỡ",
                DescriptionEn = "Deep obsidian violet with vibrant neon highlights",
                IsDark = true,
                Colors = new()
                {
                    ["BgBase"]              = Hex("#0F0B1A"),
                    ["BgPanel"]             = Hex("#18122B"),
                    ["BgHover"]             = Hex("#241B40"),
                    ["BgSelected"]          = Hex("#302354"),
                    ["BgDeep"]              = Hex("#090612"),
                    ["TextPrimary"]         = Hex("#F5F3FF"),
                    ["TextSecondary"]       = Hex("#DDD6FE"),
                    ["TextHint"]            = Hex("#A78BFA"),
                    ["TextOnAccent"]        = Hex("#FFFFFF"),
                    ["AccentBlue"]          = Hex("#A855F7"),
                    ["AccentBlueBg"]        = Hex("#2E1A47"),
                    ["AccentGreen"]         = Hex("#2DD4BF"),
                    ["AccentRed"]           = Hex("#F43F5E"),
                    ["AccentOrange"]        = Hex("#FB923C"),
                    ["TextLabel"]           = Hex("#C084FC"),
                    ["BorderLight"]         = Hex("#3B2B63"),
                    ["BorderMedium"]        = Hex("#6D28D9"),
                    ["KeyUnassigned"]       = Hex("#1E1635"),
                    ["KeyUnassignedBorder"] = Hex("#3B2B63"),
                    ["KeyAssigned"]         = Hex("#2E1A47"),
                    ["KeyAssignedBorder"]   = Hex("#A855F7"),
                    ["KeyActive"]           = Hex("#A855F7"),
                    ["KeyActiveBorder"]     = Hex("#9333EA"),
                    ["KeyInactive"]         = Hex("#151024"),
                    ["KeyInactiveBorder"]   = Hex("#2E234E"),
                }
            },
            new ThemeDefinition
            {
                Id = "EmeraldForest",
                Name = "Emerald Forest",
                Description = "Xanh ngọc lục bảo trầm ấm, tập trung cao độ",
                DescriptionEn = "Calm deep emerald forest palette for focused work",
                IsDark = true,
                Colors = new()
                {
                    ["BgBase"]              = Hex("#0F1A17"),
                    ["BgPanel"]             = Hex("#162621"),
                    ["BgHover"]             = Hex("#1E342D"),
                    ["BgSelected"]          = Hex("#27433A"),
                    ["BgDeep"]              = Hex("#0A120F"),
                    ["TextPrimary"]         = Hex("#ECFDF5"),
                    ["TextSecondary"]       = Hex("#A7F3D0"),
                    ["TextHint"]            = Hex("#6EE7B7"),
                    ["TextOnAccent"]        = Hex("#06281E"),
                    ["AccentBlue"]          = Hex("#10B981"),
                    ["AccentBlueBg"]        = Hex("#133A2E"),
                    ["AccentGreen"]         = Hex("#34D399"),
                    ["AccentRed"]           = Hex("#F87171"),
                    ["AccentOrange"]        = Hex("#FBBF24"),
                    ["TextLabel"]           = Hex("#34D399"),
                    ["BorderLight"]         = Hex("#244237"),
                    ["BorderMedium"]        = Hex("#059669"),
                    ["KeyUnassigned"]       = Hex("#1A2D27"),
                    ["KeyUnassignedBorder"] = Hex("#2B4C40"),
                    ["KeyAssigned"]         = Hex("#133A2E"),
                    ["KeyAssignedBorder"]   = Hex("#10B981"),
                    ["KeyActive"]           = Hex("#10B981"),
                    ["KeyActiveBorder"]     = Hex("#059669"),
                    ["KeyInactive"]         = Hex("#13211D"),
                    ["KeyInactiveBorder"]   = Hex("#244237"),
                }
            },
            new ThemeDefinition
            {
                Id = "WarmEspresso",
                Name = "Warm Espresso",
                Description = "Nâu cà phê ấm áp kết hợp điểm nhấn vàng hổ phách",
                DescriptionEn = "Cozy warm espresso brown with amber accents",
                IsDark = true,
                Colors = new()
                {
                    ["BgBase"]              = Hex("#1C1714"),
                    ["BgPanel"]             = Hex("#26201C"),
                    ["BgHover"]             = Hex("#332B25"),
                    ["BgSelected"]          = Hex("#40362E"),
                    ["BgDeep"]              = Hex("#14100E"),
                    ["TextPrimary"]         = Hex("#FEF3C7"),
                    ["TextSecondary"]       = Hex("#E7D5C0"),
                    ["TextHint"]            = Hex("#A89582"),
                    ["TextOnAccent"]        = Hex("#1C140A"),
                    ["AccentBlue"]          = Hex("#F59E0B"),
                    ["AccentBlueBg"]        = Hex("#3D2B12"),
                    ["AccentGreen"]         = Hex("#84CC16"),
                    ["AccentRed"]           = Hex("#EF4444"),
                    ["AccentOrange"]        = Hex("#FB923C"),
                    ["TextLabel"]           = Hex("#FBBF24"),
                    ["BorderLight"]         = Hex("#40362E"),
                    ["BorderMedium"]        = Hex("#786554"),
                    ["KeyUnassigned"]       = Hex("#2B241F"),
                    ["KeyUnassignedBorder"] = Hex("#4A3E35"),
                    ["KeyAssigned"]         = Hex("#3D2B12"),
                    ["KeyAssignedBorder"]   = Hex("#F59E0B"),
                    ["KeyActive"]           = Hex("#F59E0B"),
                    ["KeyActiveBorder"]     = Hex("#D97706"),
                    ["KeyInactive"]         = Hex("#211B18"),
                    ["KeyInactiveBorder"]   = Hex("#3A3029"),
                }
            }
        };

        public static ThemeDefinition GetTheme(string? themeId)
        {
            return Themes.FirstOrDefault(t => string.Equals(t.Id, themeId, StringComparison.OrdinalIgnoreCase))
                ?? Themes[0];
        }

        public static ThemeDefinition ApplyTheme(string? themeId)
        {
            var theme = GetTheme(themeId);
            var res = Application.Current.Resources;

            foreach (var (key, color) in theme.Colors)
            {
                if (res[key] is SolidColorBrush existing && !existing.IsFrozen)
                {
                    existing.Color = color;
                }
                else
                {
                    res[key] = new SolidColorBrush(color);
                }
            }

            return theme;
        }
    }
}
