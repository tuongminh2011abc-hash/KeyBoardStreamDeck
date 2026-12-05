using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KeyboardStreamDeck.Models
{

    [JsonPolymorphic(TypeDiscriminatorPropertyName = "$itemType")]
    [JsonDerivedType(typeof(RecordedMacro), "Macro")]
    [JsonDerivedType(typeof(RecordedMacroFolder), "Folder")]
    public abstract class MacroLibraryItem
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string Name { get; set; } = "New Item";
    }

    public class RecordedMacro : MacroLibraryItem
    {
        public List<KeyPressStep> Steps { get; set; } = new();
    }

    public class RecordedMacroFolder : MacroLibraryItem
    {
        public bool IsCollapsed { get; set; } = false;
        public List<MacroLibraryItem> Children { get; set; } = new();
    }

    public class MacroLibraryManager
    {
        private static readonly string LibraryPath =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "macro_library.json");

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        public List<MacroLibraryItem> RootItems { get; private set; } = new();

        public void Load()
        {
            try
            {
                if (File.Exists(LibraryPath))
                {
                    string json = File.ReadAllText(LibraryPath);
                    var items = JsonSerializer.Deserialize<List<MacroLibraryItem>>(json, JsonOptions);
                    if (items != null)
                    {
                        RootItems = items;
                        return;
                    }
                }
            }
            catch {  }

            RootItems = new List<MacroLibraryItem>();
        }

        public void Save()
        {
            string json = JsonSerializer.Serialize(RootItems, JsonOptions);
            File.WriteAllText(LibraryPath, json);
        }

        public RecordedMacro? FindMacroById(string id)
            => FindMacroRecursive(RootItems, id);

        private static RecordedMacro? FindMacroRecursive(List<MacroLibraryItem> items, string id)
        {
            foreach (var item in items)
            {
                if (item is RecordedMacro m && m.Id == id) return m;
                if (item is RecordedMacroFolder f)
                {
                    var found = FindMacroRecursive(f.Children, id);
                    if (found != null) return found;
                }
            }
            return null;
        }

        public bool RemoveItemById(string id)
            => RemoveRecursive(RootItems, id);

        private static bool RemoveRecursive(List<MacroLibraryItem> items, string id)
        {
            var target = items.FirstOrDefault(i => i.Id == id);
            if (target != null)
            {
                items.Remove(target);
                return true;
            }
            foreach (var item in items)
            {
                if (item is RecordedMacroFolder f && RemoveRecursive(f.Children, id))
                    return true;
            }
            return false;
        }
    }
}
