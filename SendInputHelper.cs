using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace KeyboardStreamDeck
{

    public static class SendInputHelper
    {

        [StructLayout(LayoutKind.Sequential)]
        private struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint   dwFlags;
            public uint   time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT
        {
            public int    dx, dy;
            public uint   mouseData, dwFlags, time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct HARDWAREINPUT
        {
            public uint uMsg, wParamL, wParamH;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct INPUT_UNION
        {
            [FieldOffset(0)] public KEYBDINPUT    ki;
            [FieldOffset(0)] public MOUSEINPUT    mi;
            [FieldOffset(0)] public HARDWAREINPUT hi;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT
        {
            public uint       type;
            public INPUT_UNION u;
        }

        private const uint INPUT_KEYBOARD        = 1;
        private const uint KEYEVENTF_KEYUP       = 0x0002;
        private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;

        public static class VK
        {
            public const ushort LBUTTON  = 0x01;
            public const ushort BACK     = 0x08;
            public const ushort TAB      = 0x09;
            public const ushort RETURN   = 0x0D;
            public const ushort SHIFT    = 0x10;
            public const ushort CONTROL  = 0x11;
            public const ushort MENU     = 0x12;
            public const ushort PAUSE    = 0x13;
            public const ushort CAPITAL  = 0x14;
            public const ushort ESCAPE   = 0x1B;
            public const ushort SPACE    = 0x20;
            public const ushort PRIOR    = 0x21;
            public const ushort NEXT     = 0x22;
            public const ushort END      = 0x23;
            public const ushort HOME     = 0x24;
            public const ushort LEFT     = 0x25;
            public const ushort UP       = 0x26;
            public const ushort RIGHT    = 0x27;
            public const ushort DOWN     = 0x28;
            public const ushort INSERT   = 0x2D;
            public const ushort DELETE   = 0x2E;
            public const ushort LWIN     = 0x5B;
            public const ushort RWIN     = 0x5C;
            public const ushort NUMPAD0  = 0x60;
            public const ushort F1       = 0x70;
            public const ushort F2       = 0x71;
            public const ushort F3       = 0x72;
            public const ushort F4       = 0x73;
            public const ushort F5       = 0x74;
            public const ushort F6       = 0x75;
            public const ushort F7       = 0x76;
            public const ushort F8       = 0x77;
            public const ushort F9       = 0x78;
            public const ushort F10      = 0x79;
            public const ushort F11      = 0x7A;
            public const ushort F12      = 0x7B;
            public const ushort F13      = 0x7C;
            public const ushort F14      = 0x7D;
            public const ushort F15      = 0x7E;
            public const ushort F16      = 0x7F;
            public const ushort F17      = 0x80;
            public const ushort F18      = 0x81;
            public const ushort F19      = 0x82;
            public const ushort F20      = 0x83;
            public const ushort F21      = 0x84;
            public const ushort F22      = 0x85;
            public const ushort F23      = 0x86;
            public const ushort F24      = 0x87;
            public const ushort LSHIFT   = 0xA0;
            public const ushort RSHIFT   = 0xA1;
            public const ushort LCONTROL = 0xA2;
            public const ushort RCONTROL = 0xA3;
            public const ushort LMENU    = 0xA4;
            public const ushort RMENU    = 0xA5;
            public const ushort OEM_1    = 0xBA;
            public const ushort OEM_PLUS = 0xBB;
            public const ushort OEM_COMMA= 0xBC;
            public const ushort OEM_MINUS= 0xBD;
            public const ushort OEM_PERIOD=0xBE;
            public const ushort OEM_2    = 0xBF;
            public const ushort OEM_3    = 0xC0; // ` ~
            public const ushort OEM_4    = 0xDB; // [ {
            public const ushort OEM_5    = 0xDC; // \ |
            public const ushort OEM_6    = 0xDD; // ] }
            public const ushort OEM_7    = 0xDE; // ' "
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(
            uint    nInputs,
            INPUT[] pInputs,
            int     cbSize);

        [DllImport("user32.dll")]
        private static extern IntPtr GetMessageExtraInfo();

        public static void SendHotkey(string hotkeyString)
        {
            if (string.IsNullOrWhiteSpace(hotkeyString)) return;

            var keys = ParseHotkey(hotkeyString);
            if (keys.Count == 0) return;

            var inputs = new List<INPUT>();

            foreach (var (vk, extended) in keys)
                inputs.Add(MakeKeyInput(vk, false, extended));

            for (int i = keys.Count - 1; i >= 0; i--)
                inputs.Add(MakeKeyInput(keys[i].vk, true, keys[i].extended));

            SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<INPUT>());
        }

        public static void SendKey(ushort vk, bool extended = false)
        {
            var inputs = new INPUT[]
            {
                MakeKeyInput(vk, false, extended),
                MakeKeyInput(vk, true,  extended)
            };
            SendInput(2, inputs, Marshal.SizeOf<INPUT>());
        }

        public static void SendKeyDown(ushort vk, bool extended = false)
        {
            var inputs = new INPUT[] { MakeKeyInput(vk, false, extended) };
            SendInput(1, inputs, Marshal.SizeOf<INPUT>());
        }

        public static void SendKeyUp(ushort vk, bool extended = false)
        {
            var inputs = new INPUT[] { MakeKeyInput(vk, true, extended) };
            SendInput(1, inputs, Marshal.SizeOf<INPUT>());
        }

        public static void TypeText(string text)
        {
            if (string.IsNullOrEmpty(text)) return;

            foreach (char c in text)
            {

                var inputs = new INPUT[]
                {
                    MakeCharInput(c, false),
                    MakeCharInput(c, true)
                };
                SendInput(2, inputs, Marshal.SizeOf<INPUT>());
                Thread.Sleep(5);
            }
        }

        private static INPUT MakeKeyInput(ushort vk, bool keyUp, bool extended)
        {
            uint flags = keyUp ? KEYEVENTF_KEYUP : 0u;
            if (extended) flags |= KEYEVENTF_EXTENDEDKEY;

            return new INPUT
            {
                type = INPUT_KEYBOARD,
                u    = new INPUT_UNION
                {
                    ki = new KEYBDINPUT
                    {
                        wVk         = vk,
                        wScan       = 0,
                        dwFlags     = flags,
                        time        = 0,
                        dwExtraInfo = GetMessageExtraInfo()
                    }
                }
            };
        }

        private const uint KEYEVENTF_UNICODE = 0x0004;
        private static INPUT MakeCharInput(char c, bool keyUp)
        {
            return new INPUT
            {
                type = INPUT_KEYBOARD,
                u    = new INPUT_UNION
                {
                    ki = new KEYBDINPUT
                    {
                        wVk         = 0,
                        wScan       = c,
                        dwFlags     = KEYEVENTF_UNICODE | (keyUp ? KEYEVENTF_KEYUP : 0u),
                        time        = 0,
                        dwExtraInfo = GetMessageExtraInfo()
                    }
                }
            };
        }

        private static List<(ushort vk, bool extended)> ParseHotkey(string hotkey)
        {
            var result = new List<(ushort, bool)>();
            string[] parts = hotkey.Split('+', StringSplitOptions.RemoveEmptyEntries);

            foreach (string part in parts)
            {
                string key = part.Trim().ToUpperInvariant();
                switch (key)
                {
                    case "CTRL":
                    case "CONTROL": result.Add((VK.LCONTROL, false)); break;
                    case "RCTRL":   result.Add((VK.RCONTROL, true));  break;
                    case "SHIFT":   result.Add((VK.LSHIFT,   false)); break;
                    case "RSHIFT":  result.Add((VK.RSHIFT,   false)); break;
                    case "ALT":     result.Add((VK.LMENU,    false)); break;
                    case "RALT":    result.Add((VK.RMENU,    true));  break;
                    case "WIN":     result.Add((VK.LWIN,     true));  break;
                    case "RWIN":    result.Add((VK.RWIN,     true));  break;
                    case "ENTER":   result.Add((VK.RETURN,   false)); break;
                    case "ESC":
                    case "ESCAPE":  result.Add((VK.ESCAPE,   false)); break;
                    case "TAB":     result.Add((VK.TAB,      false)); break;
                    case "SPACE":   result.Add((VK.SPACE,    false)); break;
                    case "BACK":
                    case "BACKSPACE": result.Add((VK.BACK,   false)); break;
                    case "DEL":
                    case "DELETE":  result.Add((VK.DELETE,   true));  break;
                    case "INS":
                    case "INSERT":  result.Add((VK.INSERT,   true));  break;
                    case "HOME":    result.Add((VK.HOME,     true));  break;
                    case "END":     result.Add((VK.END,      true));  break;
                    case "PGUP":    result.Add((VK.PRIOR,    true));  break;
                    case "PGDN":    result.Add((VK.NEXT,     true));  break;
                    case "UP":      result.Add((VK.UP,       true));  break;
                    case "DOWN":    result.Add((VK.DOWN,     true));  break;
                    case "LEFT":    result.Add((VK.LEFT,     true));  break;
                    case "RIGHT":   result.Add((VK.RIGHT,    true));  break;
                    case "F1":  result.Add((VK.F1,  false)); break;
                    case "F2":  result.Add((VK.F2,  false)); break;
                    case "F3":  result.Add((VK.F3,  false)); break;
                    case "F4":  result.Add((VK.F4,  false)); break;
                    case "F5":  result.Add((VK.F5,  false)); break;
                    case "F6":  result.Add((VK.F6,  false)); break;
                    case "F7":  result.Add((VK.F7,  false)); break;
                    case "F8":  result.Add((VK.F8,  false)); break;
                    case "F9":  result.Add((VK.F9,  false)); break;
                    case "F10": result.Add((VK.F10, false)); break;
                    case "F11": result.Add((VK.F11, false)); break;
                    case "F12": result.Add((VK.F12, false)); break;
                    case "F13": result.Add((VK.F13, false)); break;
                    case "F14": result.Add((VK.F14, false)); break;
                    case "F15": result.Add((VK.F15, false)); break;
                    case "F16": result.Add((VK.F16, false)); break;
                    case "F17": result.Add((VK.F17, false)); break;
                    case "F18": result.Add((VK.F18, false)); break;
                    case "F19": result.Add((VK.F19, false)); break;
                    case "F20": result.Add((VK.F20, false)); break;
                    case "F21": result.Add((VK.F21, false)); break;
                    case "F22": result.Add((VK.F22, false)); break;
                    case "F23": result.Add((VK.F23, false)); break;
                    case "F24": result.Add((VK.F24, false)); break;

                    // Các phím ký tự đặc biệt (OEM) - VK code KHÔNG trùng mã ASCII
                    // nên phải map thủ công, không thể dùng char.ToUpper() như chữ cái/số
                    case "'":
                    case "\"":  result.Add((VK.OEM_7, false));    break;
                    case ";":
                    case ":":   result.Add((VK.OEM_1, false));    break;
                    case "/":
                    case "?":   result.Add((VK.OEM_2, false));    break;
                    case "`":
                    case "~":   result.Add((VK.OEM_3, false));    break;
                    case "[":
                    case "{":   result.Add((VK.OEM_4, false));    break;
                    case "\\":
                    case "|":   result.Add((VK.OEM_5, false));    break;
                    case "]":
                    case "}":   result.Add((VK.OEM_6, false));    break;
                    case ",":
                    case "<":   result.Add((VK.OEM_COMMA, false)); break;
                    case ".":
                    case ">":   result.Add((VK.OEM_PERIOD, false)); break;
                    case "-":
                    case "_":   result.Add((VK.OEM_MINUS, false)); break;
                    case "=":   result.Add((VK.OEM_PLUS, false));  break;
                    default:

                        if (key.Length == 1)
                        {
                            ushort vkCode = (ushort)char.ToUpper(key[0]);
                            result.Add((vkCode, false));
                        }
                        break;
                }
            }

            return result;
        }
    }
}
