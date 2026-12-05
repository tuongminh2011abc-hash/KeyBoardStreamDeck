using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using KeyboardStreamDeck.Models;
using KeyboardStreamDeck.Plugins;

namespace KeyboardStreamDeck
{

    public class MacroExecutionEngine : IDisposable
    {

        public event EventHandler<string>? StepExecuted;
        public event EventHandler<string>? EngineError;

        public event EventHandler<string?>? ToggleStateChanged;
        public event EventHandler<(string Mode, int TargetPage)>? PageSwitchRequested;
        public event EventHandler<string>? ProfileSwitchRequested;
        public event EventHandler<(string FolderId, bool IsBack)>? FolderRequested;
        public event EventHandler<(string Title, string Subtitle, string Icon)>? HudNotificationRequested;
        public event EventHandler<(byte HidCode, bool IsActive)>? KeyToggleVisualChanged;
        public event EventHandler<(Guid TimerId, string Label, int TotalSeconds, bool ShowFloating)>? TimerStarted;
        public event EventHandler<(Guid TimerId, int RemainingSeconds)>? TimerTicked;
        public event EventHandler<(Guid TimerId, bool Cancelled)>? TimerFinished;

        public MacroLibraryManager? LibraryManager { get; set; }

        public PluginLoader? PluginLoader { get; set; }

        private readonly object _lock = new();

        private CancellationTokenSource? _activeCts;

        private readonly Dictionary<byte, (CancellationTokenSource Cts, string Label)> _toggleLoops = new();

        private CancellationTokenSource? _holdCts;
        private byte _holdKey = 0;

        private CancellationTokenSource? _timerCts = new();

        private bool _disposed;

        private void NotifyToggleStateChanged()
        {
            lock (_lock)
            {
                if (_toggleLoops.Count == 0)
                {
                    ToggleStateChanged?.Invoke(this, null);
                }
                else if (_toggleLoops.Count == 1)
                {
                    var first = _toggleLoops.Values.First();
                    ToggleStateChanged?.Invoke(this, first.Label);
                }
                else
                {
                    ToggleStateChanged?.Invoke(this, $"{_toggleLoops.Count} keys looping");
                }
            }
        }

        public void OnShortPress(byte hidCode, ShortPressConfig? config, string label)
        {
            if (config == null || config.Sequence == null || config.Sequence.Count == 0) return;

            switch (config.Mode)
            {
                case ShortPressMode.Once:
                    RunOnce(config.Sequence, label);
                    break;

                case ShortPressMode.Toggle:
                    HandleToggle(hidCode, config, label);
                    break;
            }
        }

        public void OnLongPressActivated(byte hidCode, LongPressConfig? config, string label)
        {
            if (config == null || config.Sequence == null || config.Sequence.Count == 0) return;

            switch (config.Mode)
            {
                case LongPressMode.Once:
                    RunOnce(config.Sequence, label);
                    break;

                case LongPressMode.Hold:
                    StartHold(hidCode, config, label);
                    break;
            }
        }

        public void OnLongPressReleased(byte hidCode)
        {
            lock (_lock)
            {
                if (_holdKey == hidCode && _holdCts != null)
                {
                    _holdCts.Cancel();
                    _holdCts.Dispose();
                    _holdCts = null;
                    _holdKey = 0;
                }
            }
        }

        public void CancelAll()
        {
            lock (_lock)
            {

                _activeCts?.Cancel();
                _activeCts?.Dispose();
                _activeCts = null;

                foreach (var pair in _toggleLoops)
                {
                    pair.Value.Cts.Cancel();
                    pair.Value.Cts.Dispose();
                    KeyToggleVisualChanged?.Invoke(this, (pair.Key, false));
                }
                _toggleLoops.Clear();

                _holdCts?.Cancel();
                _holdCts?.Dispose();
                _holdCts = null;
                _holdKey = 0;

                _timerCts?.Cancel();
                _timerCts?.Dispose();
                _timerCts = _disposed ? null : new CancellationTokenSource();
            }

            NotifyToggleStateChanged();
        }

        // ── Optimization: accept IReadOnlyList to avoid .ToList() copy on every press ──
        private void RunOnce(IReadOnlyList<MacroEntity> sequence, string label)
        {
            CancellationTokenSource cts;
            lock (_lock)
            {

                _activeCts?.Cancel();
                _activeCts?.Dispose();
                cts = new CancellationTokenSource();
                _activeCts = cts;
            }

            var token = cts.Token;
            _ = Task.Run(async () =>
            {
                try
                {
                    await ExecuteSequenceAsync(sequence, label, token);
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    EngineError?.Invoke(this, $"[{label}] Error: {ex.Message}");
                }
            }, token);
        }

        private void HandleToggle(byte hidCode, ShortPressConfig config, string label)
        {
            lock (_lock)
            {

                if (_toggleLoops.TryGetValue(hidCode, out var existing))
                {
                    existing.Cts.Cancel();
                    existing.Cts.Dispose();
                    _toggleLoops.Remove(hidCode);

                    NotifyToggleStateChanged();
                    KeyToggleVisualChanged?.Invoke(this, (hidCode, false));
                    StepExecuted?.Invoke(this, $"[{label}] Toggle STOP");
                    return;
                }

                var cts = new CancellationTokenSource();
                _toggleLoops[hidCode] = (cts, label);

                NotifyToggleStateChanged();
                KeyToggleVisualChanged?.Invoke(this, (hidCode, true));
                StepExecuted?.Invoke(this, $"[{label}] Toggle START");

                // ── Capture sequence reference once, avoid re-copying on every loop iteration ──
                var seq = config.Sequence ?? new List<MacroEntity>();
                int intervalMs = config.LoopIntervalMs;

                var token = cts.Token;
                _ = Task.Run(async () =>
                {
                    try
                    {
                        while (!token.IsCancellationRequested)
                        {
                            await ExecuteSequenceAsync(seq, label, token);
                            if (!token.IsCancellationRequested)
                                await Task.Delay(intervalMs, token);
                        }
                    }
                    catch (OperationCanceledException) { }
                    catch (Exception ex)
                    {
                        EngineError?.Invoke(this, $"[{label}] Toggle error: {ex.Message}");
                    }
                    finally
                    {

                        lock (_lock)
                        {
                            if (_toggleLoops.TryGetValue(hidCode, out var c) && c.Cts == cts)
                            {
                                _toggleLoops.Remove(hidCode);
                                KeyToggleVisualChanged?.Invoke(this, (hidCode, false));
                            }
                        }
                        NotifyToggleStateChanged();
                    }
                }, token);
            }
        }

        private void StartHold(byte hidCode, LongPressConfig config, string label)
        {
            CancellationTokenSource cts;
            lock (_lock)
            {

                _holdCts?.Cancel();
                _holdCts?.Dispose();

                cts = new CancellationTokenSource();
                _holdCts = cts;
                _holdKey = hidCode;
            }

            StepExecuted?.Invoke(this, $"[{label}] Hold STARTED");

            // ── Capture sequence reference once ──
            var seq = config.Sequence ?? new List<MacroEntity>();
            int intervalMs = config.LoopIntervalMs;

            var token = cts.Token;
            _ = Task.Run(async () =>
            {
                try
                {
                    while (!token.IsCancellationRequested)
                    {
                        await ExecuteSequenceAsync(seq, label, token);
                        if (!token.IsCancellationRequested)
                            await Task.Delay(intervalMs, token);
                    }
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    EngineError?.Invoke(this, $"[{label}] Hold error: {ex.Message}");
                }
                finally
                {
                    StepExecuted?.Invoke(this, $"[{label}] Hold STOPPED");
                }
            }, token);
        }

        // ── Accept IReadOnlyList to avoid unnecessary .ToList() copies throughout ──
        private async Task ExecuteSequenceAsync(
            IReadOnlyList<MacroEntity> sequence,
            string contextLabel,
            CancellationToken token)
        {
            for (int i = 0; i < sequence.Count; i++)
            {
                token.ThrowIfCancellationRequested();

                var entity = sequence[i];

                if (!entity.IsActive) continue;

                await ExecuteEntityAsync(entity, contextLabel, token);

                bool isLast = (i == sequence.Count - 1);
                if (!isLast && entity.DelayAfterMs > 0)
                    await Task.Delay(entity.DelayAfterMs, token);
            }
        }

        private async Task ExecuteEntityAsync(
            MacroEntity entity,
            string contextLabel,
            CancellationToken token)
        {
            switch (entity)
            {
                case MacroLeaf leaf:
                    await ExecuteLeafAsync(leaf, contextLabel, token);
                    break;

                case MacroGroup group:
                    await ExecuteGroupAsync(group, contextLabel, token);
                    break;

                case MacroLibraryRef libRef:
                    await ExecuteLibraryRefAsync(libRef, contextLabel, token);
                    break;
            }
        }

        private async Task ExecuteLibraryRefAsync(
            MacroLibraryRef libRef,
            string contextLabel,
            CancellationToken token)
        {
            var macro = LibraryManager?.FindMacroById(libRef.RecordedMacroId);
            if (macro == null)
            {
                EngineError?.Invoke(this,
                    $"[{contextLabel}] Library macro not found: {libRef.CachedName} (Id={libRef.RecordedMacroId})");
                return;
            }

            if (macro.Steps == null)
            {
                EngineError?.Invoke(this,
                    $"[{contextLabel}] Library macro has no steps: {libRef.CachedName} (Id={libRef.RecordedMacroId})");
                return;
            }

            // ── Use the list directly instead of copying every invocation ──
            var steps = macro.Steps;
            int totalRuns = 1 + libRef.RepeatCount;

            for (int run = 0; run < totalRuns; run++)
            {
                token.ThrowIfCancellationRequested();

                foreach (var step in steps)
                {
                    token.ThrowIfCancellationRequested();
                    ExecuteStep(step, $"{contextLabel} → {macro.Name}");

                    if (step.DelayMs > 0)
                        await Task.Delay(step.DelayMs, token);
                }

                bool isLastRun = (run == totalRuns - 1);
                if (!isLastRun && libRef.RepeatDelayMs > 0)
                    await Task.Delay(libRef.RepeatDelayMs, token);
            }
        }

        private async Task ExecuteLeafAsync(
            MacroLeaf leaf,
            string contextLabel,
            CancellationToken token)
        {
            int totalRuns = 1 + leaf.RepeatCount;

            for (int i = 0; i < totalRuns; i++)
            {
                token.ThrowIfCancellationRequested();

                ExecuteStep(leaf.Step, contextLabel);

                bool isLastRun = (i == totalRuns - 1);
                if (!isLastRun && leaf.RepeatDelayMs > 0)
                    await Task.Delay(leaf.RepeatDelayMs, token);
            }
        }

        private async Task ExecuteGroupAsync(
            MacroGroup group,
            string contextLabel,
            CancellationToken token)
        {
            int totalRuns = 1 + group.RepeatCount;
            string groupLabel = $"{contextLabel}/{group.Label}";

            // ── Use Children directly instead of .ToList() copy each iteration ──
            var children = group.Children ?? new List<MacroEntity>();

            for (int i = 0; i < totalRuns; i++)
            {
                token.ThrowIfCancellationRequested();

                await ExecuteSequenceAsync(children, groupLabel, token);

                bool isLastRun = (i == totalRuns - 1);
                if (!isLastRun && group.RepeatDelayMs > 0)
                    await Task.Delay(group.RepeatDelayMs, token);
            }
        }

        private void ExecuteStep(MacroStep step, string contextLabel)
        {
            try
            {
                switch (step)
                {
                    case HotkeyStep h:
                        SendInputHelper.SendHotkey(h.HotkeyString);
                        StepExecuted?.Invoke(this,
                            $"[{contextLabel}] Hotkey: {h.HotkeyString}");
                        break;

                    case AppLaunchStep a:
                        System.Diagnostics.Process.Start(
                            new System.Diagnostics.ProcessStartInfo
                            {
                                FileName = a.Path,
                                Arguments = a.Arguments ?? string.Empty,
                                UseShellExecute = true
                            });
                        StepExecuted?.Invoke(this,
                            $"[{contextLabel}] Launch: {a.Path}");
                        break;

                    case TypeTextStep t:
                        SendInputHelper.TypeText(t.Text);
                        StepExecuted?.Invoke(this,
                            $"[{contextLabel}] TypeText: \"{t.Text}\"");
                        break;

                    case KeyPressStep k:
                        if (k.IsKeyDown)
                            SendInputHelper.SendKeyDown(k.VkCode);
                        else
                            SendInputHelper.SendKeyUp(k.VkCode);
                        StepExecuted?.Invoke(this,
                            $"[{contextLabel}] {k.DisplayName} {(k.IsKeyDown ? "↓" : "↑")}");
                        break;

                    case PluginActionStep p:
                        var plugin = PluginLoader?.GetPlugin(p.PluginName);
                        if (plugin == null)
                        {
                            EngineError?.Invoke(this,
                                $"[{contextLabel}] Could not find plugin: \"{p.PluginName}\" " +
                                "(the .dll file might have been removed from the plugins/ directory)");
                            break;
                        }

                        plugin.Execute(p.Context);
                        StepExecuted?.Invoke(this,
                            $"[{contextLabel}] Plugin: {plugin.Name}");
                        break;

                    case OpenUrlStep u:
                        if (!string.IsNullOrWhiteSpace(u.Url))
                        {
                            string target = u.Url.Trim();
                            if (!target.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                                !target.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                            {
                                target = "https://" + target;
                            }
                            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                            {
                                FileName = target,
                                UseShellExecute = true
                            });
                            StepExecuted?.Invoke(this, $"[{contextLabel}] Open URL: {target}");
                        }
                        break;

                    case MediaKeyStep m:
                        ushort mediaVk = m.MediaAction switch
                        {
                            "NextTrack" => 0xB0,
                            "PrevTrack" => 0xB1,
                            "Stop"      => 0xB2,
                            "VolMute"   => 0xAD,
                            "VolDown"   => 0xAE,
                            "VolUp"     => 0xAF,
                            _           => 0xB3, // PlayPause
                        };
                        SendInputHelper.SendKeyDown(mediaVk);
                        SendInputHelper.SendKeyUp(mediaVk);
                        StepExecuted?.Invoke(this, $"[{contextLabel}] Media: {m.MediaAction}");
                        break;

                    case SwitchPageStep sp:
                        PageSwitchRequested?.Invoke(this, (sp.Mode, sp.TargetPage));
                        StepExecuted?.Invoke(this, $"[{contextLabel}] Switch Page: {sp.Mode}");
                        break;

                    case SoundboardStep sb:
                        AudioSoundboardService.Play(sb.FilePath, sb.Volume, sb.StopOthers);
                        StepExecuted?.Invoke(this, $"[{contextLabel}] Soundboard: {System.IO.Path.GetFileName(sb.FilePath)}");
                        break;

                    case SwitchProfileStep spr:
                        ProfileSwitchRequested?.Invoke(this, spr.ProfileId);
                        StepExecuted?.Invoke(this, $"[{contextLabel}] Switch Profile: {spr.ProfileId}");
                        break;

                    case SystemActionStep sys:
                    {
                        string msg = SystemActionService.Execute(sys.Action, sys.Argument);
                        HudNotificationRequested?.Invoke(this, (sys.Action, msg, "⚙"));
                        StepExecuted?.Invoke(this, $"[{contextLabel}] System: {msg}");
                        break;
                    }

                    case TimerStep tm:
                    {
                        CancellationToken timerToken;
                        lock (_lock)
                        {
                            if (_disposed || _timerCts == null) break;
                            timerToken = _timerCts.Token;
                        }
                        int sec = Math.Max(1, tm.DurationSeconds);
                        string timerLabel = string.IsNullOrWhiteSpace(tm.Label) ? "Timer" : tm.Label;
                        Guid timerId = Guid.NewGuid();
                        HudNotificationRequested?.Invoke(this, ($"⏱ {timerLabel}", $"Started ({sec}s)", "⏱"));
                        StepExecuted?.Invoke(this, $"[{contextLabel}] Timer started: {timerLabel} ({sec}s)");
                        TimerStarted?.Invoke(this, (timerId, timerLabel, sec, tm.ShowFloatingTimer));
                        _ = Task.Run(async () =>
                        {
                            try
                            {
                                for (int remaining = sec - 1; remaining >= 0; remaining--)
                                {
                                    await Task.Delay(1000, timerToken);
                                    if (timerToken.IsCancellationRequested)
                                    {
                                        TimerFinished?.Invoke(this, (timerId, true));
                                        return;
                                    }
                                    TimerTicked?.Invoke(this, (timerId, remaining));
                                }
                                TimerFinished?.Invoke(this, (timerId, false));
                                HudNotificationRequested?.Invoke(this, ($"⏰ {timerLabel}", "Time's up!", "⏰"));
                                StepExecuted?.Invoke(this, $"[{contextLabel}] Timer finished: {timerLabel}");
                            }
                            catch (OperationCanceledException)
                            {
                                TimerFinished?.Invoke(this, (timerId, true));
                            }
                        }, timerToken);
                        break;
                    }

                    case ObsActionStep obs:
                        _ = Task.Run(async () =>
                        {
                            try
                            {
                                string res = await ObsWebSocketService.ExecuteAsync(
                                    obs.Host, obs.Port, obs.Password, obs.Action, obs.TargetName);
                                HudNotificationRequested?.Invoke(this, ("OBS Studio", res, "🎥"));
                                StepExecuted?.Invoke(this, $"[{contextLabel}] OBS: {res}");
                            }
                            catch (Exception ex)
                            {
                                EngineError?.Invoke(this, $"[{contextLabel}] OBS error: {ex.Message}");
                            }
                        });
                        break;

                    case OpenFolderStep fld:
                        FolderRequested?.Invoke(this, (fld.FolderId, fld.IsBack));
                        StepExecuted?.Invoke(this, $"[{contextLabel}] {(fld.IsBack ? "Folder Back" : $"Open Folder: {fld.FolderId}")}");
                        break;

                    default:
                        EngineError?.Invoke(this,
                            $"[{contextLabel}] Unsupported step: {step.GetType().Name}");
                        break;
                }
            }
            catch (Exception ex)
            {
                EngineError?.Invoke(this,
                    $"[{contextLabel}] Execution error: {ex.Message}");
            }
        }

        public bool IsToggleActive(byte hidCode)
        {
            lock (_lock)
                return _toggleLoops.ContainsKey(hidCode);
        }

        public bool HasAnyToggleActive()
        {
            lock (_lock)
                return _toggleLoops.Count > 0;
        }

        // ── IDisposable: cancel all running macros and release CTS resources ──
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            CancelAll();
            GC.SuppressFinalize(this);
        }
    }
}
