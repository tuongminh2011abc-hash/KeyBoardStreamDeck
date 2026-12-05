using System.Collections.Generic;

namespace KeyboardStreamDeck
{

    public static class HidKeyMap
    {

        private static readonly Dictionary<byte, string> _names = new()
        {
            // Letters A-Z (0x04 - 0x1D)
            { 0x04, "A" }, { 0x05, "B" }, { 0x06, "C" }, { 0x07, "D" },
            { 0x08, "E" }, { 0x09, "F" }, { 0x0A, "G" }, { 0x0B, "H" },
            { 0x0C, "I" }, { 0x0D, "J" }, { 0x0E, "K" }, { 0x0F, "L" },
            { 0x10, "M" }, { 0x11, "N" }, { 0x12, "O" }, { 0x13, "P" },
            { 0x14, "Q" }, { 0x15, "R" }, { 0x16, "S" }, { 0x17, "T" },
            { 0x18, "U" }, { 0x19, "V" }, { 0x1A, "W" }, { 0x1B, "X" },
            { 0x1C, "Y" }, { 0x1D, "Z" },

            // Top Row Numbers 1-0 (0x1E - 0x27)
            { 0x1E, "1" }, { 0x1F, "2" }, { 0x20, "3" }, { 0x21, "4" },
            { 0x22, "5" }, { 0x23, "6" }, { 0x24, "7" }, { 0x25, "8" },
            { 0x26, "9" }, { 0x27, "0" },

            // Control & Punctuation (0x28 - 0x39)
            { 0x28, "Enter" },
            { 0x29, "Esc" },
            { 0x2A, "Backspace" },
            { 0x2B, "Tab" },
            { 0x2C, "Space" },
            { 0x2D, "-" },
            { 0x2E, "=" },
            { 0x2F, "[" },
            { 0x30, "]" },
            { 0x31, "\\" },
            { 0x32, "#" },
            { 0x33, ";" },
            { 0x34, "'" },
            { 0x35, "`" },
            { 0x36, "," },
            { 0x37, "." },
            { 0x38, "/" },
            { 0x39, "Caps Lock" },

            // Function Keys F1-F12 (0x3A - 0x45)
            { 0x3A, "F1" },  { 0x3B, "F2" },  { 0x3C, "F3" },  { 0x3D, "F4" },
            { 0x3E, "F5" },  { 0x3F, "F6" },  { 0x40, "F7" },  { 0x41, "F8" },
            { 0x42, "F9" },  { 0x43, "F10" }, { 0x44, "F11" }, { 0x45, "F12" },

            // Navigation & Arrows (0x46 - 0x52)
            { 0x46, "Print Screen" },
            { 0x47, "Scroll Lock" },
            { 0x48, "Pause / Break" },
            { 0x49, "Insert" },
            { 0x4A, "Home" },
            { 0x4B, "Page Up" },
            { 0x4C, "Delete" },
            { 0x4D, "End" },
            { 0x4E, "Page Down" },
            { 0x4F, "Arrow Right" },
            { 0x50, "Arrow Left" },
            { 0x51, "Arrow Down" },
            { 0x52, "Arrow Up" },

            // Numpad (0x53 - 0x63)
            { 0x53, "Num Lock" },
            { 0x54, "Numpad /" },
            { 0x55, "Numpad *" },
            { 0x56, "Numpad -" },
            { 0x57, "Numpad +" },
            { 0x58, "Numpad Enter" },
            { 0x59, "Numpad 1" },
            { 0x5A, "Numpad 2" },
            { 0x5B, "Numpad 3" },
            { 0x5C, "Numpad 4" },
            { 0x5D, "Numpad 5" },
            { 0x5E, "Numpad 6" },
            { 0x5F, "Numpad 7" },
            { 0x60, "Numpad 8" },
            { 0x61, "Numpad 9" },
            { 0x62, "Numpad 0" },
            { 0x63, "Numpad ." },

            // Extra
            { 0x65, "Menu" },
        };

        public static string GetName(byte hidCode)
            => _names.TryGetValue(hidCode, out string? name)
               ? name
               : $"Key (0x{hidCode:X2})";

        public static bool IsTargetKey(byte hidCode)
            => _names.ContainsKey(hidCode);

        public static string GetModifierString(byte mod)
        {
            if (mod == 0) return "";
            var parts = new List<string>();
            if ((mod & 0x01) != 0) parts.Add("LCtrl");
            if ((mod & 0x02) != 0) parts.Add("LShift");
            if ((mod & 0x04) != 0) parts.Add("LAlt");
            if ((mod & 0x08) != 0) parts.Add("LWin");
            if ((mod & 0x10) != 0) parts.Add("RCtrl");
            if ((mod & 0x20) != 0) parts.Add("RShift");
            if ((mod & 0x40) != 0) parts.Add("RAlt");
            if ((mod & 0x80) != 0) parts.Add("RWin");
            return string.Join("+", parts);
        }
    }
}
