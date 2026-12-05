using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KeyboardStreamDeck
{

    public enum ActionType
    {
        None,
        Hotkey,
        AppLaunch,
        TypeText,
    }

    public class MacroAction
    {
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public ActionType Type       { get; set; } = ActionType.None;

        public string     Data       { get; set; } = string.Empty;

        public string     Label      { get; set; } = string.Empty;
    }

    public class MacroConfig
    {

        public Dictionary<int, MacroAction> KeyMappings { get; set; } = new();

        private static readonly string ConfigPath = Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory,
            "config.json");

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented         = true,
            Converters            = { new JsonStringEnumConverter() },
            PropertyNameCaseInsensitive = true
        };

        public static MacroConfig Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    string json = File.ReadAllText(ConfigPath);
                    var cfg = JsonSerializer.Deserialize<MacroConfig>(json, JsonOptions);
                    if (cfg != null) return cfg;
                }
            }
            catch {  }

            return CreateDefault();
        }

        public void Save()
        {
            try
            {
                string json = JsonSerializer.Serialize(this, JsonOptions);
                File.WriteAllText(ConfigPath, json);
            }
            catch (Exception ex)
            {
                System.Windows.Forms.MessageBox.Show(
                    $"Cannot save config:\n{ex.Message}",
                    "Error", System.Windows.Forms.MessageBoxButtons.OK,
                    System.Windows.Forms.MessageBoxIcon.Warning);
            }
        }

        public MacroAction? GetAction(byte hidCode)
        {
            if (KeyMappings.TryGetValue(hidCode, out MacroAction? action))
                return action;
            return null;
        }

        public void SetAction(byte hidCode, MacroAction action)
        {
            KeyMappings[hidCode] = action;
        }

        public void ClearAction(byte hidCode)
        {
            KeyMappings.Remove(hidCode);
        }

        private static MacroConfig CreateDefault()
        {
            var cfg = new MacroConfig();

            cfg.KeyMappings[0x59] = new MacroAction
            {
                Type  = ActionType.AppLaunch,
                Data  = "notepad.exe",
                Label = "Notepad"
            };

            cfg.KeyMappings[0x5A] = new MacroAction
            {
                Type  = ActionType.AppLaunch,
                Data  = "calc.exe",
                Label = "Calculator"
            };

            cfg.KeyMappings[0x5B] = new MacroAction
            {
                Type  = ActionType.AppLaunch,
                Data  = "explorer.exe",
                Label = "Explorer"
            };

            cfg.KeyMappings[0x5C] = new MacroAction
            {
                Type  = ActionType.Hotkey,
                Data  = "Ctrl+C",
                Label = "Copy"
            };

            cfg.KeyMappings[0x5D] = new MacroAction
            {
                Type  = ActionType.Hotkey,
                Data  = "Ctrl+V",
                Label = "Paste"
            };

            cfg.KeyMappings[0x5E] = new MacroAction
            {
                Type  = ActionType.Hotkey,
                Data  = "Ctrl+Z",
                Label = "Undo"
            };

            cfg.KeyMappings[0x5F] = new MacroAction
            {
                Type  = ActionType.Hotkey,
                Data  = "Win+D",
                Label = "Desktop"
            };

            cfg.KeyMappings[0x60] = new MacroAction
            {
                Type  = ActionType.Hotkey,
                Data  = "Ctrl+Shift+Esc",
                Label = "Task Mgr"
            };

            cfg.KeyMappings[0x61] = new MacroAction
            {
                Type  = ActionType.Hotkey,
                Data  = "Win+Shift+S",
                Label = "Screenshot"
            };

            cfg.KeyMappings[0x62] = new MacroAction
            {
                Type  = ActionType.Hotkey,
                Data  = "Win+L",
                Label = "Lock"
            };

            cfg.Save();
            return cfg;
        }
    }

    public class MacroEngine
    {
        private MacroConfig _config;

        public event EventHandler<string>? MacroExecuted;

        public MacroEngine(MacroConfig config)
        {
            _config = config;
        }

        public void ReloadConfig()
        {
            _config = MacroConfig.Load();
        }

        public void Execute(byte hidCode)
        {
            MacroAction? action = _config.GetAction(hidCode);

            if (action == null || action.Type == ActionType.None)
            {
                MacroExecuted?.Invoke(this, $"[SKIP] HID=0x{hidCode:X2} — no macro assigned");
                return;
            }

            string keyName = HidKeyMap.GetName(hidCode);
            string label   = string.IsNullOrEmpty(action.Label) ? action.Data : action.Label;

            try
            {
                switch (action.Type)
                {
                    case ActionType.Hotkey:
                        SendInputHelper.SendHotkey(action.Data);
                        MacroExecuted?.Invoke(this,
                            $"[HOTKEY] {keyName} → {label} ({action.Data})");
                        break;

                    case ActionType.AppLaunch:
                        Process.Start(new ProcessStartInfo
                        {
                            FileName        = action.Data,
                            UseShellExecute = true
                        });
                        MacroExecuted?.Invoke(this,
                            $"[LAUNCH] {keyName} → {label}");
                        break;

                    case ActionType.TypeText:
                        SendInputHelper.TypeText(action.Data);
                        MacroExecuted?.Invoke(this,
                            $"[TEXT] {keyName} → \"{action.Data}\"");
                        break;
                }
            }
            catch (Exception ex)
            {
                MacroExecuted?.Invoke(this,
                    $"[ERROR] {keyName}: {ex.Message}");
            }
        }

        public MacroConfig Config => _config;
    }
}
