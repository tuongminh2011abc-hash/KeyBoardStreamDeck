using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using KeyboardStreamDeck.Models;

namespace KeyboardStreamDeck
{

    public class ProfileManager
    {
        private static readonly string BaseDir =
            AppDomain.CurrentDomain.BaseDirectory;

        private static readonly string SettingsPath =
            Path.Combine(BaseDir, "settings.json");

        private static readonly string ProfilesDir =
            Path.Combine(BaseDir, "profiles");

        private static readonly string OldConfigPath =
            Path.Combine(BaseDir, "config.json");

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        public AppSettings Settings { get; private set; } = new();

        private MacroProfile? _activeProfile;

        private Dictionary<string, string> _processCache = new(StringComparer.OrdinalIgnoreCase);

        private static readonly HashSet<string> _ensuredDirectories = new(StringComparer.OrdinalIgnoreCase);

        public MacroProfile Initialize()
        {
            Directory.CreateDirectory(ProfilesDir);

            Settings = LoadSettings();

            if (File.Exists(OldConfigPath) && !HasAnyProfile())
            {
                var migrated = ConfigMigrationEngine.MigrateOldConfig(OldConfigPath, ProfilesDir);
                if (migrated != null)
                {
                    Settings.CurrentProfileId = migrated.ProfileId;
                    SaveSettings();

                    string bakPath = OldConfigPath + ".bak";
                    try
                    {
                        if (File.Exists(bakPath)) File.Delete(bakPath);
                        File.Move(OldConfigPath, bakPath);
                    }
                    catch {  }
                }
            }

            if (!HasAnyProfile())
            {
                var defaultProfile = ConfigMigrationEngine.CreateDefaultProfile();
                SaveProfile(defaultProfile);
                Settings.CurrentProfileId = defaultProfile.ProfileId;
                SaveSettings();
            }

            _activeProfile = LoadProfile(Settings.CurrentProfileId) ?? LoadFirstAvailableProfile();
            if (_activeProfile == null)
            {
                var defaultProfile = ConfigMigrationEngine.CreateDefaultProfile();
                SaveProfile(defaultProfile);
                Settings.CurrentProfileId = defaultProfile.ProfileId;
                SaveSettings();
                _activeProfile = defaultProfile;
            }
            RebuildProcessCache();
            return _activeProfile!;
        }

        private void RebuildProcessCache()
        {
            _processCache.Clear();
            foreach (var (id, name) in ListProfiles())
            {
                try
                {
                    var profile = LoadProfile(id);
                    if (profile != null && !string.IsNullOrWhiteSpace(profile.TargetProcessName))
                        _processCache[profile.TargetProcessName] = id;
                }
                catch { /* skip corrupted profiles */ }
            }
        }

        private AppSettings LoadSettings()
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    string json = File.ReadAllText(SettingsPath);
                    var s = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                    if (s != null)
                    {
                        s.RecentColors ??= new List<string>();
                        return s;
                    }
                }
            }
            catch {  }

            return new AppSettings();
        }

        public void SaveSettings()
        {
            string json = JsonSerializer.Serialize(Settings, JsonOptions);
            AtomicWriteAllText(SettingsPath, json);
        }

        private static void EnsureDirectoryExists(string dir)
        {
            lock (_ensuredDirectories)
            {
                if (_ensuredDirectories.Add(dir))
                {
                    Directory.CreateDirectory(dir);
                }
            }
        }

        private static void AtomicWriteAllText(string filePath, string content)
        {
            string dir = Path.GetDirectoryName(filePath) ?? AppDomain.CurrentDomain.BaseDirectory;
            EnsureDirectoryExists(dir);
            string tempFile = Path.Combine(dir, $"{Path.GetFileName(filePath)}.{Guid.NewGuid():N}.tmp");
            try
            {
                File.WriteAllText(tempFile, content);
                File.Move(tempFile, filePath, overwrite: true);
            }
            finally
            {
                if (File.Exists(tempFile))
                {
                    try { File.Delete(tempFile); } catch { }
                }
            }
        }

        private string ProfilePath(string profileId) =>
            Path.Combine(ProfilesDir, $"{profileId}.json");

        public bool HasAnyProfile()
        {
            if (!Directory.Exists(ProfilesDir)) return false;
            return Directory.GetFiles(ProfilesDir, "*.json").Length > 0;
        }

        private static MacroProfile? DeserializeProfileJson(string json)
        {
            // Normalize legacy $entityType discriminators from older profile files
            if (json.Contains("\"$entityType\"", StringComparison.Ordinal))
            {
                json = json
                    .Replace("\"$entityType\": \"Macro\"", "\"$entityType\": \"$leaf\"", StringComparison.Ordinal)
                    .Replace("\"$entityType\":\"Macro\"", "\"$entityType\":\"$leaf\"", StringComparison.Ordinal)
                    .Replace("\"$entityType\": \"Group\"", "\"$entityType\": \"$group\"", StringComparison.Ordinal)
                    .Replace("\"$entityType\":\"Group\"", "\"$entityType\":\"$group\"", StringComparison.Ordinal)
                    .Replace("\"$entityType\": \"LibraryRef\"", "\"$entityType\": \"$libRef\"", StringComparison.Ordinal)
                    .Replace("\"$entityType\":\"LibraryRef\"", "\"$entityType\":\"$libRef\"", StringComparison.Ordinal);
            }
            return JsonSerializer.Deserialize<MacroProfile>(json, JsonOptions);
        }

        public MacroProfile? LoadProfile(string profileId)
        {
            try
            {
                string path = ProfilePath(profileId);
                if (!File.Exists(path)) return null;

                string json = File.ReadAllText(path);
                return DeserializeProfileJson(json);
            }
            catch
            {
                return null;
            }
        }

        public string? FindProfileIdByTargetProcess(string processName)
        {
            if (string.IsNullOrWhiteSpace(processName)) return null;
            return _processCache.TryGetValue(processName, out var profileId) ? profileId : null;
        }

        private MacroProfile? LoadFirstAvailableProfile()
        {
            var files = Directory.GetFiles(ProfilesDir, "*.json").OrderBy(f => f).ToArray();
            foreach (var file in files)
            {
                try
                {
                    string json = File.ReadAllText(file);
                    var p = DeserializeProfileJson(json);
                    if (p != null) return p;
                }
                catch {  }
            }
            return null;
        }

        private bool IsProcessCacheUpToDate(MacroProfile profile)
        {
            string? target = string.IsNullOrWhiteSpace(profile.TargetProcessName)
                ? null
                : profile.TargetProcessName;

            bool foundMatchingEntry = false;
            foreach (var kvp in _processCache)
            {
                if (kvp.Value == profile.ProfileId)
                {
                    if (target != null && string.Equals(kvp.Key, target, StringComparison.OrdinalIgnoreCase))
                    {
                        foundMatchingEntry = true;
                    }
                    else
                    {
                        return false;
                    }
                }
            }

            if (target != null && !foundMatchingEntry)
                return false;

            return true;
        }

        public void SaveProfile(MacroProfile profile)
        {
            string json = JsonSerializer.Serialize(profile, JsonOptions);
            AtomicWriteAllText(ProfilePath(profile.ProfileId), json);
            if (!IsProcessCacheUpToDate(profile))
                RebuildProcessCache();
        }

        public bool DeleteProfile(string profileId)
        {
            var all = ListProfiles();
            if (all.Count <= 1) return false;

            string path = ProfilePath(profileId);
            if (File.Exists(path)) File.Delete(path);

            if (Settings.CurrentProfileId == profileId || _activeProfile?.ProfileId == profileId)
            {
                bool switched = false;
                var remaining = ListProfiles();
                foreach (var item in remaining)
                {
                    if (SwitchProfile(item.Id) != null)
                    {
                        switched = true;
                        break;
                    }
                }

                if (!switched)
                {
                    var fallback = ConfigMigrationEngine.CreateDefaultProfile();
                    SaveProfile(fallback);
                    _activeProfile = fallback;
                    Settings.CurrentProfileId = fallback.ProfileId;
                    SaveSettings();
                }
            }

            RebuildProcessCache();
            return true;
        }

        public MacroProfile CreateNewProfile(string name)
        {
            var newProfile = new MacroProfile
            {
                ProfileId    = Guid.NewGuid().ToString(),
                Name         = string.IsNullOrWhiteSpace(name) ? "New Profile" : name.Trim(),
                CreatedOrder = ListProfiles().Count
            };

            SaveProfile(newProfile);

            _activeProfile = newProfile;
            Settings.CurrentProfileId = newProfile.ProfileId;
            SaveSettings();

            return newProfile;
        }

        public void RenameProfile(string profileId, string newName)
        {
            var profile = LoadProfile(profileId);
            if (profile == null) return;

            profile.Name = string.IsNullOrWhiteSpace(newName) ? profile.Name : newName.Trim();
            SaveProfile(profile);

            if (_activeProfile?.ProfileId == profileId)
                _activeProfile.Name = profile.Name;
        }

        public List<(string Id, string Name)> ListProfiles()
        {
            var result = new List<(string, string)>();
            if (!Directory.Exists(ProfilesDir)) return result;

            foreach (var file in Directory.GetFiles(ProfilesDir, "*.json"))
            {
                try
                {
                    using var stream = File.OpenRead(file);
                    using var doc = JsonDocument.Parse(stream);
                    var root = doc.RootElement;
                    if (root.ValueKind != JsonValueKind.Object) continue;

                    string? id = null;
                    string? name = null;

                    if (root.TryGetProperty("ProfileId", out var idProp) && idProp.ValueKind == JsonValueKind.String)
                        id = idProp.GetString();
                    if (root.TryGetProperty("Name", out var nameProp) && nameProp.ValueKind == JsonValueKind.String)
                        name = nameProp.GetString();

                    if (id == null || name == null)
                    {
                        foreach (var prop in root.EnumerateObject())
                        {
                            if (id == null && prop.Name.Equals("ProfileId", StringComparison.OrdinalIgnoreCase) && prop.Value.ValueKind == JsonValueKind.String)
                                id = prop.Value.GetString();
                            else if (name == null && prop.Name.Equals("Name", StringComparison.OrdinalIgnoreCase) && prop.Value.ValueKind == JsonValueKind.String)
                                name = prop.Value.GetString();
                            if (id != null && name != null) break;
                        }
                    }

                    if (!string.IsNullOrEmpty(id))
                        result.Add((id, name ?? "New Profile"));
                }
                catch {  }
            }

            return result.OrderBy(x => x.Item2).ToList();
        }

        public MacroProfile? SwitchProfile(string profileId)
        {
            var profile = LoadProfile(profileId);
            if (profile == null)
                return null;

            _activeProfile = profile;
            Settings.CurrentProfileId = profileId;
            SaveSettings();
            return profile;
        }

        public MacroProfile GetActiveProfile()
        {
            if (_activeProfile == null)
                _activeProfile = Initialize();
            return _activeProfile;
        }

        public MacroProfile ReloadActiveProfile()
        {
            _activeProfile = LoadProfile(Settings.CurrentProfileId)
                              ?? throw new InvalidOperationException("Current profile no longer exists");
            return _activeProfile;
        }
    }

    public static class ConfigMigrationEngine
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        private class OldMacroConfig
        {
            public Dictionary<int, OldMacroAction> KeyMappings { get; set; } = new();
        }

        private class OldMacroAction
        {
            public string Type  { get; set; } = "None";
            public string Data  { get; set; } = string.Empty;
            public string Label { get; set; } = string.Empty;
        }

        public static MacroProfile? MigrateOldConfig(string oldConfigPath, string profilesDir)
        {
            try
            {
                string json = File.ReadAllText(oldConfigPath);
                var old = JsonSerializer.Deserialize<OldMacroConfig>(json, JsonOptions);
                if (old == null) return null;

                var profile = new MacroProfile
                {
                    ProfileId    = "default",
                    Name         = "Default (migrated)",
                    CreatedOrder = 0
                };

                foreach (var (hidId, action) in old.KeyMappings)
                {
                    if (action.Type == "None" || string.IsNullOrEmpty(action.Type)) continue;

                    MacroStep? step = action.Type switch
                    {
                        "Hotkey"    => new HotkeyStep    { HotkeyString = action.Data },
                        "AppLaunch" => new AppLaunchStep { Path = action.Data },
                        "TypeText"  => new TypeTextStep  { Text = action.Data },
                        _           => null
                    };

                    if (step == null) continue;

                    profile.Bindings[hidId] = new KeyBinding
                    {
                        HidId            = hidId,
                        Label            = action.Label,
                        ShortPressAction = MacroSequence.FromSingleStep(step),
                        LongPressAction  = null
                    };
                }

                Directory.CreateDirectory(profilesDir);
                string outPath = Path.Combine(profilesDir, $"{profile.ProfileId}.json");
                File.WriteAllText(outPath, JsonSerializer.Serialize(profile, JsonOptions));

                return profile;
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(
                    $"Could not migrate old config.json:\n{ex.Message}\n\n" +
                    "A new default profile will be created. The old config.json file remains untouched.",
                    "Migration Error", System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning);
                return null;
            }
        }

        public static MacroProfile CreateDefaultProfile()
        {
            var profile = new MacroProfile
            {
                ProfileId    = "default",
                Name         = "Default",
                CreatedOrder = 0
            };

            void Add(int hid, string label, MacroStep step) =>
                profile.Bindings[hid] = new KeyBinding
                {
                    HidId = hid,
                    Label = label,
                    ShortPressAction = MacroSequence.FromSingleStep(step)
                };

            Add(0x59, "Notepad",    new AppLaunchStep { Path = "notepad.exe" });
            Add(0x5A, "Calculator", new AppLaunchStep { Path = "calc.exe" });
            Add(0x5B, "Explorer",   new AppLaunchStep { Path = "explorer.exe" });
            Add(0x5C, "Copy",       new HotkeyStep { HotkeyString = "Ctrl+C" });
            Add(0x5D, "Paste",      new HotkeyStep { HotkeyString = "Ctrl+V" });
            Add(0x5E, "Undo",       new HotkeyStep { HotkeyString = "Ctrl+Z" });
            Add(0x5F, "Desktop",    new HotkeyStep { HotkeyString = "Win+D" });
            Add(0x60, "Task Mgr",   new HotkeyStep { HotkeyString = "Ctrl+Shift+Esc" });
            Add(0x61, "Screenshot", new HotkeyStep { HotkeyString = "Win+Shift+S" });
            Add(0x62, "Lock",       new HotkeyStep { HotkeyString = "Win+L" });

            return profile;
        }
    }
}
