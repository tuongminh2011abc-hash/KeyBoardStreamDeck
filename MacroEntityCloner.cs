using System.Collections.Generic;
using System.Linq;
using KeyboardStreamDeck.Models;

namespace KeyboardStreamDeck
{
    /// <summary>
    /// Cung cấp hàm deep-clone cho các thực thể MacroStep và MacroEntity.
    /// </summary>
    public static class MacroEntityCloner
    {
        public static MacroStep CloneStep(MacroStep step) => step switch
        {
            HotkeyStep h => new HotkeyStep { HotkeyString = h.HotkeyString, DelayMs = h.DelayMs },
            AppLaunchStep a => new AppLaunchStep { Path = a.Path, Arguments = a.Arguments, DelayMs = a.DelayMs },
            TypeTextStep t => new TypeTextStep { Text = t.Text, DelayMs = t.DelayMs },
            KeyPressStep k => new KeyPressStep { VkCode = k.VkCode, IsKeyDown = k.IsKeyDown, DisplayName = k.DisplayName, DelayMs = k.DelayMs },
            PluginActionStep p => new PluginActionStep { PluginName = p.PluginName, Context = new Dictionary<string, string>(p.Context), DelayMs = p.DelayMs },
            OpenUrlStep u => new OpenUrlStep { Url = u.Url, DelayMs = u.DelayMs },
            MediaKeyStep m => new MediaKeyStep { MediaAction = m.MediaAction, DelayMs = m.DelayMs },
            SwitchPageStep sp => new SwitchPageStep { Mode = sp.Mode, TargetPage = sp.TargetPage, DelayMs = sp.DelayMs },
            SoundboardStep sb => new SoundboardStep { FilePath = sb.FilePath, Volume = sb.Volume, StopOthers = sb.StopOthers, DelayMs = sb.DelayMs },
            SwitchProfileStep spr => new SwitchProfileStep { ProfileId = spr.ProfileId, DelayMs = spr.DelayMs },
            SystemActionStep sys => new SystemActionStep { Action = sys.Action, Argument = sys.Argument, DelayMs = sys.DelayMs },
            TimerStep tm => new TimerStep { DurationSeconds = tm.DurationSeconds, Label = tm.Label, ShowFloatingTimer = tm.ShowFloatingTimer, DelayMs = tm.DelayMs },
            ObsActionStep obs => new ObsActionStep { Host = obs.Host, Port = obs.Port, Password = obs.Password, Action = obs.Action, TargetName = obs.TargetName, DelayMs = obs.DelayMs },
            OpenFolderStep fld => new OpenFolderStep { FolderId = fld.FolderId, IsBack = fld.IsBack, DelayMs = fld.DelayMs },
            _ => step
        };

        public static MacroEntity CloneEntity(MacroEntity entity) => entity switch
        {
            MacroLeaf l => new MacroLeaf
            {
                IsActive = l.IsActive,
                DelayAfterMs = l.DelayAfterMs,
                RepeatCount = l.RepeatCount,
                RepeatDelayMs = l.RepeatDelayMs,
                IsCollapsed = l.IsCollapsed,
                Step = CloneStep(l.Step)
            },
            MacroGroup g => new MacroGroup
            {
                IsActive = g.IsActive,
                DelayAfterMs = g.DelayAfterMs,
                Label = g.Label,
                IsCollapsed = g.IsCollapsed,
                RepeatCount = g.RepeatCount,
                RepeatDelayMs = g.RepeatDelayMs,
                Children = g.Children.Select(CloneEntity).ToList()
            },
            MacroLibraryRef r => new MacroLibraryRef
            {
                IsActive = r.IsActive,
                DelayAfterMs = r.DelayAfterMs,
                RecordedMacroId = r.RecordedMacroId,
                CachedName = r.CachedName,
                RepeatCount = r.RepeatCount,
                RepeatDelayMs = r.RepeatDelayMs
            },
            _ => entity
        };
    }
}
