using System.Collections.Generic;
using System.Text.Json.Serialization;
using KeyboardStreamDeck.Models;

namespace KeyboardStreamDeck.Models
{

    public enum ShortPressMode
    {
        Once,
        Toggle
    }

    public enum LongPressMode
    {
        Once,
        Hold
    }

    public class ShortPressConfig
    {
        public ShortPressMode Mode { get; set; } = ShortPressMode.Once;

        public int LoopIntervalMs { get; set; } = 100;

        public List<MacroEntity> Sequence { get; set; } = new();
    }

    public class LongPressConfig
    {
        public LongPressMode Mode { get; set; } = LongPressMode.Once;

        public int ThresholdMs { get; set; } = 400;

        public int LoopIntervalMs { get; set; } = 100;

        public List<MacroEntity> Sequence { get; set; } = new();
    }

    public class KeyBindingV2
    {
        public byte HidId { get; set; }
        public string Label { get; set; } = string.Empty;
        public string? KeyColor { get; set; }
        public string? BorderColor { get; set; }
        public string? IconPath { get; set; }
        public string? ToggleActiveLabel { get; set; }
        public string? ToggleActiveKeyColor { get; set; }
        public string? ToggleActiveBorderColor { get; set; }
        public string? ToggleActiveIconPath { get; set; }
        public bool IsActive { get; set; } = true;
        public int PressCount { get; set; } = 0;

        public ShortPressConfig ShortPress { get; set; } = new();
        public LongPressConfig? LongPress { get; set; } = null;
    }

    [JsonPolymorphic(TypeDiscriminatorPropertyName = "$entityType")]
    [JsonDerivedType(typeof(MacroLeaf),        "$leaf")]
    [JsonDerivedType(typeof(MacroGroup),       "$group")]
    [JsonDerivedType(typeof(MacroLibraryRef),  "$libRef")]
    public abstract class MacroEntity
    {
        public string EntityId { get; set; } = System.Guid.NewGuid().ToString("N");
        public string Name { get; set; } = string.Empty;
        public bool IsEnabled { get; set; } = true;

        public bool IsActive { get; set; } = true;
        public int DelayAfterMs { get; set; } = 0;
    }

    public class MacroLeaf : MacroEntity
    {
        public MacroStep Step { get; set; } = new HotkeyStep();
        public int RepeatCount { get; set; } = 0;
        public int RepeatDelayMs { get; set; } = 0;
        public bool IsCollapsed { get; set; } = false;
    }

    public class MacroGroup : MacroEntity
    {
        public string Label { get; set; } = string.Empty;
        public List<MacroEntity> Children { get; set; } = new();
        public bool IsExpanded { get; set; } = true;
        public bool IsCollapsed { get; set; } = false;
        public int RepeatCount { get; set; } = 0;
        public int RepeatDelayMs { get; set; } = 0;
    }

    public class MacroLibraryRef : MacroEntity
    {
        public string RecordedMacroId { get; set; } = string.Empty;
        public string CachedName { get; set; } = string.Empty;
        public int RepeatCount { get; set; } = 0;
        public int RepeatDelayMs { get; set; } = 0;
    }

    public class SingleMacroItem : MacroEntity
    {
        public List<KeyPressStep> Steps { get; set; } = new();
        public int RepeatCount { get; set; } = 1;
    }
}
