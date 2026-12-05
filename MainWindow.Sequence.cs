using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using KeyboardStreamDeck.Models;

using Button = System.Windows.Controls.Button;
using Color = System.Windows.Media.Color;

namespace KeyboardStreamDeck
{
    public partial class MainWindow : Window
    {
        private void RenderSequence(
            List<MacroEntity> sequence,
            StackPanel panel,
            bool isShortPress)
        {

            CaptureUndoSnapshot();

            panel.Children.Clear();

            // Chỉ giữ lại entity nào thực sự nằm trong sequence này (top-level)
            _selectedEntities.RemoveWhere(e => !sequence.Contains(e));

            if (sequence.Count > 0)
                panel.Children.Add(MakeBulkActionBar(sequence, panel, isShortPress));

            for (int i = 0; i < sequence.Count; i++)
            {
                var entity = sequence[i];
                int idx = i;
                UIElement card = entity switch
                {
                    MacroLeaf leaf => RenderLeafBlock(leaf, idx, sequence, panel, isShortPress),
                    MacroGroup group => RenderGroupBlock(group, idx, sequence, panel, isShortPress),
                    MacroLibraryRef libRef => RenderLibraryRefBlock(libRef, idx, sequence, panel, isShortPress),
                    _ => new Border()
                };
                panel.Children.Add(WrapWithSelectionCheckbox(entity, card, sequence, panel, isShortPress));
            }

            panel.AllowDrop = true;
            panel.DragOver += (s, e) =>
            {
                if (!e.Data.GetDataPresent(DragFormat)) { e.Effects = DragDropEffects.None; return; }
                e.Effects = DragDropEffects.Move;
                e.Handled = true;
            };
            panel.Drop += (s, e) =>
            {
                if (!e.Data.GetDataPresent(DragFormat)) return;
                if (e.Data.GetData(DragFormat) is not DragPayload payload) return;
                e.Handled = true;

                if (payload.Entity is MacroGroup draggedGroup
                    && IsSequenceInsideGroup(draggedGroup, sequence))
                {

                    AppendLog(L.T("seq.warn.groupself"));
                    return;
                }

                int oldIndex = payload.SourceSequence.IndexOf(payload.Entity);
                if (oldIndex < 0) return;

                payload.SourceSequence.RemoveAt(oldIndex);
                sequence.Add(payload.Entity);
                RenderConfigPanel();
            };
        }

        private const string DragFormat = "KeyboardStreamDeck.MacroEntityDrag";

        private sealed class DragPayload
        {
            public readonly MacroEntity Entity;
            public readonly List<MacroEntity> SourceSequence;
            public DragPayload(MacroEntity entity, List<MacroEntity> sourceSequence)
            {
                Entity = entity;
                SourceSequence = sourceSequence;
            }
        }

        private static bool IsDescendantEntity(MacroGroup group, MacroEntity candidate)
        {
            if (ReferenceEquals(group, candidate)) return true;
            foreach (var child in group.Children)
            {
                if (ReferenceEquals(child, candidate)) return true;
                if (child is MacroGroup childGroup && IsDescendantEntity(childGroup, candidate))
                    return true;
            }
            return false;
        }

        private static bool IsSequenceInsideGroup(MacroGroup group, List<MacroEntity> targetSequence)
        {
            if (ReferenceEquals(group.Children, targetSequence)) return true;
            foreach (var child in group.Children)
                if (child is MacroGroup childGroup && IsSequenceInsideGroup(childGroup, targetSequence))
                    return true;
            return false;
        }

        private void UpdateDropIndicator(Border wrapper, bool dropAfter)
        {
            var accent = (SolidColorBrush)FindResource("AccentBlue");
            wrapper.BorderBrush = accent;
            wrapper.BorderThickness = dropAfter
                ? new Thickness(0, 0, 0, 3)
                : new Thickness(0, 3, 0, 0);
        }

        private static void ClearDropIndicator(Border wrapper)
        {
            wrapper.BorderThickness = new Thickness(0);
        }

        private UIElement WrapWithSelectionCheckbox(
            MacroEntity entity, UIElement card,
            List<MacroEntity> sequence, StackPanel panel, bool isShortPress)
        {

            var wrapper = new Border
            {
                BorderThickness = new Thickness(0),
                Margin = new Thickness(0),
                AllowDrop = true
            };

            var dock = new DockPanel();

            var grip = new TextBlock
            {
                Text = "⣿",
                FontSize = 14,
                Foreground = (SolidColorBrush)FindResource("TextHint"),
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 10, 4, 0),
                Cursor = System.Windows.Input.Cursors.SizeAll,
                ToolTip = L.T("seq.drag.tooltip")
            };
            DockPanel.SetDock(grip, Dock.Left);
            dock.Children.Add(grip);

            var chk = new CheckBox
            {
                IsChecked = _selectedEntities.Contains(entity),
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 10, 6, 0)
            };
            // Không gọi RenderSequence (phá toàn bộ visual tree) — chỉ update data và refresh BulkBar
            chk.Checked += (s, e) =>
            {
                _selectedEntities.Add(entity);
                RefreshBulkActionBar(sequence, panel, isShortPress);
            };
            chk.Unchecked += (s, e) =>
            {
                _selectedEntities.Remove(entity);
                RefreshBulkActionBar(sequence, panel, isShortPress);
            };
            DockPanel.SetDock(chk, Dock.Left);
            dock.Children.Add(chk);

            dock.Children.Add(card);
            wrapper.Child = dock;

            Point? dragStart = null;
            grip.PreviewMouseLeftButtonDown += (s, e) => dragStart = e.GetPosition(null);
            grip.PreviewMouseMove += (s, e) =>
            {
                if (dragStart == null || e.LeftButton != MouseButtonState.Pressed) return;
                Point cur = e.GetPosition(null);
                if (Math.Abs(cur.X - dragStart.Value.X) < SystemParameters.MinimumHorizontalDragDistance
                    && Math.Abs(cur.Y - dragStart.Value.Y) < SystemParameters.MinimumVerticalDragDistance)
                    return;

                dragStart = null;
                var payload = new DragPayload(entity, sequence);
                var data = new DataObject(DragFormat, payload);
                DragDrop.DoDragDrop(grip, data, DragDropEffects.Move);
            };

            wrapper.DragOver += (s, e) =>
            {
                if (!e.Data.GetDataPresent(DragFormat)) { e.Effects = DragDropEffects.None; e.Handled = true; return; }
                bool dropAfter = e.GetPosition(wrapper).Y > wrapper.ActualHeight / 2;
                UpdateDropIndicator(wrapper, dropAfter);
                e.Effects = DragDropEffects.Move;
                e.Handled = true;
            };
            wrapper.DragLeave += (s, e) => ClearDropIndicator(wrapper);
            wrapper.Drop += (s, e) =>
            {
                ClearDropIndicator(wrapper);
                e.Handled = true;
                if (!e.Data.GetDataPresent(DragFormat)) return;
                if (e.Data.GetData(DragFormat) is not DragPayload payload) return;

                if (ReferenceEquals(payload.Entity, entity)) return;

                if (payload.Entity is MacroGroup draggedGroup && IsDescendantEntity(draggedGroup, entity))
                {
                    AppendLog(L.T("seq.warn.groupself"));
                    return;
                }

                int oldIndex = payload.SourceSequence.IndexOf(payload.Entity);
                if (oldIndex < 0) return;
                payload.SourceSequence.RemoveAt(oldIndex);

                int targetIndex = sequence.IndexOf(entity);
                if (targetIndex < 0) targetIndex = sequence.Count;
                bool dropAfter = e.GetPosition(wrapper).Y > wrapper.ActualHeight / 2;
                int insertAt = Math.Clamp(dropAfter ? targetIndex + 1 : targetIndex, 0, sequence.Count);

                sequence.Insert(insertAt, payload.Entity);

                RenderConfigPanel();
            };

            return wrapper;
        }

        // Chỉ replace BulkActionBar (phần tử đầu) — không rebuild toàn bộ sequence
        private void RefreshBulkActionBar(List<MacroEntity> sequence, StackPanel panel, bool isShortPress)
        {
            if (panel.Children.Count == 0) return;
            var newBar = MakeBulkActionBar(sequence, panel, isShortPress);
            // BulkBar luôn là phần tử đầu tiên nếu sequence.Count > 0
            // WPF không cho gán trực tiếp vào Children[i] khi phần tử cũ vẫn đang gắn vào visual tree
            // -> phải RemoveAt rồi Insert
            if (panel.Children[0] is Border)
            {
                panel.Children.RemoveAt(0);
                panel.Children.Insert(0, newBar);
            }
            else
            {
                panel.Children.Insert(0, newBar);
            }
        }

        private UIElement MakeBulkActionBar(
            List<MacroEntity> sequence, StackPanel panel, bool isShortPress)
        {
            int selectedCount = sequence.Count(e => _selectedEntities.Contains(e));

            var bar = new Border
            {
                Background = selectedCount > 0
                    ? (SolidColorBrush)FindResource("AccentBlueBg")
                    : (SolidColorBrush)FindResource("BgHover"),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(0, 0, 0, 8)
            };

            var wrap = new WrapPanel { Orientation = Orientation.Horizontal };

            bool allSelected = selectedCount == sequence.Count && sequence.Count > 0;
            var btnSelectAll = new Button
            {
                Content = L.T(allSelected ? "bulk.deselectall" : "bulk.selectall"),
                Style = (Style)FindResource("ToolbarButtonStyle"),
                Margin = new Thickness(0, 0, 8, 4)
            };
            btnSelectAll.Click += (s, e) =>
            {
                if (allSelected)
                    foreach (var ent in sequence) _selectedEntities.Remove(ent);
                else
                    foreach (var ent in sequence) _selectedEntities.Add(ent);
                // Refresh toàn bộ để sync checkbox state trên tất cả card
                RenderSequence(sequence, panel, isShortPress);
            };
            wrap.Children.Add(btnSelectAll);

            if (selectedCount >= 1)
            {
                var lblCount = new TextBlock
                {
                    Text = L.F("bulk.selected", selectedCount),
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = (SolidColorBrush)FindResource("TextPrimary"),
                    Margin = new Thickness(0, 0, 12, 4)
                };
                wrap.Children.Add(lblCount);

                var lblDelay = new TextBlock
                {
                    Text = L.T("bulk.delayafter"),
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = (SolidColorBrush)FindResource("TextHint"),
                    Margin = new Thickness(0, 0, 6, 4)
                };
                wrap.Children.Add(lblDelay);

                var txtBulkDelay = new TextBox { Width = 70, Margin = new Thickness(0, 0, 6, 4) };
                wrap.Children.Add(txtBulkDelay);

                var btnApplyDelay = new Button
                {
                    Content = L.T("bulk.apply"),
                    Style = (Style)FindResource("AccentButtonStyle"),
                    Margin = new Thickness(0, 0, 8, 4)
                };
                btnApplyDelay.Click += (s, e) =>
                {
                    if (!int.TryParse(txtBulkDelay.Text, out int ms) || ms < 0)
                    {
                        System.Windows.MessageBox.Show(
                            L.T("bulk.invalidvalue"),
                            L.T("bulk.invalidvalue.title"), MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    foreach (var ent in sequence)
                        if (_selectedEntities.Contains(ent))
                            ent.DelayAfterMs = ms;

                    AppendLog(L.F("log.setdelay", ms, selectedCount));
                    RenderSequence(sequence, panel, isShortPress);
                };
                wrap.Children.Add(btnApplyDelay);

                var btnBulkEnable = new Button
                {
                    Content = L.T("bulk.enable"),
                    Style = (Style)FindResource("ToolbarButtonStyle"),
                    Margin = new Thickness(0, 0, 6, 4)
                };
                btnBulkEnable.Click += (s, e) =>
                {
                    foreach (var ent in sequence)
                        if (_selectedEntities.Contains(ent)) ent.IsActive = true;
                    RenderSequence(sequence, panel, isShortPress);
                };
                wrap.Children.Add(btnBulkEnable);

                var btnBulkDisable = new Button
                {
                    Content = L.T("bulk.disable"),
                    Style = (Style)FindResource("ToolbarButtonStyle"),
                    Margin = new Thickness(0, 0, 6, 4)
                };
                btnBulkDisable.Click += (s, e) =>
                {
                    foreach (var ent in sequence)
                        if (_selectedEntities.Contains(ent)) ent.IsActive = false;
                    RenderSequence(sequence, panel, isShortPress);
                };
                wrap.Children.Add(btnBulkDisable);

                var btnBulkDelete = new Button
                {
                    Content = L.F("bulk.delete", selectedCount),
                    Style = (Style)FindResource("DangerButtonStyle"),
                    Margin = new Thickness(0, 0, 0, 4)
                };
                btnBulkDelete.Click += (s, e) =>
                {
                    var confirm = System.Windows.MessageBox.Show(
                        L.F("bulk.delete.confirm", selectedCount),
                        L.T("bulk.delete.confirmtitle"), MessageBoxButton.YesNo, MessageBoxImage.Warning);
                    if (confirm != MessageBoxResult.Yes) return;

                    sequence.RemoveAll(ent => _selectedEntities.Contains(ent));
                    _selectedEntities.Clear();
                    RenderSequence(sequence, panel, isShortPress);
                };
                wrap.Children.Add(btnBulkDelete);
            }

            bar.Child = wrap;
            return bar;
        }

        private UIElement RenderLibraryRefBlock(
            MacroLibraryRef libRef,
            int idx,
            List<MacroEntity> sequence,
            StackPanel panel,
            bool isShortPress)
        {
            var macro = _macroLibrary.FindMacroById(libRef.RecordedMacroId);
            bool isBroken = macro == null;
            string displayName = macro?.Name ?? libRef.CachedName;

            var card = new Border
            {
                Background = (SolidColorBrush)FindResource(isBroken ? "BgHover" : "BgBase"),
                BorderBrush = (SolidColorBrush)FindResource(isBroken ? "AccentRed" : "BorderLight"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Margin = new Thickness(0, 0, 0, 6),
                Padding = new Thickness(10, 8, 10, 8)
            };

            var root = new StackPanel();
            var dock = new DockPanel();

            var icon = new TextBlock
            {
                Text = isBroken ? "⚠" : "🔗",
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(icon, Dock.Left);
            dock.Children.Add(icon);

            var btnDelete = MakeIconButton("✕", "AccentRed");
            btnDelete.Click += (s, e) =>
            {
                sequence.RemoveAt(idx);
                RenderSequence(sequence, panel, isShortPress);
            };
            DockPanel.SetDock(btnDelete, Dock.Right);
            dock.Children.Add(btnDelete);

            var btnCopy = MakeIconButton("⧉", "TextSecondary");
            btnCopy.Click += (s, e) =>
            {
                _clipboard = CloneEntity(libRef);
                AppendLog(L.T("log.copylibref"));
            };
            DockPanel.SetDock(btnCopy, Dock.Right);
            dock.Children.Add(btnCopy);

            var chkActive = new CheckBox
            {
                IsChecked = libRef.IsActive,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            };
            chkActive.Checked += (s, e) => libRef.IsActive = true;
            chkActive.Unchecked += (s, e) => libRef.IsActive = false;
            DockPanel.SetDock(chkActive, Dock.Left);
            dock.Children.Add(chkActive);

            string repeatInfo = libRef.RepeatCount > 0
                ? $" ×{libRef.RepeatCount} ~{libRef.RepeatDelayMs}ms" : "";
            var nameText = new TextBlock
            {
                Text = isBroken
                    ? L.F("libref.broken", displayName)
                    : L.F("libref.fromlibrary", displayName, repeatInfo),
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = isBroken
                    ? (SolidColorBrush)FindResource("AccentRed")
                    : (SolidColorBrush)FindResource("TextPrimary"),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            dock.Children.Add(nameText);

            root.Children.Add(dock);

            var detailPanel = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };

            detailPanel.Children.Add(MakeFieldLabel(L.T("libref.repeatcount")));
            var txtRepeat = new TextBox
            {
                Text = libRef.RepeatCount.ToString(),
                Margin = new Thickness(0, 4, 0, 8)
            };

            var repeatDelayPanel = new StackPanel
            {
                Visibility = libRef.RepeatCount > 0 ? Visibility.Visible : Visibility.Collapsed
            };
            repeatDelayPanel.Children.Add(MakeFieldLabel(L.T("libref.repeatdelay")));
            var txtRepeatDelay = new TextBox
            {
                Text = libRef.RepeatDelayMs.ToString(),
                Margin = new Thickness(0, 4, 0, 8)
            };
            txtRepeatDelay.TextChanged += (s, e) =>
            {
                if (int.TryParse(txtRepeatDelay.Text, out int v)) libRef.RepeatDelayMs = v;
            };
            repeatDelayPanel.Children.Add(txtRepeatDelay);

            txtRepeat.TextChanged += (s, e) =>
            {
                if (int.TryParse(txtRepeat.Text, out int v) && v >= 0)
                {
                    libRef.RepeatCount = v;
                    repeatDelayPanel.Visibility = v > 0 ? Visibility.Visible : Visibility.Collapsed;
                    nameText.Text = isBroken
                        ? L.F("libref.broken", displayName)
                        : L.F("libref.fromlibrary", displayName, v > 0 ? $" ×{v} ~{libRef.RepeatDelayMs}ms" : "");
                }
            };
            detailPanel.Children.Add(txtRepeat);
            detailPanel.Children.Add(repeatDelayPanel);

            detailPanel.Children.Add(MakeFieldLabel(L.T("libref.delayafter")));
            var txtDelay = new TextBox
            {
                Text = libRef.DelayAfterMs.ToString(),
                Margin = new Thickness(0, 4, 0, 0)
            };
            txtDelay.TextChanged += (s, e) =>
            {
                if (int.TryParse(txtDelay.Text, out int v)) libRef.DelayAfterMs = v;
            };
            detailPanel.Children.Add(txtDelay);

            root.Children.Add(detailPanel);
            card.Child = root;
            return card;
        }

        private UIElement RenderLeafBlock(
            MacroLeaf leaf,
            int idx,
            List<MacroEntity> sequence,
            StackPanel panel,
            bool isShortPress)
        {
            var card = new Border
            {
                Background = (SolidColorBrush)FindResource("BgBase"),
                BorderBrush = (SolidColorBrush)FindResource("BorderLight"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Margin = new Thickness(0, 0, 0, 6),
                Padding = new Thickness(10, 8, 10, 8)
            };

            var root = new StackPanel();

            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 0) };

            var btnDel = MakeIconButton("✕", "AccentRed");
            btnDel.Click += (s, e) =>
            {
                sequence.RemoveAt(idx);
                RenderSequence(sequence, panel, isShortPress);
            };
            DockPanel.SetDock(btnDel, Dock.Right);

            var btnCopy = MakeIconButton("⧉", "TextSecondary");
            btnCopy.Click += (s, e) =>
            {

                _clipboard = CloneEntity(leaf);
                AppendLog(L.T("log.copymacro"));
            };
            DockPanel.SetDock(btnCopy, Dock.Right);

            bool isCollapsed = leaf.IsCollapsed;
            var btnCollapse = MakeIconButton(isCollapsed ? "▶" : "▼", "TextSecondary");

            var summaryText = new TextBlock
            {
                FontSize = 11,
                Foreground = (SolidColorBrush)FindResource("TextSecondary"),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Visibility = isCollapsed ? Visibility.Visible : Visibility.Collapsed
            };
            UpdateLeafSummary(summaryText, leaf);

            var detailPanel = new StackPanel
            {
                Visibility = isCollapsed ? Visibility.Collapsed : Visibility.Visible,
                Margin = new Thickness(0, 8, 0, 0)
            };

            btnCollapse.Click += (s, e) =>
            {
                leaf.IsCollapsed = !leaf.IsCollapsed;
                detailPanel.Visibility = leaf.IsCollapsed
                    ? Visibility.Collapsed : Visibility.Visible;
                btnCollapse.Content = leaf.IsCollapsed ? "▶" : "▼";

                summaryText.Visibility = leaf.IsCollapsed
                    ? Visibility.Visible : Visibility.Collapsed;
            };
            DockPanel.SetDock(btnCollapse, Dock.Left);

            var chkActive = new CheckBox
            {
                IsChecked = leaf.IsActive,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(4, 0, 6, 0)
            };
            chkActive.Checked += (s, e) => leaf.IsActive = true;
            chkActive.Unchecked += (s, e) => leaf.IsActive = false;
            DockPanel.SetDock(chkActive, Dock.Left);

            header.Children.Add(btnCollapse);
            header.Children.Add(chkActive);
            header.Children.Add(btnDel);
            header.Children.Add(btnCopy);
            header.Children.Add(summaryText);
            root.Children.Add(header);

            if (leaf.Step is KeyPressStep kp)
            {
                detailPanel.Children.Add(MakeFieldLabel(L.F("leaf.key.label", kp.DisplayName)));

                var cmbDirection = new ComboBox
                {
                    Margin = new Thickness(0, 4, 0, 8),
                    ItemsSource = new[] { L.T("leaf.key.down"), L.T("leaf.key.up") },
                    SelectedIndex = kp.IsKeyDown ? 0 : 1
                };
                cmbDirection.SelectionChanged += (s, e) =>
                {
                    kp.IsKeyDown = cmbDirection.SelectedIndex == 0;
                    UpdateLeafSummary(summaryText, leaf);
                };
                detailPanel.Children.Add(cmbDirection);

                detailPanel.Children.Add(MakeFieldLabel(L.T("leaf.delayafterstep")));
                var txtKpDelay = new TextBox
                {
                    Text = leaf.DelayAfterMs.ToString(),
                    Margin = new Thickness(0, 4, 0, 0)
                };
                txtKpDelay.TextChanged += (s, e) =>
                {
                    if (int.TryParse(txtKpDelay.Text, out int v)) leaf.DelayAfterMs = v;
                    UpdateLeafSummary(summaryText, leaf);
                };
                detailPanel.Children.Add(txtKpDelay);

                root.Children.Add(detailPanel);
                card.Child = root;
                return card;
            }

            detailPanel.Children.Add(MakeFieldLabel(L.T("leaf.actiontype")));
            var cmbType = new ComboBox
            {
                Margin = new Thickness(0, 4, 0, 8),
                ItemsSource = new[]
                {
                    L.T("leaf.type.hotkey"),
                    L.T("leaf.type.applaunch"),
                    L.T("leaf.type.typetext"),
                    L.T("leaf.type.plugin"),
                    L.T("leaf.type.openurl"),
                    L.T("leaf.type.mediakey"),
                    L.T("leaf.type.switchpage"),
                    L.T("leaf.type.soundboard"),
                    L.T("leaf.type.switchprofile"),
                    L.T("leaf.type.systemaction"),
                    L.T("leaf.type.timer"),
                    L.T("leaf.type.obs"),
                    L.T("leaf.type.openfolder"),
                },
                SelectedIndex = leaf.Step switch
                {
                    HotkeyStep => 0,
                    AppLaunchStep => 1,
                    TypeTextStep => 2,
                    PluginActionStep => 3,
                    OpenUrlStep => 4,
                    MediaKeyStep => 5,
                    SwitchPageStep => 6,
                    SoundboardStep => 7,
                    SwitchProfileStep => 8,
                    SystemActionStep => 9,
                    TimerStep => 10,
                    ObsActionStep => 11,
                    OpenFolderStep => 12,
                    _ => 0
                }
            };

            var dataPanel = new StackPanel();
            RenderStepDataPanel(dataPanel, leaf, cmbType.SelectedIndex, summaryText);

            cmbType.SelectionChanged += (s, e) =>
            {
                leaf.Step = cmbType.SelectedIndex switch
                {
                    0 => new HotkeyStep(),
                    1 => new AppLaunchStep(),
                    2 => new TypeTextStep(),
                    3 => new PluginActionStep(),
                    4 => new OpenUrlStep(),
                    5 => new MediaKeyStep(),
                    6 => new SwitchPageStep(),
                    7 => new SoundboardStep(),
                    8 => new SwitchProfileStep(),
                    9 => new SystemActionStep(),
                    10 => new TimerStep(),
                    11 => new ObsActionStep(),
                    12 => new OpenFolderStep(),
                    _ => new HotkeyStep()
                };
                RenderStepDataPanel(dataPanel, leaf, cmbType.SelectedIndex, summaryText);
                UpdateLeafSummary(summaryText, leaf);
            };
            detailPanel.Children.Add(cmbType);
            detailPanel.Children.Add(dataPanel);

            detailPanel.Children.Add(MakeFieldLabel(L.T("leaf.repeatcount")));
            var txtRepeat = new TextBox
            {
                Text = leaf.RepeatCount.ToString(),
                Margin = new Thickness(0, 4, 0, 8)
            };

            var repeatDelayPanel = new StackPanel
            {
                Visibility = leaf.RepeatCount > 0 ? Visibility.Visible : Visibility.Collapsed
            };
            repeatDelayPanel.Children.Add(MakeFieldLabel(L.T("leaf.repeatdelay")));
            var txtRepeatDelay = new TextBox
            {
                Text = leaf.RepeatDelayMs.ToString(),
                Margin = new Thickness(0, 4, 0, 8)
            };
            txtRepeatDelay.TextChanged += (s, e) =>
            {
                if (int.TryParse(txtRepeatDelay.Text, out int v)) leaf.RepeatDelayMs = v;
                UpdateLeafSummary(summaryText, leaf);
            };
            repeatDelayPanel.Children.Add(txtRepeatDelay);

            txtRepeat.TextChanged += (s, e) =>
            {
                if (int.TryParse(txtRepeat.Text, out int v) && v >= 0)
                {
                    leaf.RepeatCount = v;
                    repeatDelayPanel.Visibility = v > 0 ? Visibility.Visible : Visibility.Collapsed;
                    UpdateLeafSummary(summaryText, leaf);
                }
            };
            detailPanel.Children.Add(txtRepeat);
            detailPanel.Children.Add(repeatDelayPanel);

            detailPanel.Children.Add(MakeFieldLabel(L.T("leaf.delayafter")));
            var txtDelay = new TextBox
            {
                Text = leaf.DelayAfterMs.ToString(),
                Margin = new Thickness(0, 4, 0, 0)
            };
            txtDelay.TextChanged += (s, e) =>
            {
                if (int.TryParse(txtDelay.Text, out int v)) leaf.DelayAfterMs = v;
                UpdateLeafSummary(summaryText, leaf);
            };
            detailPanel.Children.Add(txtDelay);

            root.Children.Add(detailPanel);
            card.Child = root;
            return card;
        }

        private static (string Icon, string Data) GetLeafSummaryParts(MacroLeaf leaf)
        {
            string typeIcon = leaf.Step switch
            {
                HotkeyStep => "[⌨]",
                AppLaunchStep => "[▶]",
                TypeTextStep => "[T]",
                KeyPressStep => "[⌨]",
                PluginActionStep => "[⚙]",
                OpenUrlStep => "[🌐]",
                MediaKeyStep => "[🎵]",
                SwitchPageStep => "[📄]",
                SoundboardStep => "[🔊]",
                SwitchProfileStep => "[🔄]",
                SystemActionStep => "[🖥]",
                TimerStep => "[⏱]",
                ObsActionStep => "[🎥]",
                OpenFolderStep => "[📁]",
                _ => "[?]"
            };
            string stepData = leaf.Step switch
            {
                HotkeyStep h => h.HotkeyString,
                AppLaunchStep a => System.IO.Path.GetFileName(a.Path),
                TypeTextStep t => t.Text.Length > 20 ? t.Text[..20] + "…" : t.Text,
                KeyPressStep k => $"{k.DisplayName} {(k.IsKeyDown ? "↓" : "↑")}",
                PluginActionStep p => string.IsNullOrEmpty(p.PluginName) ? L.T("leaf.noplugin") : p.PluginName,
                OpenUrlStep u => u.Url.Length > 24 ? u.Url[..24] + "…" : u.Url,
                MediaKeyStep m => m.MediaAction,
                SwitchPageStep sp => sp.Mode == "Specific" ? $"Page {sp.TargetPage}" : sp.Mode,
                SoundboardStep sb => System.IO.Path.GetFileName(sb.FilePath),
                SwitchProfileStep spr => spr.ProfileId,
                SystemActionStep sys => sys.Action,
                TimerStep tm => $"{tm.Label} ({tm.DurationSeconds}s)",
                ObsActionStep obs => $"{obs.Action} {obs.TargetName}".Trim(),
                OpenFolderStep fld => fld.IsBack ? "Back" : fld.FolderId,
                _ => ""
            };
            return (typeIcon, stepData);
        }

        private void UpdateLeafSummary(TextBlock tb, MacroLeaf leaf)
        {
            var (typeIcon, stepData) = GetLeafSummaryParts(leaf);
            string repeatInfo = leaf.RepeatCount > 0
                ? $" ×{leaf.RepeatCount} ~{leaf.RepeatDelayMs}ms" : "";
            tb.Text = $"{typeIcon} \"{stepData}\"{repeatInfo} +{leaf.DelayAfterMs}ms";
        }

        private void RenderStepDataPanel(StackPanel panel, MacroLeaf leaf, int typeIndex, TextBlock summaryText)
        {
            panel.Children.Clear();
            switch (typeIndex)
            {
                case 0:
                    panel.Children.Add(MakeFieldLabel(L.T("leaf.hotkey.label")));
                    var txtHotkey = new TextBox
                    {
                        Text = (leaf.Step as HotkeyStep)?.HotkeyString ?? "",
                        Margin = new Thickness(0, 4, 0, 8)
                    };
                    txtHotkey.TextChanged += (s, e) =>
                    {
                        if (leaf.Step is HotkeyStep h) h.HotkeyString = txtHotkey.Text;
                    };
                    panel.Children.Add(txtHotkey);
                    break;

                case 1:
                    panel.Children.Add(MakeFieldLabel(L.T("leaf.app.label")));
                    var row = new DockPanel { Margin = new Thickness(0, 4, 0, 8) };
                    var txtApp = new TextBox
                    {
                        Text = (leaf.Step as AppLaunchStep)?.Path ?? ""
                    };
                    txtApp.TextChanged += (s, e) =>
                    {
                        if (leaf.Step is AppLaunchStep a) a.Path = txtApp.Text;
                    };
                    var btnBrowse = new Button
                    {
                        Content = "...",
                        Style = (Style)FindResource("ToolbarButtonStyle"),
                        Padding = new Thickness(10, 6, 10, 6),
                        Margin = new Thickness(6, 0, 0, 0),
                        MinWidth = 36
                    };
                    btnBrowse.Click += (s, e) =>
                    {
                        var dlg = new OpenFileDialog
                        {
                            Filter = L.T("leaf.app.filter")
                        };
                        if (dlg.ShowDialog() == true)
                        {
                            txtApp.Text = dlg.FileName;
                            if (leaf.Step is AppLaunchStep a) a.Path = dlg.FileName;
                        }
                    };
                    DockPanel.SetDock(btnBrowse, Dock.Right);
                    row.Children.Add(btnBrowse);
                    row.Children.Add(txtApp);
                    panel.Children.Add(row);
                    break;

                case 2:
                    panel.Children.Add(MakeFieldLabel(L.T("leaf.text.label")));
                    var txtText = new TextBox
                    {
                        Text = (leaf.Step as TypeTextStep)?.Text ?? "",
                        Margin = new Thickness(0, 4, 0, 8),
                        TextWrapping = TextWrapping.Wrap,
                        MinHeight = 60,
                        AcceptsReturn = true
                    };
                    txtText.TextChanged += (s, e) =>
                    {
                        if (leaf.Step is TypeTextStep t) t.Text = txtText.Text;
                    };
                    panel.Children.Add(txtText);
                    break;

                case 3:
                    var plugins = _pluginLoader.GetAllPlugins().ToList();
                    if (plugins.Count == 0)
                    {
                        panel.Children.Add(new TextBlock
                        {
                            Text = L.T("leaf.plugin.none"),
                            Foreground = (SolidColorBrush)FindResource("AccentRed"),
                            TextWrapping = TextWrapping.Wrap,
                            Margin = new Thickness(0, 4, 0, 8)
                        });
                        break;
                    }

                    panel.Children.Add(MakeFieldLabel(L.T("leaf.plugin.select")));
                    var pluginStep = leaf.Step as PluginActionStep;
                    var cmbPlugin = new ComboBox
                    {
                        ItemsSource = plugins.Select(pl => pl.Name).ToList(),
                        Margin = new Thickness(0, 4, 0, 4)
                    };
                    if (pluginStep != null && !string.IsNullOrEmpty(pluginStep.PluginName))
                        cmbPlugin.SelectedItem = pluginStep.PluginName;

                    var descText = new TextBlock
                    {
                        FontSize = 10,
                        Foreground = (SolidColorBrush)FindResource("TextHint"),
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(0, 0, 0, 8),
                        Text = plugins.FirstOrDefault(pl => pl.Name == (cmbPlugin.SelectedItem as string))?.Description ?? ""
                    };

                    cmbPlugin.SelectionChanged += (s, e) =>
                    {
                        if (leaf.Step is PluginActionStep ps && cmbPlugin.SelectedItem is string name)
                        {
                            ps.PluginName = name;
                            descText.Text = plugins.FirstOrDefault(pl => pl.Name == name)?.Description ?? "";
                            UpdateLeafSummary(summaryText, leaf);
                        }
                    };
                    panel.Children.Add(cmbPlugin);
                    panel.Children.Add(descText);

                    panel.Children.Add(MakeFieldLabel(L.T("leaf.plugin.params")));
                    var txtContext = new TextBox
                    {
                        Text = pluginStep != null
                            ? string.Join(Environment.NewLine, pluginStep.Context.Select(kv => $"{kv.Key}={kv.Value}"))
                            : "",
                        AcceptsReturn = true,
                        TextWrapping = TextWrapping.Wrap,
                        MinHeight = 60,
                        FontFamily = new FontFamily("Consolas"),
                        FontSize = 11,
                        Margin = new Thickness(0, 4, 0, 4)
                    };
                    txtContext.TextChanged += (s, e) =>
                    {
                        if (leaf.Step is not PluginActionStep ps) return;
                        var dict = new Dictionary<string, string>();
                        foreach (var line in txtContext.Text.Split('\n'))
                        {
                            string trimmed = line.Trim('\r', '\n', ' ');
                            if (string.IsNullOrWhiteSpace(trimmed)) continue;
                            int eq = trimmed.IndexOf('=');
                            if (eq <= 0) continue;
                            string key = trimmed[..eq].Trim();
                            string val = trimmed[(eq + 1)..].Trim();
                            if (key.Length > 0) dict[key] = val;
                        }
                        ps.Context = dict;
                    };
                    panel.Children.Add(txtContext);
                    panel.Children.Add(new TextBlock
                    {
                        Text = L.T("leaf.plugin.example"),
                        FontSize = 9,
                        Foreground = (SolidColorBrush)FindResource("TextHint"),
                        Margin = new Thickness(0, 0, 0, 8)
                    });
                    break;

                case 4: // OpenUrlStep
                    panel.Children.Add(MakeFieldLabel("URL"));
                    var txtUrl = new TextBox
                    {
                        Text = (leaf.Step as OpenUrlStep)?.Url ?? "",
                        Margin = new Thickness(0, 4, 0, 8)
                    };
                    txtUrl.TextChanged += (s, e) =>
                    {
                        if (leaf.Step is OpenUrlStep u) u.Url = txtUrl.Text;
                        UpdateLeafSummary(summaryText, leaf);
                    };
                    panel.Children.Add(txtUrl);
                    break;

                case 5: // MediaKeyStep
                    panel.Children.Add(MakeFieldLabel("Media Action"));
                    var mediaOptions = new[] { "PlayPause", "NextTrack", "PrevTrack", "Stop", "VolUp", "VolDown", "VolMute" };
                    var cmbMedia = new ComboBox
                    {
                        ItemsSource = mediaOptions,
                        SelectedItem = (leaf.Step as MediaKeyStep)?.MediaAction ?? "PlayPause",
                        Margin = new Thickness(0, 4, 0, 8)
                    };
                    cmbMedia.SelectionChanged += (s, e) =>
                    {
                        if (leaf.Step is MediaKeyStep m && cmbMedia.SelectedItem is string val)
                        {
                            m.MediaAction = val;
                            UpdateLeafSummary(summaryText, leaf);
                        }
                    };
                    panel.Children.Add(cmbMedia);
                    break;

                case 6: // SwitchPageStep
                    panel.Children.Add(MakeFieldLabel("Page Mode"));
                    var pageModes = new[] { "Next", "Prev", "Specific" };
                    var spStep = leaf.Step as SwitchPageStep;
                    var cmbPageMode = new ComboBox
                    {
                        ItemsSource = pageModes,
                        SelectedItem = spStep?.Mode ?? "Next",
                        Margin = new Thickness(0, 4, 0, 6)
                    };
                    var txtPageNum = new TextBox
                    {
                        Text = (spStep?.TargetPage ?? 1).ToString(),
                        Margin = new Thickness(0, 2, 0, 8),
                        Visibility = (spStep?.Mode == "Specific") ? Visibility.Visible : Visibility.Collapsed
                    };
                    cmbPageMode.SelectionChanged += (s, e) =>
                    {
                        if (leaf.Step is SwitchPageStep sp && cmbPageMode.SelectedItem is string mode)
                        {
                            sp.Mode = mode;
                            txtPageNum.Visibility = mode == "Specific" ? Visibility.Visible : Visibility.Collapsed;
                            UpdateLeafSummary(summaryText, leaf);
                        }
                    };
                    txtPageNum.TextChanged += (s, e) =>
                    {
                        if (leaf.Step is SwitchPageStep sp && int.TryParse(txtPageNum.Text, out int pNum))
                        {
                            sp.TargetPage = Math.Max(1, pNum);
                            UpdateLeafSummary(summaryText, leaf);
                        }
                    };
                    panel.Children.Add(cmbPageMode);
                    panel.Children.Add(txtPageNum);
                    break;

                case 7: // SoundboardStep
                {
                    var sbStep = leaf.Step as SoundboardStep;
                    panel.Children.Add(MakeFieldLabel("Audio File (.mp3, .wav)"));
                    var sbRow = new DockPanel { Margin = new Thickness(0, 4, 0, 8) };
                    var btnBrowseSb = new Button
                    {
                        Content = "📂",
                        Style = (Style)FindResource("ToolbarButtonStyle"),
                        Padding = new Thickness(8, 4, 8, 4),
                        Margin = new Thickness(6, 0, 0, 0)
                    };
                    DockPanel.SetDock(btnBrowseSb, Dock.Right);
                    var txtSbPath = new TextBox { Text = sbStep?.FilePath ?? "" };
                    txtSbPath.TextChanged += (_, _) =>
                    {
                        if (leaf.Step is SoundboardStep sb) sb.FilePath = txtSbPath.Text;
                        UpdateLeafSummary(summaryText, leaf);
                    };
                    btnBrowseSb.Click += (_, _) =>
                    {
                        var dlg = new OpenFileDialog { Filter = "Audio Files (*.mp3;*.wav;*.wma;*.aac)|*.mp3;*.wav;*.wma;*.aac|All Files (*.*)|*.*" };
                        if (dlg.ShowDialog() == true) txtSbPath.Text = dlg.FileName;
                    };
                    sbRow.Children.Add(btnBrowseSb);
                    sbRow.Children.Add(txtSbPath);
                    panel.Children.Add(sbRow);

                    panel.Children.Add(MakeFieldLabel("Volume (0 - 100)"));
                    var txtVol = new TextBox { Text = (sbStep?.Volume ?? 80).ToString(), Margin = new Thickness(0, 4, 0, 6) };
                    txtVol.TextChanged += (_, _) =>
                    {
                        if (leaf.Step is SoundboardStep sb && int.TryParse(txtVol.Text, out int v))
                            sb.Volume = Math.Clamp(v, 0, 100);
                    };
                    panel.Children.Add(txtVol);

                    var chkStopOthers = new CheckBox
                    {
                        Content = "Stop other playing sounds first",
                        IsChecked = sbStep?.StopOthers ?? false,
                        Foreground = (SolidColorBrush)FindResource("TextSecondary"),
                        Margin = new Thickness(0, 2, 0, 8)
                    };
                    chkStopOthers.Checked += (_, _) => { if (leaf.Step is SoundboardStep sb) sb.StopOthers = true; };
                    chkStopOthers.Unchecked += (_, _) => { if (leaf.Step is SoundboardStep sb) sb.StopOthers = false; };
                    panel.Children.Add(chkStopOthers);
                    break;
                }

                case 8: // SwitchProfileStep
                {
                    var sprStep = leaf.Step as SwitchProfileStep;
                    panel.Children.Add(MakeFieldLabel("Target Profile"));
                    var profiles = _profileManager.ListProfiles();
                    var cmbProf = new ComboBox
                    {
                        DisplayMemberPath = "Name",
                        SelectedValuePath = "Id",
                        ItemsSource = profiles.Select(p => new { Id = p.Id, Name = p.Name }).ToList(),
                        SelectedValue = sprStep?.ProfileId,
                        Margin = new Thickness(0, 4, 0, 8)
                    };
                    cmbProf.SelectionChanged += (_, _) =>
                    {
                        if (leaf.Step is SwitchProfileStep spr && cmbProf.SelectedValue is string pid)
                        {
                            spr.ProfileId = pid;
                            UpdateLeafSummary(summaryText, leaf);
                        }
                    };
                    panel.Children.Add(cmbProf);
                    break;
                }

                case 9: // SystemActionStep
                {
                    var sysStep = leaf.Step as SystemActionStep;
                    panel.Children.Add(MakeFieldLabel("System Action"));
                    var sysActions = new[] { "MuteMic", "AlwaysOnTop", "Screenshot", "LockScreen", "Sleep", "MinimizeWindow", "MaximizeWindow", "ClipboardSnippet" };
                    var cmbSys = new ComboBox
                    {
                        ItemsSource = sysActions,
                        SelectedItem = sysStep?.Action ?? "MuteMic",
                        Margin = new Thickness(0, 4, 0, 6)
                    };
                    var txtSysArg = new TextBox
                    {
                        Text = sysStep?.Argument ?? "",
                        Margin = new Thickness(0, 2, 0, 8),
                        Visibility = (sysStep?.Action == "ClipboardSnippet") ? Visibility.Visible : Visibility.Collapsed
                    };
                    cmbSys.SelectionChanged += (_, _) =>
                    {
                        if (leaf.Step is SystemActionStep sys && cmbSys.SelectedItem is string act)
                        {
                            sys.Action = act;
                            txtSysArg.Visibility = act == "ClipboardSnippet" ? Visibility.Visible : Visibility.Collapsed;
                            UpdateLeafSummary(summaryText, leaf);
                        }
                    };
                    txtSysArg.TextChanged += (_, _) =>
                    {
                        if (leaf.Step is SystemActionStep sys) sys.Argument = txtSysArg.Text;
                    };
                    panel.Children.Add(cmbSys);
                    panel.Children.Add(txtSysArg);
                    break;
                }

                case 10: // TimerStep
                {
                    var tmStep = leaf.Step as TimerStep;
                    panel.Children.Add(MakeFieldLabel("Timer Label"));
                    var txtTmLbl = new TextBox { Text = tmStep?.Label ?? "Timer", Margin = new Thickness(0, 4, 0, 6) };
                    txtTmLbl.TextChanged += (_, _) =>
                    {
                        if (leaf.Step is TimerStep tm) tm.Label = txtTmLbl.Text;
                        UpdateLeafSummary(summaryText, leaf);
                    };
                    panel.Children.Add(txtTmLbl);

                    panel.Children.Add(MakeFieldLabel("Duration (seconds)"));
                    var txtTmSec = new TextBox { Text = (tmStep?.DurationSeconds ?? 60).ToString(), Margin = new Thickness(0, 4, 0, 8) };
                    txtTmSec.TextChanged += (_, _) =>
                    {
                        if (leaf.Step is TimerStep tm && int.TryParse(txtTmSec.Text, out int sec))
                        {
                            tm.DurationSeconds = Math.Max(1, sec);
                            UpdateLeafSummary(summaryText, leaf);
                        }
                    };
                    panel.Children.Add(txtTmSec);

                    var chkFloatTimer = new CheckBox
                    {
                        Content = L.Pick("Show floating countdown clock on screen", "Hiện đồng hồ đếm ngược nổi trên màn hình"),
                        IsChecked = tmStep?.ShowFloatingTimer ?? true,
                        Foreground = Brushes.White,
                        Margin = new Thickness(0, 2, 0, 8)
                    };
                    chkFloatTimer.Checked += (_, _) => { if (leaf.Step is TimerStep tm) tm.ShowFloatingTimer = true; };
                    chkFloatTimer.Unchecked += (_, _) => { if (leaf.Step is TimerStep tm) tm.ShowFloatingTimer = false; };
                    panel.Children.Add(chkFloatTimer);
                    break;
                }

                case 11: // ObsActionStep
                {
                    var obsStep = leaf.Step as ObsActionStep;
                    panel.Children.Add(MakeFieldLabel("OBS Action"));
                    var obsActions = new[] { "ToggleStream", "ToggleRecord", "SwitchScene", "MuteSource" };
                    var cmbObs = new ComboBox
                    {
                        ItemsSource = obsActions,
                        SelectedItem = obsStep?.Action ?? "ToggleStream",
                        Margin = new Thickness(0, 4, 0, 6)
                    };
                    var txtObsTarget = new TextBox
                    {
                        Text = obsStep?.TargetName ?? "",
                        Margin = new Thickness(0, 2, 0, 6),
                        ToolTip = "Scene name or Audio Source name"
                    };
                    cmbObs.SelectionChanged += (_, _) =>
                    {
                        if (leaf.Step is ObsActionStep obs && cmbObs.SelectedItem is string act)
                        {
                            obs.Action = act;
                            UpdateLeafSummary(summaryText, leaf);
                        }
                    };
                    txtObsTarget.TextChanged += (_, _) =>
                    {
                        if (leaf.Step is ObsActionStep obs) obs.TargetName = txtObsTarget.Text;
                        UpdateLeafSummary(summaryText, leaf);
                    };
                    panel.Children.Add(cmbObs);
                    panel.Children.Add(MakeFieldLabel("Scene / Source Name (if needed)"));
                    panel.Children.Add(txtObsTarget);

                    panel.Children.Add(MakeFieldLabel("OBS WebSocket Host : Port / Password"));
                    var txtObsHost = new TextBox { Text = obsStep?.Host ?? "127.0.0.1", Margin = new Thickness(0, 2, 0, 4) };
                    var txtObsPort = new TextBox { Text = (obsStep?.Port ?? 4455).ToString(), Margin = new Thickness(0, 2, 0, 4) };
                    var txtObsPass = new TextBox { Text = obsStep?.Password ?? "", Margin = new Thickness(0, 2, 0, 8) };
                    txtObsHost.TextChanged += (_, _) => { if (leaf.Step is ObsActionStep obs) obs.Host = txtObsHost.Text; };
                    txtObsPort.TextChanged += (_, _) => { if (leaf.Step is ObsActionStep obs && int.TryParse(txtObsPort.Text, out int p)) obs.Port = p; };
                    txtObsPass.TextChanged += (_, _) => { if (leaf.Step is ObsActionStep obs) obs.Password = txtObsPass.Text; };
                    panel.Children.Add(txtObsHost);
                    panel.Children.Add(txtObsPort);
                    panel.Children.Add(txtObsPass);
                    break;
                }

                case 12: // OpenFolderStep
                {
                    var fldStep = leaf.Step as OpenFolderStep;
                    var chkBack = new CheckBox
                    {
                        Content = "Go Back (Parent Folder / Root)",
                        IsChecked = fldStep?.IsBack ?? false,
                        Foreground = (SolidColorBrush)FindResource("TextSecondary"),
                        Margin = new Thickness(0, 4, 0, 8)
                    };
                    var profile = _profileManager.GetActiveProfile();
                    profile.Folders ??= new();

                    var folderItems = profile.Folders.Values.Select(f => new { Id = f.FolderId, Name = f.Name }).ToList();
                    var cmbFolder = new ComboBox
                    {
                        DisplayMemberPath = "Name",
                        SelectedValuePath = "Id",
                        ItemsSource = folderItems,
                        SelectedValue = fldStep?.FolderId,
                        Margin = new Thickness(0, 4, 0, 6),
                        IsEnabled = !(fldStep?.IsBack ?? false)
                    };
                    var btnNewFolder = new Button
                    {
                        Content = "＋ Create New Folder",
                        Style = (Style)FindResource("ToolbarButtonStyle"),
                        Margin = new Thickness(0, 0, 0, 8),
                        IsEnabled = !(fldStep?.IsBack ?? false)
                    };
                    btnNewFolder.Click += (_, _) =>
                    {
                        string? name = PromptForText("New Folder", "Folder name:", "New Folder");
                        if (string.IsNullOrWhiteSpace(name)) return;
                        var nf = new KeyFolder { Name = name.Trim() };
                        profile.Folders[nf.FolderId] = nf;
                        _profileManager.SaveProfile(profile);
                        cmbFolder.ItemsSource = profile.Folders.Values.Select(f => new { Id = f.FolderId, Name = f.Name }).ToList();
                        cmbFolder.SelectedValue = nf.FolderId;
                        if (leaf.Step is OpenFolderStep fld) fld.FolderId = nf.FolderId;
                        UpdateLeafSummary(summaryText, leaf);
                    };
                    cmbFolder.SelectionChanged += (_, _) =>
                    {
                        if (leaf.Step is OpenFolderStep fld && cmbFolder.SelectedValue is string fid)
                        {
                            fld.FolderId = fid;
                            UpdateLeafSummary(summaryText, leaf);
                        }
                    };
                    chkBack.Checked += (_, _) =>
                    {
                        if (leaf.Step is OpenFolderStep fld) fld.IsBack = true;
                        cmbFolder.IsEnabled = false;
                        btnNewFolder.IsEnabled = false;
                        UpdateLeafSummary(summaryText, leaf);
                    };
                    chkBack.Unchecked += (_, _) =>
                    {
                        if (leaf.Step is OpenFolderStep fld) fld.IsBack = false;
                        cmbFolder.IsEnabled = true;
                        btnNewFolder.IsEnabled = true;
                        UpdateLeafSummary(summaryText, leaf);
                    };
                    panel.Children.Add(chkBack);
                    panel.Children.Add(MakeFieldLabel("Target Folder"));
                    panel.Children.Add(cmbFolder);
                    panel.Children.Add(btnNewFolder);
                    break;
                }
            }
        }

        private UIElement RenderGroupBlock(
            MacroGroup group,
            int idx,
            List<MacroEntity> sequence,
            StackPanel panel,
            bool isShortPress)
        {
            var card = new Border
            {
                Background = (SolidColorBrush)FindResource("AccentBlueBg"),
                BorderBrush = (SolidColorBrush)FindResource("KeyAssignedBorder"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Margin = new Thickness(0, 0, 0, 6),
                Padding = new Thickness(10, 8, 10, 8)
            };

            var root = new StackPanel();

            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 0) };

            var btnDel = MakeIconButton("✕", "AccentRed");
            btnDel.Click += (s, e) =>
            {
                sequence.RemoveAt(idx);
                RenderSequence(sequence, panel, isShortPress);
            };
            DockPanel.SetDock(btnDel, Dock.Right);

            var btnCopy = MakeIconButton("⧉", "TextSecondary");
            btnCopy.Click += (s, e) =>
            {

                _clipboard = CloneEntity(group);
                AppendLog(L.T("log.copygroup"));
            };
            DockPanel.SetDock(btnCopy, Dock.Right);

            bool isCollapsed = group.IsCollapsed;
            var btnCollapse = MakeIconButton(isCollapsed ? "▶" : "▼", "AccentBlue");

            var detailPanel = new StackPanel
            {
                Visibility = isCollapsed ? Visibility.Collapsed : Visibility.Visible,
                Margin = new Thickness(0, 8, 0, 0)
            };

            string groupSummary = $"📁 {group.Label}" +
                (group.RepeatCount > 0 ? $" ×{group.RepeatCount} ~{group.RepeatDelayMs}ms" : "") +
                $" +{group.DelayAfterMs}ms";
            var summaryText = new TextBlock
            {
                Text = groupSummary,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = (SolidColorBrush)FindResource("AccentBlue"),
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = isCollapsed ? Visibility.Visible : Visibility.Collapsed
            };

            btnCollapse.Click += (s, e) =>
            {
                group.IsCollapsed = !group.IsCollapsed;
                detailPanel.Visibility = group.IsCollapsed
                    ? Visibility.Collapsed : Visibility.Visible;
                btnCollapse.Content = group.IsCollapsed ? "▶" : "▼";
                summaryText.Visibility = group.IsCollapsed
                    ? Visibility.Visible : Visibility.Collapsed;
            };
            DockPanel.SetDock(btnCollapse, Dock.Left);

            var chkActive = new CheckBox
            {
                IsChecked = group.IsActive,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(4, 0, 6, 0)
            };
            chkActive.Checked += (s, e) => group.IsActive = true;
            chkActive.Unchecked += (s, e) => group.IsActive = false;
            DockPanel.SetDock(chkActive, Dock.Left);

            header.Children.Add(btnCollapse);
            header.Children.Add(chkActive);
            header.Children.Add(btnDel);
            header.Children.Add(btnCopy);
            header.Children.Add(summaryText);
            root.Children.Add(header);

            detailPanel.Children.Add(MakeFieldLabel(L.T("group.name")));
            var txtGroupLabel = new TextBox
            {
                Text = group.Label,
                Margin = new Thickness(0, 4, 0, 8)
            };
            txtGroupLabel.TextChanged += (s, e) =>
            {
                group.Label = txtGroupLabel.Text;
                summaryText.Text = $"📁 {group.Label}" +
                    (group.RepeatCount > 0 ? $" ×{group.RepeatCount} ~{group.RepeatDelayMs}ms" : "") +
                    $" +{group.DelayAfterMs}ms";
            };
            detailPanel.Children.Add(txtGroupLabel);

            detailPanel.Children.Add(MakeFieldLabel(L.T("group.repeatcount")));
            var txtRepeat = new TextBox
            {
                Text = group.RepeatCount.ToString(),
                Margin = new Thickness(0, 4, 0, 8)
            };

            var repeatDelayPanel = new StackPanel
            {
                Visibility = group.RepeatCount > 0 ? Visibility.Visible : Visibility.Collapsed
            };
            repeatDelayPanel.Children.Add(MakeFieldLabel(L.T("group.repeatdelay")));
            var txtRepeatDelay = new TextBox
            {
                Text = group.RepeatDelayMs.ToString(),
                Margin = new Thickness(0, 4, 0, 8)
            };
            txtRepeatDelay.TextChanged += (s, e) =>
            {
                if (int.TryParse(txtRepeatDelay.Text, out int v)) group.RepeatDelayMs = v;
            };
            repeatDelayPanel.Children.Add(txtRepeatDelay);

            txtRepeat.TextChanged += (s, e) =>
            {
                if (int.TryParse(txtRepeat.Text, out int v) && v >= 0)
                {
                    group.RepeatCount = v;
                    repeatDelayPanel.Visibility = v > 0 ? Visibility.Visible : Visibility.Collapsed;
                }
            };
            detailPanel.Children.Add(txtRepeat);
            detailPanel.Children.Add(repeatDelayPanel);

            detailPanel.Children.Add(MakeFieldLabel(L.T("group.delayafter")));
            var txtDelay = new TextBox
            {
                Text = group.DelayAfterMs.ToString(),
                Margin = new Thickness(0, 4, 0, 8)
            };
            txtDelay.TextChanged += (s, e) =>
            {
                if (int.TryParse(txtDelay.Text, out int v)) group.DelayAfterMs = v;
            };
            detailPanel.Children.Add(txtDelay);

            detailPanel.Children.Add(MakeDivider(L.T("group.contents")));
            var childPanel = new StackPanel { Margin = new Thickness(8, 0, 0, 0) };
            RenderSequence(group.Children, childPanel, isShortPress);
            detailPanel.Children.Add(childPanel);
            detailPanel.Children.Add(MakeAddButtons(group.Children, childPanel, isShortPress));

            root.Children.Add(detailPanel);
            card.Child = root;
            return card;
        }

        private UIElement MakeAddButtons(
            List<MacroEntity> sequence,
            StackPanel targetPanel,
            bool isShortPress)
        {

            var row = new WrapPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 4, 0, 8)
            };

            var btnAddMacro = new Button
            {
                Content = L.T("seq.addmacro"),
                Style = (Style)FindResource("ToolbarButtonStyle"),
                Margin = new Thickness(0, 0, 8, 6)
            };
            btnAddMacro.Click += (s, e) =>
            {
                sequence.Add(new MacroLeaf
                {
                    IsActive = true,
                    Step = new HotkeyStep { HotkeyString = "" },
                    RepeatCount = 0,
                    RepeatDelayMs = 20,
                    DelayAfterMs = 30
                });
                RenderSequence(sequence, targetPanel, isShortPress);
            };

            var btnAddGroup = new Button
            {
                Content = L.T("seq.addgroup"),
                Style = (Style)FindResource("ToolbarButtonStyle"),
                Margin = new Thickness(0, 0, 8, 6)
            };
            btnAddGroup.Click += (s, e) =>
            {
                sequence.Add(new MacroGroup
                {
                    IsActive = true,
                    Label = L.T("group.newname"),
                    RepeatCount = 0,
                    RepeatDelayMs = 100,
                    DelayAfterMs = 0,
                    Children = new List<MacroEntity>()
                });
                RenderSequence(sequence, targetPanel, isShortPress);
            };

            if (_clipboard != null)
            {
                var btnPaste = new Button
                {
                    Content = L.T("seq.paste"),
                    Style = (Style)FindResource("ToolbarButtonStyle")
                };
                btnPaste.Click += (s, e) =>
                {
                    if (_clipboard == null) return;

                    MacroEntity clone = CloneEntity(_clipboard);
                    if (clone is MacroGroup cg) cg.Label += " (copy)";
                    sequence.Add(clone);
                    RenderSequence(sequence, targetPanel, isShortPress);
                };
                row.Children.Add(btnPaste);
            }

            var btnFromLibrary = new Button
            {
                Content = L.T("seq.fromlibrary"),
                Style = (Style)FindResource("ToolbarButtonStyle"),
                Margin = new Thickness(0, 0, 8, 6)
            };
            btnFromLibrary.Click += (s, e) => ShowMacroLibraryPickerMenu(btnFromLibrary, sequence, targetPanel, isShortPress);
            row.Children.Add(btnFromLibrary);

            var btnPreset = new Button
            {
                Content = L.T("seq.preset"),
                Style = (Style)FindResource("ToolbarButtonStyle"),
                Margin = new Thickness(0, 0, 8, 6)
            };
            btnPreset.Click += (s, e) => ShowHotkeyPresetMenu(btnPreset, sequence, targetPanel, isShortPress);
            row.Children.Add(btnPreset);

            row.Children.Add(btnAddMacro);
            row.Children.Add(btnAddGroup);
            return row;
        }

        // Dùng key thay vì text cứng để menu tự đổi ngôn ngữ mỗi lần mở
        private static readonly (string GroupKey, string LabelKey, string Hotkey)[] HotkeyPresets = new[]
        {
            ("preset.group.editing", "preset.copy",         "Ctrl+C"),
            ("preset.group.editing", "preset.paste",        "Ctrl+V"),
            ("preset.group.editing", "preset.cut",          "Ctrl+X"),
            ("preset.group.editing", "preset.undo",         "Ctrl+Z"),
            ("preset.group.editing", "preset.redo",         "Ctrl+Y"),
            ("preset.group.editing", "preset.selectall",    "Ctrl+A"),
            ("preset.group.editing", "preset.save",         "Ctrl+S"),
            ("preset.group.editing", "preset.find",         "Ctrl+F"),

            ("preset.group.window", "preset.switchwindow",  "Alt+Tab"),
            ("preset.group.window", "preset.closewindow",   "Alt+F4"),
            ("preset.group.window", "preset.showdesktop",   "Win+D"),
            ("preset.group.window", "preset.lockpc",        "Win+L"),
            ("preset.group.window", "preset.taskmanager",   "Ctrl+Shift+Esc"),
            ("preset.group.window", "preset.screenshot",    "Win+Shift+S"),
            ("preset.group.window", "preset.fileexplorer",  "Win+E"),

            ("preset.group.browser", "preset.newtab",       "Ctrl+T"),
            ("preset.group.browser", "preset.closetab",     "Ctrl+W"),
            ("preset.group.browser", "preset.restoretab",   "Ctrl+Shift+T"),
            ("preset.group.browser", "preset.refresh",      "F5"),
            ("preset.group.browser", "preset.addressbar",   "Ctrl+L"),
        };

        private void ShowHotkeyPresetMenu(
            Button anforr, List<MacroEntity> sequence, StackPanel targetPanel, bool isShortPress)
        {
            var menu = new ContextMenu { PlacementTarget = anforr };

            foreach (var group in HotkeyPresets.GroupBy(p => p.GroupKey))
            {
                var groupItem = new MenuItem { Header = L.T(group.Key) };
                foreach (var preset in group)
                {
                    string label = L.T(preset.LabelKey);
                    var item = new MenuItem { Header = label };
                    item.Click += (s, e) =>
                    {
                        sequence.Add(new MacroLeaf
                        {
                            IsActive = true,
                            Step = new HotkeyStep { HotkeyString = preset.Hotkey },
                            RepeatCount = 0,
                            RepeatDelayMs = 20,
                            DelayAfterMs = 30
                        });
                        RenderSequence(sequence, targetPanel, isShortPress);
                        AppendLog(L.F("log.addedpreset", label));
                    };
                    groupItem.Items.Add(item);
                }
                menu.Items.Add(groupItem);
            }

            menu.IsOpen = true;
        }

        private void ShowMacroLibraryPickerMenu(
            Button anforr, List<MacroEntity> sequence, StackPanel targetPanel, bool isShortPress)
        {
            var menu = new ContextMenu { PlacementTarget = anforr };
            BuildLibraryPickerItems(menu.Items, _macroLibrary.RootItems, sequence, targetPanel, isShortPress);

            if (menu.Items.Count == 0)
            {
                var empty = new MenuItem { Header = L.T("seq.library.empty"), IsEnabled = false };
                menu.Items.Add(empty);
            }

            menu.IsOpen = true;
        }

        private void BuildLibraryPickerItems(
            ItemCollection targetItems, List<MacroLibraryItem> sourceItems,
            List<MacroEntity> sequence, StackPanel targetPanel, bool isShortPress)
        {
            foreach (var item in sourceItems)
            {
                if (item is RecordedMacro macro)
                {
                    var mi = new MenuItem { Header = $"🔴 {macro.Name}" };
                    mi.Click += (s, e) =>
                    {
                        sequence.Add(new MacroLibraryRef
                        {
                            IsActive = true,
                            RecordedMacroId = macro.Id,
                            CachedName = macro.Name,
                            DelayAfterMs = 30
                        });
                        RenderSequence(sequence, targetPanel, isShortPress);
                        AppendLog(L.F("log.linkedmacro", macro.Name));
                    };
                    targetItems.Add(mi);
                }
                else if (item is RecordedMacroFolder folder)
                {
                    var folderItem = new MenuItem { Header = $"📁 {folder.Name}" };
                    BuildLibraryPickerItems(folderItem.Items, folder.Children, sequence, targetPanel, isShortPress);
                    if (folderItem.Items.Count > 0)
                        targetItems.Add(folderItem);
                }
            }
        }

    }
}
