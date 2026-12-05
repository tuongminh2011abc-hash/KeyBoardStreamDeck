using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace KeyboardStreamDeck
{
    public sealed class LayoutOption
    {
        public string Id          { get; init; } = string.Empty;
        public string DisplayName { get; init; } = string.Empty;

        public override string ToString() => DisplayName;
    }

    public sealed record KeySlot(
        byte   Hid,
        string Label,
        double WidthUnits  = 1.0,
        double HeightUnits = 1.0,
        double FontSize    = 13.0,
        bool   IsSpacer    = false
    );

    /// <summary>
    /// Định nghĩa các layout bàn phím và tự động dựng giao diện WPF động theo layout được chọn.
    /// </summary>
    public static class KeyboardLayoutDefinitions
    {
        public static IReadOnlyList<LayoutOption> GetAvailableLayouts(bool isVietnamese) => new[]
        {
            new LayoutOption { Id = "NavNumpad",     DisplayName = isVietnamese ? "🎛  Nav + Numpad (30 phím)"   : "🎛  Nav + Numpad (30 keys)" },
            new LayoutOption { Id = "NumpadOnly",    DisplayName = isVietnamese ? "🔢  Chỉ Numpad (17 phím)"     : "🔢  Numpad Only (17 keys)" },
            new LayoutOption { Id = "StreamDeck3x5", DisplayName = isVietnamese ? "⬛  Stream Deck 3×5 (15 phím)" : "⬛  Stream Deck 3×5 (15 keys)" },
            new LayoutOption { Id = "TKL87",         DisplayName = isVietnamese ? "⌨  Bàn phím TKL (87 phím)"    : "⌨  TKL Keyboard (87 keys)" },
            new LayoutOption { Id = "FullSize104",   DisplayName = isVietnamese ? "⌨  Full-size (104 phím)"     : "⌨  Full-size (104 keys)" },
        };

        /// <summary>
        /// Dựng giao diện bàn phím vào hostPanel và trả về Dictionary ánh xạ HID -> (Button, TextBlock nhãn).
        /// </summary>
        public static Dictionary<byte, (Button btn, TextBlock lbl)> RenderLayout(
            string             layoutId,
            Panel              hostPanel,
            Style              keyStyle,
            RoutedEventHandler onKeyClick)
        {
            hostPanel.Children.Clear();
            var keyMap = new Dictionary<byte, (Button, TextBlock)>();

            switch (layoutId)
            {
                case "NumpadOnly":
                    RenderNumpadSection(hostPanel, keyStyle, onKeyClick, keyMap, unitSize: 64);
                    break;

                case "StreamDeck3x5":
                    RenderStreamDeck3x5(hostPanel, keyStyle, onKeyClick, keyMap);
                    break;

                case "TKL87":
                    RenderTklOrFullSize(hostPanel, keyStyle, onKeyClick, keyMap, includeNumpad: false);
                    break;

                case "FullSize104":
                    RenderTklOrFullSize(hostPanel, keyStyle, onKeyClick, keyMap, includeNumpad: true);
                    break;

                case "NavNumpad":
                default:
                    RenderNavAndNumpad(hostPanel, keyStyle, onKeyClick, keyMap);
                    break;
            }

            return keyMap;
        }

        // ═══════════════════════════════════════════════════════════════
        //  1. Nav + Numpad (Layout mặc định 30 phím)
        // ═══════════════════════════════════════════════════════════════
        private static void RenderNavAndNumpad(
            Panel host, Style keyStyle, RoutedEventHandler onClick,
            Dictionary<byte, (Button, TextBlock)> keyMap)
        {
            var root = new StackPanel { Orientation = Orientation.Horizontal };
            RenderNavSection(root, keyStyle, onClick, keyMap, unitSize: 64, rightMargin: 16);
            RenderNumpadSection(root, keyStyle, onClick, keyMap, unitSize: 64);
            host.Children.Add(root);
        }

        private static void RenderNavSection(
            Panel parent, Style keyStyle, RoutedEventHandler onClick,
            Dictionary<byte, (Button, TextBlock)> keyMap, double unitSize, double rightMargin)
        {
            double gap = 6;
            double cell = unitSize + gap;
            var container = new StackPanel { Margin = new Thickness(0, 0, rightMargin, 0) };
            container.Children.Add(CreateSectionHeader("Navigation"));

            // Row 0: PrtSc, ScrLk, Pause
            container.Children.Add(CreateUniformRow(new[]
            {
                new KeySlot(0x46, "PrtSc", 1, 1, 9),
                new KeySlot(0x47, "ScrLk", 1, 1, 9),
                new KeySlot(0x48, "Pause", 1, 1, 9),
            }, keyStyle, onClick, keyMap, unitSize, unitSize * 0.81));

            // Row 1: Ins, Home, PgUp
            container.Children.Add(CreateUniformRow(new[]
            {
                new KeySlot(0x49, "Ins",  1, 1, 10),
                new KeySlot(0x4A, "Home", 1, 1, 10),
                new KeySlot(0x4B, "PgUp", 1, 1, 10),
            }, keyStyle, onClick, keyMap, unitSize, unitSize * 0.81));

            // Row 2: Del, End, PgDn
            container.Children.Add(CreateUniformRow(new[]
            {
                new KeySlot(0x4C, "Del",  1, 1, 10),
                new KeySlot(0x4D, "End",  1, 1, 10),
                new KeySlot(0x4E, "PgDn", 1, 1, 10),
            }, keyStyle, onClick, keyMap, unitSize, unitSize * 0.81, bottomMargin: unitSize * 0.85));

            // Arrow cluster (3x2 grid)
            double btnH = unitSize * 0.81;
            double rowH = btnH + gap;
            var arrowGrid = new Grid { Width = cell * 3, Height = rowH * 2 };
            for (int c = 0; c < 3; c++) arrowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(cell) });
            for (int r = 0; r < 2; r++) arrowGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(rowH) });

            AddGridButton(arrowGrid, 1, 0, 1, 1, new KeySlot(0x52, "▲", 1, 1, 13), keyStyle, onClick, keyMap, unitSize, btnH);
            AddGridButton(arrowGrid, 0, 1, 1, 1, new KeySlot(0x50, "◀", 1, 1, 13), keyStyle, onClick, keyMap, unitSize, btnH);
            AddGridButton(arrowGrid, 1, 1, 1, 1, new KeySlot(0x51, "▼", 1, 1, 13), keyStyle, onClick, keyMap, unitSize, btnH);
            AddGridButton(arrowGrid, 2, 1, 1, 1, new KeySlot(0x4F, "▶", 1, 1, 13), keyStyle, onClick, keyMap, unitSize, btnH);

            container.Children.Add(arrowGrid);
            parent.Children.Add(container);
        }

        private static void RenderNumpadSection(
            Panel parent, Style keyStyle, RoutedEventHandler onClick,
            Dictionary<byte, (Button, TextBlock)> keyMap, double unitSize)
        {
            double gap = 6;
            double btnH = unitSize * 0.81;
            double colW = unitSize + gap;
            double rowH = btnH + gap;

            var container = new StackPanel();
            container.Children.Add(CreateSectionHeader("Numpad"));

            var grid = new Grid();
            for (int c = 0; c < 4; c++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(colW) });
            for (int r = 0; r < 5; r++) grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(rowH) });

            // Row 0
            AddGridButton(grid, 0, 0, 1, 1, new KeySlot(0x53, "NumLk", 1, 1, 9),  keyStyle, onClick, keyMap, unitSize, btnH);
            AddGridButton(grid, 1, 0, 1, 1, new KeySlot(0x54, "/",     1, 1, 14), keyStyle, onClick, keyMap, unitSize, btnH);
            AddGridButton(grid, 2, 0, 1, 1, new KeySlot(0x55, "*",     1, 1, 14), keyStyle, onClick, keyMap, unitSize, btnH);
            AddGridButton(grid, 3, 0, 1, 1, new KeySlot(0x56, "−",     1, 1, 14), keyStyle, onClick, keyMap, unitSize, btnH);

            // Row 1
            AddGridButton(grid, 0, 1, 1, 1, new KeySlot(0x5F, "7", 1, 1, 14), keyStyle, onClick, keyMap, unitSize, btnH);
            AddGridButton(grid, 1, 1, 1, 1, new KeySlot(0x60, "8", 1, 1, 14), keyStyle, onClick, keyMap, unitSize, btnH);
            AddGridButton(grid, 2, 1, 1, 1, new KeySlot(0x61, "9", 1, 1, 14), keyStyle, onClick, keyMap, unitSize, btnH);
            AddGridButton(grid, 3, 1, 1, 2, new KeySlot(0x57, "+", 1, 2, 16), keyStyle, onClick, keyMap, unitSize, double.NaN);

            // Row 2
            AddGridButton(grid, 0, 2, 1, 1, new KeySlot(0x5C, "4", 1, 1, 14), keyStyle, onClick, keyMap, unitSize, btnH);
            AddGridButton(grid, 1, 2, 1, 1, new KeySlot(0x5D, "5", 1, 1, 14), keyStyle, onClick, keyMap, unitSize, btnH);
            AddGridButton(grid, 2, 2, 1, 1, new KeySlot(0x5E, "6", 1, 1, 14), keyStyle, onClick, keyMap, unitSize, btnH);

            // Row 3
            AddGridButton(grid, 0, 3, 1, 1, new KeySlot(0x59, "1", 1, 1, 14), keyStyle, onClick, keyMap, unitSize, btnH);
            AddGridButton(grid, 1, 3, 1, 1, new KeySlot(0x5A, "2", 1, 1, 14), keyStyle, onClick, keyMap, unitSize, btnH);
            AddGridButton(grid, 2, 3, 1, 1, new KeySlot(0x5B, "3", 1, 1, 14), keyStyle, onClick, keyMap, unitSize, btnH);
            AddGridButton(grid, 3, 3, 1, 2, new KeySlot(0x58, "↵", 1, 2, 16), keyStyle, onClick, keyMap, unitSize, double.NaN);

            // Row 4
            AddGridButton(grid, 0, 4, 2, 1, new KeySlot(0x62, "0", 2, 1, 14), keyStyle, onClick, keyMap, double.NaN, btnH, horizontalContent: true);
            AddGridButton(grid, 2, 4, 1, 1, new KeySlot(0x63, ".", 1, 1, 14), keyStyle, onClick, keyMap, unitSize, btnH);

            container.Children.Add(grid);
            parent.Children.Add(container);
        }

        // ═══════════════════════════════════════════════════════════════
        //  2. Stream Deck 3x5 Grid (15 phím lớn, map vào F1–F12 + PrtSc/ScrLk/Pause)
        // ═══════════════════════════════════════════════════════════════
        private static void RenderStreamDeck3x5(
            Panel host, Style keyStyle, RoutedEventHandler onClick,
            Dictionary<byte, (Button, TextBlock)> keyMap)
        {
            var container = new StackPanel();
            container.Children.Add(CreateSectionHeader("Stream Deck 3×5 (F1–F12, PrtSc, ScrLk, Pause)"));

            var grid = new UniformGrid { Columns = 5, Rows = 3 };
            var keys = new[]
            {
                new KeySlot(0x3A, "F1",    1, 1, 14),
                new KeySlot(0x3B, "F2",    1, 1, 14),
                new KeySlot(0x3C, "F3",    1, 1, 14),
                new KeySlot(0x3D, "F4",    1, 1, 14),
                new KeySlot(0x3E, "F5",    1, 1, 14),

                new KeySlot(0x3F, "F6",    1, 1, 14),
                new KeySlot(0x40, "F7",    1, 1, 14),
                new KeySlot(0x41, "F8",    1, 1, 14),
                new KeySlot(0x42, "F9",    1, 1, 14),
                new KeySlot(0x43, "F10",   1, 1, 14),

                new KeySlot(0x44, "F11",   1, 1, 14),
                new KeySlot(0x45, "F12",   1, 1, 14),
                new KeySlot(0x46, "PrtSc", 1, 1, 12),
                new KeySlot(0x47, "ScrLk", 1, 1, 12),
                new KeySlot(0x48, "Pause", 1, 1, 12),
            };

            foreach (var slot in keys)
            {
                var (btn, lbl) = CreateKeyButton(slot, keyStyle, onClick, 92, 86, margin: 5);
                grid.Children.Add(btn);
                keyMap[slot.Hid] = (btn, lbl);
            }

            container.Children.Add(grid);
            host.Children.Add(container);
        }

        // ═══════════════════════════════════════════════════════════════
        //  3. TKL (87 phím) & Full-size (104 phím)
        // ═══════════════════════════════════════════════════════════════
        private static void RenderTklOrFullSize(
            Panel host, Style keyStyle, RoutedEventHandler onClick,
            Dictionary<byte, (Button, TextBlock)> keyMap, bool includeNumpad)
        {
            double u   = includeNumpad ? 38 : 44;  // 1u key width
            double h   = includeNumpad ? 38 : 44;  // key height
            double gap = 4;

            var root = new StackPanel { Orientation = Orientation.Horizontal };

            // ── Khối 60% Main Alpha + F-Row ──
            var mainBlock = new StackPanel { Margin = new Thickness(0, 0, 14, 0) };

            // F-Row: Esc + gap(1u) + F1..F4 + gap(0.5u) + F5..F8 + gap(0.5u) + F9..F12
            mainBlock.Children.Add(CreateRow(new[]
            {
                new KeySlot(0x29, "Esc", 1.0, 1, 10),
                new KeySlot(0, "", 1.0, 1, 10, IsSpacer: true),
                new KeySlot(0x3A, "F1",  1.0, 1, 10),
                new KeySlot(0x3B, "F2",  1.0, 1, 10),
                new KeySlot(0x3C, "F3",  1.0, 1, 10),
                new KeySlot(0x3D, "F4",  1.0, 1, 10),
                new KeySlot(0, "", 0.5, 1, 10, IsSpacer: true),
                new KeySlot(0x3E, "F5",  1.0, 1, 10),
                new KeySlot(0x3F, "F6",  1.0, 1, 10),
                new KeySlot(0x40, "F7",  1.0, 1, 10),
                new KeySlot(0x41, "F8",  1.0, 1, 10),
                new KeySlot(0, "", 0.5, 1, 10, IsSpacer: true),
                new KeySlot(0x42, "F9",  1.0, 1, 10),
                new KeySlot(0x43, "F10", 1.0, 1, 10),
                new KeySlot(0x44, "F11", 1.0, 1, 10),
                new KeySlot(0x45, "F12", 1.0, 1, 10),
            }, keyStyle, onClick, keyMap, u, h, gap, bottomMargin: 12));

            // Number Row
            mainBlock.Children.Add(CreateRow(new[]
            {
                new KeySlot(0x35, "`",    1.0, 1, 11),
                new KeySlot(0x1E, "1",    1.0, 1, 11),
                new KeySlot(0x1F, "2",    1.0, 1, 11),
                new KeySlot(0x20, "3",    1.0, 1, 11),
                new KeySlot(0x21, "4",    1.0, 1, 11),
                new KeySlot(0x22, "5",    1.0, 1, 11),
                new KeySlot(0x23, "6",    1.0, 1, 11),
                new KeySlot(0x24, "7",    1.0, 1, 11),
                new KeySlot(0x25, "8",    1.0, 1, 11),
                new KeySlot(0x26, "9",    1.0, 1, 11),
                new KeySlot(0x27, "0",    1.0, 1, 11),
                new KeySlot(0x2D, "-",    1.0, 1, 11),
                new KeySlot(0x2E, "=",    1.0, 1, 11),
                new KeySlot(0x2A, "Bksp", 2.0, 1, 10),
            }, keyStyle, onClick, keyMap, u, h, gap));

            // QWERTY Row
            mainBlock.Children.Add(CreateRow(new[]
            {
                new KeySlot(0x2B, "Tab", 1.5, 1, 10),
                new KeySlot(0x14, "Q",   1.0, 1, 11),
                new KeySlot(0x1A, "W",   1.0, 1, 11),
                new KeySlot(0x08, "E",   1.0, 1, 11),
                new KeySlot(0x15, "R",   1.0, 1, 11),
                new KeySlot(0x17, "T",   1.0, 1, 11),
                new KeySlot(0x1C, "Y",   1.0, 1, 11),
                new KeySlot(0x18, "U",   1.0, 1, 11),
                new KeySlot(0x0C, "I",   1.0, 1, 11),
                new KeySlot(0x12, "O",   1.0, 1, 11),
                new KeySlot(0x13, "P",   1.0, 1, 11),
                new KeySlot(0x2F, "[",   1.0, 1, 11),
                new KeySlot(0x30, "]",   1.0, 1, 11),
                new KeySlot(0x31, "\\",  1.5, 1, 11),
            }, keyStyle, onClick, keyMap, u, h, gap));

            // ASDF Row
            mainBlock.Children.Add(CreateRow(new[]
            {
                new KeySlot(0x39, "Caps",  1.75, 1, 10),
                new KeySlot(0x04, "A",     1.0,  1, 11),
                new KeySlot(0x16, "S",     1.0,  1, 11),
                new KeySlot(0x07, "D",     1.0,  1, 11),
                new KeySlot(0x09, "F",     1.0,  1, 11),
                new KeySlot(0x0A, "G",     1.0,  1, 11),
                new KeySlot(0x0B, "H",     1.0,  1, 11),
                new KeySlot(0x0D, "J",     1.0,  1, 11),
                new KeySlot(0x0E, "K",     1.0,  1, 11),
                new KeySlot(0x0F, "L",     1.0,  1, 11),
                new KeySlot(0x33, ";",     1.0,  1, 11),
                new KeySlot(0x34, "'",     1.0,  1, 11),
                new KeySlot(0x28, "Enter", 2.25, 1, 10),
            }, keyStyle, onClick, keyMap, u, h, gap));

            // ZXCV Row
            mainBlock.Children.Add(CreateRow(new[]
            {
                new KeySlot(0,    "Shift", 2.25, 1, 10),
                new KeySlot(0x1D, "Z",     1.0,  1, 11),
                new KeySlot(0x1B, "X",     1.0,  1, 11),
                new KeySlot(0x06, "C",     1.0,  1, 11),
                new KeySlot(0x19, "V",     1.0,  1, 11),
                new KeySlot(0x05, "B",     1.0,  1, 11),
                new KeySlot(0x11, "N",     1.0,  1, 11),
                new KeySlot(0x10, "M",     1.0,  1, 11),
                new KeySlot(0x36, ",",     1.0,  1, 11),
                new KeySlot(0x37, ".",     1.0,  1, 11),
                new KeySlot(0x38, "/",     1.0,  1, 11),
                new KeySlot(0,    "Shift", 2.75, 1, 10),
            }, keyStyle, onClick, keyMap, u, h, gap));

            // Bottom Row
            mainBlock.Children.Add(CreateRow(new[]
            {
                new KeySlot(0,    "Ctrl",  1.25, 1, 9),
                new KeySlot(0,    "Win",   1.25, 1, 9),
                new KeySlot(0,    "Alt",   1.25, 1, 9),
                new KeySlot(0x2C, "Space", 6.25, 1, 10),
                new KeySlot(0,    "Alt",   1.25, 1, 9),
                new KeySlot(0,    "Win",   1.25, 1, 9),
                new KeySlot(0x65, "Menu",  1.25, 1, 9),
                new KeySlot(0,    "Ctrl",  1.25, 1, 9),
            }, keyStyle, onClick, keyMap, u, h, gap));

            root.Children.Add(mainBlock);

            // ── Khối Navigation + Arrows ──
            var navBlock = new StackPanel { Margin = new Thickness(0, 0, includeNumpad ? 14 : 0, 0) };
            navBlock.Children.Add(CreateRow(new[]
            {
                new KeySlot(0x46, "PrtSc", 1, 1, 8.5),
                new KeySlot(0x47, "ScrLk", 1, 1, 8.5),
                new KeySlot(0x48, "Pause", 1, 1, 8.5),
            }, keyStyle, onClick, keyMap, u, h, gap, bottomMargin: 12));

            navBlock.Children.Add(CreateRow(new[]
            {
                new KeySlot(0x49, "Ins",  1, 1, 9),
                new KeySlot(0x4A, "Home", 1, 1, 9),
                new KeySlot(0x4B, "PgUp", 1, 1, 9),
            }, keyStyle, onClick, keyMap, u, h, gap));

            navBlock.Children.Add(CreateRow(new[]
            {
                new KeySlot(0x4C, "Del",  1, 1, 9),
                new KeySlot(0x4D, "End",  1, 1, 9),
                new KeySlot(0x4E, "PgDn", 1, 1, 9),
            }, keyStyle, onClick, keyMap, u, h, gap, bottomMargin: h + gap * 2));

            navBlock.Children.Add(CreateRow(new[]
            {
                new KeySlot(0,    "",  1, 1, 10, IsSpacer: true),
                new KeySlot(0x52, "▲", 1, 1, 11),
                new KeySlot(0,    "",  1, 1, 10, IsSpacer: true),
            }, keyStyle, onClick, keyMap, u, h, gap));

            navBlock.Children.Add(CreateRow(new[]
            {
                new KeySlot(0x50, "◀", 1, 1, 11),
                new KeySlot(0x51, "▼", 1, 1, 11),
                new KeySlot(0x4F, "▶", 1, 1, 11),
            }, keyStyle, onClick, keyMap, u, h, gap));

            root.Children.Add(navBlock);

            // ── Khối Numpad (nếu Full-size) ──
            if (includeNumpad)
            {
                var numBlock = new StackPanel();
                // Spacer cân bằng chiều cao F-Row ở trên
                numBlock.Children.Add(new Border { Height = h + 12 });

                double cellW = u + gap;
                double cellH = h + gap;
                var grid = new Grid();
                for (int c = 0; c < 4; c++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(cellW) });
                for (int r = 0; r < 5; r++) grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(cellH) });

                AddGridButton(grid, 0, 0, 1, 1, new KeySlot(0x53, "Num", 1, 1, 8.5), keyStyle, onClick, keyMap, u, h, margin: gap / 2);
                AddGridButton(grid, 1, 0, 1, 1, new KeySlot(0x54, "/",   1, 1, 11),  keyStyle, onClick, keyMap, u, h, margin: gap / 2);
                AddGridButton(grid, 2, 0, 1, 1, new KeySlot(0x55, "*",   1, 1, 11),  keyStyle, onClick, keyMap, u, h, margin: gap / 2);
                AddGridButton(grid, 3, 0, 1, 1, new KeySlot(0x56, "−",   1, 1, 11),  keyStyle, onClick, keyMap, u, h, margin: gap / 2);

                AddGridButton(grid, 0, 1, 1, 1, new KeySlot(0x5F, "7", 1, 1, 11), keyStyle, onClick, keyMap, u, h, margin: gap / 2);
                AddGridButton(grid, 1, 1, 1, 1, new KeySlot(0x60, "8", 1, 1, 11), keyStyle, onClick, keyMap, u, h, margin: gap / 2);
                AddGridButton(grid, 2, 1, 1, 1, new KeySlot(0x61, "9", 1, 1, 11), keyStyle, onClick, keyMap, u, h, margin: gap / 2);
                AddGridButton(grid, 3, 1, 1, 2, new KeySlot(0x57, "+", 1, 2, 13), keyStyle, onClick, keyMap, u, double.NaN, margin: gap / 2);

                AddGridButton(grid, 0, 2, 1, 1, new KeySlot(0x5C, "4", 1, 1, 11), keyStyle, onClick, keyMap, u, h, margin: gap / 2);
                AddGridButton(grid, 1, 2, 1, 1, new KeySlot(0x5D, "5", 1, 1, 11), keyStyle, onClick, keyMap, u, h, margin: gap / 2);
                AddGridButton(grid, 2, 2, 1, 1, new KeySlot(0x5E, "6", 1, 1, 11), keyStyle, onClick, keyMap, u, h, margin: gap / 2);

                AddGridButton(grid, 0, 3, 1, 1, new KeySlot(0x59, "1", 1, 1, 11), keyStyle, onClick, keyMap, u, h, margin: gap / 2);
                AddGridButton(grid, 1, 3, 1, 1, new KeySlot(0x5A, "2", 1, 1, 11), keyStyle, onClick, keyMap, u, h, margin: gap / 2);
                AddGridButton(grid, 2, 3, 1, 1, new KeySlot(0x5B, "3", 1, 1, 11), keyStyle, onClick, keyMap, u, h, margin: gap / 2);
                AddGridButton(grid, 3, 3, 1, 2, new KeySlot(0x58, "↵", 1, 2, 13), keyStyle, onClick, keyMap, u, double.NaN, margin: gap / 2);

                AddGridButton(grid, 0, 4, 2, 1, new KeySlot(0x62, "0", 2, 1, 11), keyStyle, onClick, keyMap, double.NaN, h, horizontalContent: true, margin: gap / 2);
                AddGridButton(grid, 2, 4, 1, 1, new KeySlot(0x63, ".", 1, 1, 11), keyStyle, onClick, keyMap, u, h, margin: gap / 2);

                numBlock.Children.Add(grid);
                root.Children.Add(numBlock);
            }

            host.Children.Add(root);
        }

        // ═══════════════════════════════════════════════════════════════
        //  UI Builder Helpers
        // ═══════════════════════════════════════════════════════════════
        private static TextBlock CreateSectionHeader(string text)
        {
            var tb = new TextBlock
            {
                Text                = text,
                FontSize            = 10,
                FontWeight          = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin              = new Thickness(0, 0, 0, 6)
            };
            tb.SetResourceReference(TextBlock.ForegroundProperty, "TextHint");
            return tb;
        }

        private static UniformGrid CreateUniformRow(
            KeySlot[] slots, Style keyStyle, RoutedEventHandler onClick,
            Dictionary<byte, (Button, TextBlock)> keyMap,
            double width, double height, double bottomMargin = 0)
        {
            var row = new UniformGrid { Columns = slots.Length, Rows = 1, Margin = new Thickness(0, 0, 0, bottomMargin) };
            foreach (var slot in slots)
            {
                var (btn, lbl) = CreateKeyButton(slot, keyStyle, onClick, width, height);
                row.Children.Add(btn);
                if (slot.Hid != 0)
                    keyMap[slot.Hid] = (btn, lbl);
            }
            return row;
        }

        private static StackPanel CreateRow(
            KeySlot[] slots, Style keyStyle, RoutedEventHandler onClick,
            Dictionary<byte, (Button, TextBlock)> keyMap,
            double unitWidth, double height, double gap, double bottomMargin = 4)
        {
            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin      = new Thickness(0, 0, 0, bottomMargin)
            };

            double marginHalf = gap / 2.0;
            foreach (var slot in slots)
            {
                // Tính chiều rộng thực tế có bù gap cho phím rộng (VD 2u = 2*unitWidth + gap)
                double width = slot.WidthUnits * unitWidth + Math.Max(0, slot.WidthUnits - 1.0) * gap;

                if (slot.IsSpacer)
                {
                    row.Children.Add(new Border
                    {
                        Width  = width,
                        Height = height,
                        Margin = new Thickness(marginHalf)
                    });
                    continue;
                }

                var (btn, lbl) = CreateKeyButton(slot, keyStyle, onClick, width, height, margin: marginHalf);
                row.Children.Add(btn);
                if (slot.Hid != 0)
                    keyMap[slot.Hid] = (btn, lbl);
            }
            return row;
        }

        private static void AddGridButton(
            Grid grid, int col, int row, int colSpan, int rowSpan,
            KeySlot slot, Style keyStyle, RoutedEventHandler onClick,
            Dictionary<byte, (Button, TextBlock)> keyMap,
            double width, double height, bool horizontalContent = false, double margin = 3)
        {
            var (btn, lbl) = CreateKeyButton(slot, keyStyle, onClick, width, height, horizontalContent, margin);
            Grid.SetColumn(btn, col);
            Grid.SetRow(btn, row);
            if (colSpan > 1) Grid.SetColumnSpan(btn, colSpan);
            if (rowSpan > 1) Grid.SetRowSpan(btn, rowSpan);
            grid.Children.Add(btn);
            if (slot.Hid != 0)
                keyMap[slot.Hid] = (btn, lbl);
        }

        private static (Button btn, TextBlock lbl) CreateKeyButton(
            KeySlot slot, Style keyStyle, RoutedEventHandler onClick,
            double width, double height, bool horizontalContent = false, double margin = 3)
        {
            var iconImg = new Image
            {
                Name                = "KeyIconImg",
                Width               = 22,
                Height              = 22,
                Margin              = new Thickness(0, 0, 0, 2),
                Visibility          = Visibility.Collapsed,
                Stretch             = System.Windows.Media.Stretch.Uniform
            };

            var iconTxt = new TextBlock
            {
                Name                = "KeyIconTxt",
                Text                = string.Empty,
                FontSize            = 16,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment   = VerticalAlignment.Center,
                Visibility          = Visibility.Collapsed
            };

            var titleTb = new TextBlock
            {
                Text                = slot.Label,
                FontSize            = slot.FontSize,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment   = VerticalAlignment.Center
            };
            titleTb.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");

            var macroLbl = new TextBlock
            {
                Text                = string.Empty,
                FontSize            = 8,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment   = VerticalAlignment.Center,
                TextTrimming        = TextTrimming.CharacterEllipsis
            };
            macroLbl.SetResourceReference(TextBlock.ForegroundProperty, "TextLabel");

            var panel = new StackPanel
            {
                Orientation         = horizontalContent ? Orientation.Horizontal : Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment   = VerticalAlignment.Center
            };
            if (horizontalContent) titleTb.Margin = new Thickness(0, 0, 6, 0);
            panel.Children.Add(iconImg);
            panel.Children.Add(iconTxt);
            panel.Children.Add(titleTb);
            panel.Children.Add(macroLbl);

            var btn = new Button
            {
                Style     = keyStyle,
                Tag       = "unassigned",
                Margin    = new Thickness(margin),
                Content   = panel,
                AllowDrop = slot.Hid != 0
            };

            if (!double.IsNaN(width))  btn.Width  = width;
            if (!double.IsNaN(height)) btn.Height = height;

            if (slot.Hid != 0)
            {
                btn.DataContext = slot.Hid;
                btn.Click      += onClick;
            }
            else
            {
                // Phím Modifier (Ctrl/Shift/Alt/Win) hiện chỉ làm khung hiển thị
                btn.IsEnabled = false;
                btn.Opacity   = 0.45;
            }

            return (btn, macroLbl);
        }
    }
}
