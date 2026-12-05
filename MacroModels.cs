using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace KeyboardStreamDeck.Models
{

    public class AppSettings
    {
        public int    Version              { get; set; } = 2;
        public string CurrentProfileId     { get; set; } = "default";
        public bool   AutoStartWithWindows { get; set; } = false;

        public int LongPressThresholdMs { get; set; } = 400;

        public bool IsDarkMode { get; set; } = false;
        public string ThemeId  { get; set; } = "Default";

        public List<string> RecentColors { get; set; } = new();

        // Đường dẫn tới Zadig.exe do người dùng chỉ định, dùng để mở nhanh từ Settings
        public string? ZadigPath { get; set; } = null;

        // Ngôn ngữ hiện tại của UI: "vi" hoặc "en" (mặc định "en")
        public string Language { get; set; } = "en";

        // Cấu hình thiết bị USB mục tiêu (mặc định bàn phím Logitech 0x046D : 0xC31C)
        public int TargetVid { get; set; } = 0x046D;
        public int TargetPid { get; set; } = 0xC31C;

        // Layout giao diện bàn phím đang chọn ("NavNumpad", "NumpadOnly", "StreamDeck3x5", "TKL87", "FullSize104")
        public string KeyboardLayout { get; set; } = "NavNumpad";

        // Tự động chuyển Profile theo ứng dụng đang mở
        public bool AutoSwitchProfile { get; set; } = false;

        // Tùy biến Mini Deck
        public double MiniDeckWidth { get; set; } = 420;
        public double MiniDeckHeight { get; set; } = 260;
        public bool MiniDeckRightToLeft { get; set; } = false;
        public bool MiniDeckVertical { get; set; } = false;
        public bool MiniDeckShowCount { get; set; } = true;
        public int MiniDeckKeySize { get; set; } = 68;
        public bool MiniDeckSimpleMode { get; set; } = false;
    }

    public class MacroProfile
    {
        public int    Version   { get; set; } = 2;
        public string ProfileId { get; set; } = Guid.NewGuid().ToString();
        public string Name      { get; set; } = "New Profile";

        public int CreatedOrder { get; set; } = 0;

        // Tên tiến trình ứng dụng liên kết (VD: "obs64", "photoshop", "chrome")
        public string? TargetProcessName { get; set; } = null;

        public Dictionary<int, KeyBinding> Bindings { get; set; } = new();

        // Page 1 (mặc định, tương thích ngược hoàn toàn với file cũ)
        public Dictionary<int, Models.KeyBindingV2> BindingsV2 { get; set; } = new();

        // Các trang mở rộng (Page 2 = ExtraPages[0], Page 3 = ExtraPages[1], ...)
        public List<Dictionary<int, Models.KeyBindingV2>> ExtraPages { get; set; } = new();

        // Thư mục con (Folders): folderId -> KeyFolder
        public Dictionary<string, KeyFolder> Folders { get; set; } = new();

        [JsonIgnore]
        public int CurrentPageIndex { get; set; } = 0;

        [JsonIgnore]
        public Stack<string> FolderStack { get; } = new();

        [JsonIgnore]
        public string? CurrentFolderId => FolderStack.Count > 0 ? FolderStack.Peek() : null;

        [JsonIgnore]
        public int TotalPages => 1 + (ExtraPages?.Count ?? 0);

        public Dictionary<int, Models.KeyBindingV2> GetActiveBindings()
        {
            if (CurrentFolderId != null && Folders != null && Folders.TryGetValue(CurrentFolderId, out var folder))
                return folder.Bindings;

            if (CurrentPageIndex <= 0 || ExtraPages == null || ExtraPages.Count == 0)
                return BindingsV2;

            int idx = CurrentPageIndex - 1;
            if (idx >= ExtraPages.Count)
            {
                CurrentPageIndex = 0;
                return BindingsV2;
            }
            return ExtraPages[idx];
        }
    }

    public class KeyFolder
    {
        public string FolderId { get; set; } = Guid.NewGuid().ToString("N");
        public string Name     { get; set; } = "Folder";
        public Dictionary<int, Models.KeyBindingV2> Bindings { get; set; } = new();
    }

    public class KeyBinding
    {
        public int HidId { get; set; }

        public string Label { get; set; } = string.Empty;

        public MacroSequence? ShortPressAction { get; set; }
        public MacroSequence? LongPressAction  { get; set; }

        public int? LongPressThresholdMsOverride { get; set; }
    }

    public class MacroSequence
    {
        public List<MacroStep> Steps { get; set; } = new();

        public static MacroSequence FromSingleStep(MacroStep step)
            => new MacroSequence { Steps = new List<MacroStep> { step } };
    }

    [JsonPolymorphic(TypeDiscriminatorPropertyName = "$actionType")]
    [JsonDerivedType(typeof(HotkeyStep),       "Hotkey")]
    [JsonDerivedType(typeof(AppLaunchStep),    "AppLaunch")]
    [JsonDerivedType(typeof(TypeTextStep),     "TypeText")]
    [JsonDerivedType(typeof(KeyPressStep),     "KeyPress")]
    [JsonDerivedType(typeof(PluginActionStep), "PluginAction")]
    [JsonDerivedType(typeof(OpenUrlStep),      "OpenUrl")]
    [JsonDerivedType(typeof(MediaKeyStep),     "MediaKey")]
    [JsonDerivedType(typeof(SwitchPageStep),   "SwitchPage")]
    [JsonDerivedType(typeof(SoundboardStep),   "Soundboard")]
    [JsonDerivedType(typeof(SwitchProfileStep),"SwitchProfile")]
    [JsonDerivedType(typeof(SystemActionStep), "SystemAction")]
    [JsonDerivedType(typeof(TimerStep),        "Timer")]
    [JsonDerivedType(typeof(ObsActionStep),    "ObsAction")]
    [JsonDerivedType(typeof(OpenFolderStep),   "OpenFolder")]
    public abstract class MacroStep
    {

        public int DelayMs { get; set; } = 50;
    }

    public class HotkeyStep : MacroStep
    {

        public string HotkeyString { get; set; } = string.Empty;
    }

    public class AppLaunchStep : MacroStep
    {
        public string Path      { get; set; } = string.Empty;
        public string Arguments { get; set; } = string.Empty;
    }

    public class TypeTextStep : MacroStep
    {
        public string Text { get; set; } = string.Empty;
    }

    public class KeyPressStep : MacroStep
    {

        public ushort VkCode { get; set; }

        public bool IsKeyDown { get; set; } = true;

        public string DisplayName { get; set; } = string.Empty;
    }

    public class PluginActionStep : MacroStep
    {

        public string PluginName { get; set; } = string.Empty;

        public Dictionary<string, string> Context { get; set; } = new();
    }

    public class OpenUrlStep : MacroStep
    {
        public string Url { get; set; } = string.Empty;
    }

    public class MediaKeyStep : MacroStep
    {
        // PlayPause, NextTrack, PrevTrack, Stop, VolUp, VolDown, VolMute
        public string MediaAction { get; set; } = "PlayPause";
    }

    public class SwitchPageStep : MacroStep
    {
        // Next, Prev, Specific
        public string Mode { get; set; } = "Next";
        public int TargetPage { get; set; } = 1;
    }

    public class SoundboardStep : MacroStep
    {
        public string FilePath { get; set; } = string.Empty;
        public int Volume { get; set; } = 80;
        public bool StopOthers { get; set; } = false;
    }

    public class SwitchProfileStep : MacroStep
    {
        public string ProfileId { get; set; } = string.Empty;
    }

    public class SystemActionStep : MacroStep
    {
        // LockScreen, Sleep, Screenshot, MuteMic, AlwaysOnTop, MinimizeWindow, MaximizeWindow, ClipboardSnippet
        public string Action { get; set; } = "MuteMic";
        public string Argument { get; set; } = string.Empty;
    }

    public class TimerStep : MacroStep
    {
        public int DurationSeconds { get; set; } = 60;
        public string Label { get; set; } = "Timer";
        public bool ShowFloatingTimer { get; set; } = true;
    }

    public class ObsActionStep : MacroStep
    {
        public string Host { get; set; } = "127.0.0.1";
        public int Port { get; set; } = 4455;
        public string Password { get; set; } = string.Empty;
        // ToggleStream, ToggleRecord, SwitchScene, MuteSource
        public string Action { get; set; } = "ToggleStream";
        public string TargetName { get; set; } = string.Empty;
    }

    public class OpenFolderStep : MacroStep
    {
        public string FolderId { get; set; } = string.Empty;
        public bool IsBack { get; set; } = false;
    }
}
