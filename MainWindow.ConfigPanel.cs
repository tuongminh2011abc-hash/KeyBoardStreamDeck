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
        private void ResetUndoHistory() => _undoManager.Reset(_editingBinding);
        private void CaptureUndoSnapshot() => _undoManager.Capture(_editingBinding);

        private void PerformUndo()
        {
            var restored = _undoManager.Undo(_editingBinding);
            if (restored != null)
            {
                try
                {
                    _editingBinding = restored;
                    RenderConfigPanel();
                    AppendLog(L.T("log.undo"));
                }
                finally
                {
                    _undoManager.EndRestore();
                }
            }
        }

        private void PerformRedo()
        {
            var restored = _undoManager.Redo(_editingBinding);
            if (restored != null)
            {
                try
                {
                    _editingBinding = restored;
                    RenderConfigPanel();
                    AppendLog(L.T("log.redo"));
                }
                finally
                {
                    _undoManager.EndRestore();
                }
            }
        }

        private static MacroStep CloneStep(MacroStep step) => MacroEntityCloner.CloneStep(step);
        private static MacroEntity CloneEntity(MacroEntity entity) => MacroEntityCloner.CloneEntity(entity);

        private void OpenConfigPanel(byte hid)
        {

            CommitEditingBinding(announceLog: false);

            _selectedHid = hid;
            _activeTab = 0;
            TxtConfigPanelTitle.Text = L.F("config.title.configure", HidKeyMap.GetName(hid));
            if (ConfigPanelColumn.Width.Value < PANEL_MIN_WIDTH)
                ConfigPanelColumn.Width = new GridLength(360);

            var profile = _profileManager.GetActiveProfile();
            _editingBinding = profile.GetActiveBindings().TryGetValue(hid, out var existing)
                ? existing
                : new KeyBindingV2
                {
                    HidId = hid,
                    Label = string.Empty,
                    IsActive = true,
                    ShortPress = new ShortPressConfig
                    {
                        Mode = ShortPressMode.Once,
                        LoopIntervalMs = 100,
                        Sequence = new List<MacroEntity>()
                    },
                    LongPress = null
                };

            ResetUndoHistory();
            RenderConfigPanel();
        }

        private void CloseConfigPanel()
        {
            CommitEditingBinding(announceLog: false);
            ConfigPanelColumn.Width = new GridLength(0);
            _selectedHid = null;
            _editingBinding = null;
        }

        private void BtnCloseConfigPanel_Click(object sender, RoutedEventArgs e)
            => CloseConfigPanel();

        private void RenderConfigPanel()
        {
            ConfigPanelContent.Children.Clear();
            if (_editingBinding == null) return;

            var undoRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 0, 0, 8)
            };
            var btnUndo = new Button
            {
                Content = L.T("config.undo"),
                Padding = new Thickness(8, 3, 8, 3),
                Margin = new Thickness(0, 0, 6, 0),
                IsEnabled = _undoManager.CanUndo,
                ToolTip = "Ctrl+Z"
            };
            btnUndo.Click += (s, e) => PerformUndo();
            var btnRedo = new Button
            {
                Content = L.T("config.redo"),
                Padding = new Thickness(8, 3, 8, 3),
                IsEnabled = _undoManager.CanRedo,
                ToolTip = "Ctrl+Y"
            };
            btnRedo.Click += (s, e) => PerformRedo();
            undoRow.Children.Add(btnUndo);
            undoRow.Children.Add(btnRedo);
            ConfigPanelContent.Children.Add(undoRow);

            var rowLabel = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            var chkActive = new CheckBox
            {
                IsChecked = _editingBinding.IsActive,
                Content = L.T("config.enablekey"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            chkActive.Checked += (s, e) => { if (_editingBinding != null) _editingBinding.IsActive = true; };
            chkActive.Unchecked += (s, e) => { if (_editingBinding != null) _editingBinding.IsActive = false; };
            DockPanel.SetDock(chkActive, Dock.Right);
            rowLabel.Children.Add(chkActive);

            ConfigPanelContent.Children.Add(MakeFieldLabel(L.T("config.buttonlabel")));
            var txtLabel = new TextBox
            {
                Text = _editingBinding.Label,
                Margin = new Thickness(0, 4, 0, 12)
            };
            txtLabel.TextChanged += (s, e) =>
            {
                if (_editingBinding != null) _editingBinding.Label = txtLabel.Text;
            };
            ConfigPanelContent.Children.Add(rowLabel);
            ConfigPanelContent.Children.Add(txtLabel);

            ConfigPanelContent.Children.Add(MakeFieldLabel("Key Icon (Emoji or Image Path)"));
            var iconRow = new DockPanel { Margin = new Thickness(0, 4, 0, 12) };
            var btnBrowseIcon = new Button
            {
                Content = "📂",
                Style = (Style)FindResource("ToolbarButtonStyle"),
                Padding = new Thickness(8, 4, 8, 4),
                Margin = new Thickness(6, 0, 0, 0)
            };
            DockPanel.SetDock(btnBrowseIcon, Dock.Right);
            var txtIconPath = new TextBox { Text = _editingBinding.IconPath ?? "" };
            txtIconPath.TextChanged += (s, e) =>
            {
                if (_editingBinding != null)
                {
                    _editingBinding.IconPath = string.IsNullOrWhiteSpace(txtIconPath.Text) ? null : txtIconPath.Text;
                    if (_selectedHid.HasValue && _keyMap.TryGetValue(_selectedHid.Value, out var kp))
                        ApplyKeyIcon(kp.btn, _editingBinding.IconPath);
                }
            };
            btnBrowseIcon.Click += (s, e) =>
            {
                var dlg = new OpenFileDialog
                {
                    Filter = "Image Files (*.png;*.jpg;*.jpeg;*.ico;*.bmp)|*.png;*.jpg;*.jpeg;*.ico;*.bmp|All Files (*.*)|*.*"
                };
                if (dlg.ShowDialog() == true)
                    txtIconPath.Text = dlg.FileName;
            };
            iconRow.Children.Add(btnBrowseIcon);
            iconRow.Children.Add(txtIconPath);
            ConfigPanelContent.Children.Add(iconRow);

            var toggleExp = new Expander
            {
                Header = "⚡ Toggle Active State (Optional)",
                Foreground = (SolidColorBrush)FindResource("TextSecondary"),
                Margin = new Thickness(0, 0, 0, 12),
                IsExpanded = !string.IsNullOrWhiteSpace(_editingBinding.ToggleActiveLabel)
                          || !string.IsNullOrWhiteSpace(_editingBinding.ToggleActiveKeyColor)
            };
            var toggleStack = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
            toggleStack.Children.Add(MakeFieldLabel("Active Label (when Toggle is ON)"));
            var txtTogLbl = new TextBox { Text = _editingBinding.ToggleActiveLabel ?? "", Margin = new Thickness(0, 4, 0, 8) };
            txtTogLbl.TextChanged += (_, _) =>
            {
                if (_editingBinding != null)
                    _editingBinding.ToggleActiveLabel = string.IsNullOrWhiteSpace(txtTogLbl.Text) ? null : txtTogLbl.Text;
            };
            toggleStack.Children.Add(txtTogLbl);

            toggleStack.Children.Add(MakeFieldLabel("Active Color Hex (e.g. #E05020)"));
            var txtTogCol = new TextBox { Text = _editingBinding.ToggleActiveKeyColor ?? "", Margin = new Thickness(0, 4, 0, 4) };
            txtTogCol.TextChanged += (_, _) =>
            {
                if (_editingBinding != null)
                    _editingBinding.ToggleActiveKeyColor = string.IsNullOrWhiteSpace(txtTogCol.Text) ? null : txtTogCol.Text;
            };
            toggleStack.Children.Add(txtTogCol);
            toggleExp.Content = toggleStack;
            ConfigPanelContent.Children.Add(toggleExp);

            var colorRow = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };

            var colorBgPanel = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
            colorBgPanel.Children.Add(MakeFieldLabel(L.T("config.bgcolor")));
            var rowBg = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
            var previewBg = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1),
                BorderBrush = (SolidColorBrush)FindResource("BorderMedium"),
                Margin = new Thickness(6, 0, 0, 0)
            };
            try
            {
                if (!string.IsNullOrEmpty(_editingBinding.KeyColor))
                    previewBg.Background = new SolidColorBrush(
                        (Color)ColorConverter.ConvertFromString(_editingBinding.KeyColor));
                else
                    previewBg.Background = (SolidColorBrush)FindResource("BgPanel");
            }
            catch { previewBg.Background = (SolidColorBrush)FindResource("BgPanel"); }

            var txtBgColor = new TextBox
            {
                Text = _editingBinding.KeyColor ?? "",
                Width = double.NaN
            };
            txtBgColor.TextChanged += (s, e) =>
            {
                if (_editingBinding == null || _selectedHid == null) return;
                if (_isResettingColor) return;

                _editingBinding.KeyColor = string.IsNullOrEmpty(txtBgColor.Text) ? null : txtBgColor.Text;
                try
                {
                    if (!string.IsNullOrEmpty(txtBgColor.Text))
                    {
                        var color = (Color)ColorConverter.ConvertFromString(txtBgColor.Text);
                        previewBg.Background = new SolidColorBrush(color);
                        if (_keyMap.TryGetValue(_selectedHid.Value, out var pair1))
                        {
                            var (btn1, lbl1) = pair1;
                            btn1.Background = new SolidColorBrush(color);
                        }
                    }
                    else
                    {
                        previewBg.Background = (SolidColorBrush)FindResource("BgPanel");
                        if (_keyMap.TryGetValue(_selectedHid.Value, out var pair2))
                        {
                            var (btn2, lbl2) = pair2;
                            ApplyKeyColor(btn2, lbl2, _editingBinding);
                        }
                    }
                }
                catch { }
                ScheduleColorSave();
            };

            var btnPickBg = new Button
            {
                Content = "🎨",
                Width = 32,
                Padding = new Thickness(0),
                Margin = new Thickness(6, 0, 0, 0),
                ToolTip = L.T("config.pickcolor.tooltip")
            };
            btnPickBg.Click += (s, e) =>
            {
                var dlg = new ColorPickerDialog(_profileManager, txtBgColor.Text, this);
                if (dlg.ShowDialog() == true && dlg.ResultHex != null)
                    txtBgColor.Text = dlg.ResultHex;
            };

            DockPanel.SetDock(previewBg, Dock.Right);
            DockPanel.SetDock(btnPickBg, Dock.Right);
            rowBg.Children.Add(previewBg);
            rowBg.Children.Add(btnPickBg);
            rowBg.Children.Add(txtBgColor);
            colorBgPanel.Children.Add(rowBg);

            var colorBorderPanel = new StackPanel();
            colorBorderPanel.Children.Add(MakeFieldLabel(L.T("config.bordercolor")));
            var rowBorder = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
            var previewBorder = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1),
                BorderBrush = (SolidColorBrush)FindResource("BorderMedium"),
                Margin = new Thickness(6, 0, 0, 0)
            };
            try
            {
                if (!string.IsNullOrEmpty(_editingBinding.BorderColor))
                    previewBorder.Background = new SolidColorBrush(
                        (Color)ColorConverter.ConvertFromString(_editingBinding.BorderColor));
                else
                    previewBorder.Background = (SolidColorBrush)FindResource("BgPanel");
            }
            catch { previewBorder.Background = (SolidColorBrush)FindResource("BgPanel"); }

            var txtBorderColor = new TextBox
            {
                Text = _editingBinding.BorderColor ?? "",
                Width = double.NaN
            };
            txtBorderColor.TextChanged += (s, e) =>
            {
                if (_editingBinding == null || _selectedHid == null) return;
                if (_isResettingColor) return;

                _editingBinding.BorderColor = string.IsNullOrEmpty(txtBorderColor.Text) ? null : txtBorderColor.Text;
                try
                {
                    if (!string.IsNullOrEmpty(txtBorderColor.Text))
                    {
                        var color = (Color)ColorConverter.ConvertFromString(txtBorderColor.Text);
                        previewBorder.Background = new SolidColorBrush(color);
                        if (_keyMap.TryGetValue(_selectedHid.Value, out var pair3))
                        {
                            var (btn3, _) = pair3;
                            btn3.BorderBrush = new SolidColorBrush(color);
                        }
                    }
                    else
                    {
                        previewBorder.Background = (SolidColorBrush)FindResource("BgPanel");
                        if (_keyMap.TryGetValue(_selectedHid.Value, out var pair4))
                        {
                            var (btn4, lbl4) = pair4;
                            ApplyKeyColor(btn4, lbl4, _editingBinding);
                        }
                    }
                }
                catch { }
                ScheduleColorSave();
            };

            var btnPickBorder = new Button
            {
                Content = "🎨",
                Width = 32,
                Padding = new Thickness(0),
                Margin = new Thickness(6, 0, 0, 0),
                ToolTip = L.T("config.pickcolor.tooltip")
            };
            btnPickBorder.Click += (s, e) =>
            {
                var dlg = new ColorPickerDialog(_profileManager, txtBorderColor.Text, this);
                if (dlg.ShowDialog() == true && dlg.ResultHex != null)
                    txtBorderColor.Text = dlg.ResultHex;
            };

            DockPanel.SetDock(previewBorder, Dock.Right);
            DockPanel.SetDock(btnPickBorder, Dock.Right);
            rowBorder.Children.Add(previewBorder);
            rowBorder.Children.Add(btnPickBorder);
            rowBorder.Children.Add(txtBorderColor);
            colorBorderPanel.Children.Add(rowBorder);

            var btnResetColor = new Button
            {
                Content = L.T("config.resetcolor"),
                Style = (Style)FindResource("ToolbarButtonStyle"),
                Margin = new Thickness(0, 6, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            btnResetColor.Click += (s, e) =>
            {
                if (_editingBinding == null || _selectedHid == null) return;

                _isResettingColor = true;

                _editingBinding.KeyColor = null;
                _editingBinding.BorderColor = null;
                txtBgColor.Text = "";
                txtBorderColor.Text = "";
                previewBg.Background = (SolidColorBrush)FindResource("BgPanel");
                previewBorder.Background = (SolidColorBrush)FindResource("BgPanel");

                _isResettingColor = false;

                if (_keyMap.TryGetValue(_selectedHid.Value, out var pair5))
                {
                    var (btn5, lbl5) = pair5;
                    ApplyKeyColor(btn5, lbl5, _editingBinding);
                }

                _profileManager.SaveProfile(_profileManager.GetActiveProfile());
            };

            DockPanel.SetDock(colorBgPanel, Dock.Left);
            colorRow.Children.Add(colorBgPanel);
            colorRow.Children.Add(colorBorderPanel);
            ConfigPanelContent.Children.Add(colorRow);
            ConfigPanelContent.Children.Add(btnResetColor);
            ConfigPanelContent.Children.Add(new Border { Height = 8 });

            var tabRow = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            tabRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            tabRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _btnTabShort = MakeTabButton(L.T("config.tab.short"), _activeTab == 0);
            _btnTabLong = MakeTabButton(L.T("config.tab.long"), _activeTab == 1);

            Grid.SetColumn(_btnTabShort, 0);
            Grid.SetColumn(_btnTabLong, 1);

            _btnTabShort.Click += (s, e) => SwitchConfigTab(0);
            _btnTabLong.Click += (s, e) => SwitchConfigTab(1);

            tabRow.Children.Add(_btnTabShort);
            tabRow.Children.Add(_btnTabLong);
            ConfigPanelContent.Children.Add(tabRow);

            _tabContentContainer = new StackPanel();
            ConfigPanelContent.Children.Add(_tabContentContainer);
            RenderActiveTabContent();

            ConfigPanelContent.Children.Add(new Border { Height = 12 });

            var btnSave = new Button
            {
                Content = L.T("config.savebinding"),
                Style = (Style)FindResource("AccentButtonStyle"),
                Margin = new Thickness(0, 0, 0, 6),
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            btnSave.Click += BtnSave_Click;
            ConfigPanelContent.Children.Add(btnSave);

            var btnClear = new Button
            {
                Content = L.T("config.clearbinding"),
                Style = (Style)FindResource("DangerButtonStyle"),
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            btnClear.Click += BtnClearKey_Click;
            ConfigPanelContent.Children.Add(btnClear);
        }

        private void ScheduleColorSave()
        {
            _colorSaveTimer?.Stop();
            if (_colorSaveTimer == null)
            {
                _colorSaveTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
                _colorSaveTimer.Tick += (_, __) =>
                {
                    _colorSaveTimer.Stop();
                    _profileManager.SaveProfile(_profileManager.GetActiveProfile());
                };
            }
            _colorSaveTimer.Start();
        }

        private void SwitchConfigTab(int tabIndex)
        {
            if (_activeTab == tabIndex) return;
            _activeTab = tabIndex;
            if (_btnTabShort != null) ApplyTabButtonStyle(_btnTabShort, _activeTab == 0);
            if (_btnTabLong != null) ApplyTabButtonStyle(_btnTabLong, _activeTab == 1);
            RenderActiveTabContent();
        }

        private void RenderActiveTabContent()
        {
            if (_tabContentContainer == null || _editingBinding == null) return;
            _tabContentContainer.Children.Clear();
            if (_activeTab == 0)
                RenderShortPressTab(_tabContentContainer);
            else
                RenderLongPressTab(_tabContentContainer);
        }

        private void RenderShortPressTab(StackPanel container)
        {
            if (_editingBinding == null) return;

            _editingBinding.ShortPress ??= new ShortPressConfig
            {
                Mode = ShortPressMode.Once,
                LoopIntervalMs = 100,
                Sequence = new List<MacroEntity>()
            };

            var sp = _editingBinding.ShortPress;

            container.Children.Add(MakeFieldLabel(L.T("config.mode")));
            var cmbMode = new ComboBox
            {
                Margin = new Thickness(0, 4, 0, 8),
                ItemsSource = new[] { L.T("config.mode.once"), L.T("config.mode.toggle") },
                SelectedIndex = (int)sp.Mode
            };

            var loopPanel = new StackPanel
            {
                Visibility = sp.Mode == ShortPressMode.Toggle
                    ? Visibility.Visible : Visibility.Collapsed
            };
            loopPanel.Children.Add(MakeFieldLabel(L.T("config.loopinterval")));
            var txtLoop = new TextBox
            {
                Text = sp.LoopIntervalMs.ToString(),
                Margin = new Thickness(0, 4, 0, 8)
            };
            txtLoop.TextChanged += (s, e) =>
            {
                if (int.TryParse(txtLoop.Text, out int v)) sp.LoopIntervalMs = v;
            };
            loopPanel.Children.Add(txtLoop);

            cmbMode.SelectionChanged += (s, e) =>
            {
                sp.Mode = (ShortPressMode)cmbMode.SelectedIndex;
                loopPanel.Visibility = sp.Mode == ShortPressMode.Toggle
                    ? Visibility.Visible : Visibility.Collapsed;
            };
            container.Children.Add(cmbMode);
            container.Children.Add(loopPanel);

            container.Children.Add(MakeDivider(L.T("config.macrosequence")));
            var seqPanel = new StackPanel();
            RenderSequence(sp.Sequence, seqPanel, isShortPress: true);
            container.Children.Add(seqPanel);
            container.Children.Add(
                MakeAddButtons(sp.Sequence, seqPanel, isShortPress: true));
        }

        private void RenderLongPressTab(StackPanel container)
        {
            if (_editingBinding == null) return;

            bool hasLong = _editingBinding.LongPress != null;
            var chkEnable = new CheckBox
            {
                Content = L.T("config.enablelongpress"),
                IsChecked = hasLong,
                Margin = new Thickness(0, 0, 0, 12)
            };

            var detailPanel = new StackPanel
            {
                Visibility = hasLong ? Visibility.Visible : Visibility.Collapsed
            };

            chkEnable.Checked += (s, e) =>
            {
                _editingBinding!.LongPress = new LongPressConfig
                {
                    Mode = LongPressMode.Once,
                    ThresholdMs = 400,
                    LoopIntervalMs = 100,
                    Sequence = new List<MacroEntity>()
                };
                detailPanel.Visibility = Visibility.Visible;
                RenderLongPressDetail(detailPanel);
            };
            chkEnable.Unchecked += (s, e) =>
            {
                _editingBinding!.LongPress = null;
                detailPanel.Visibility = Visibility.Collapsed;
                detailPanel.Children.Clear();
            };

            container.Children.Add(chkEnable);
            container.Children.Add(detailPanel);

            if (hasLong) RenderLongPressDetail(detailPanel);
        }

        private void RenderLongPressDetail(StackPanel panel)
        {
            panel.Children.Clear();
            if (_editingBinding?.LongPress == null) return;
            var lp = _editingBinding.LongPress;

            panel.Children.Add(MakeFieldLabel(L.T("config.longpressthreshold")));
            var txtThreshold = new TextBox
            {
                Text = lp.ThresholdMs.ToString(),
                Margin = new Thickness(0, 4, 0, 8)
            };
            txtThreshold.TextChanged += (s, e) =>
            {
                if (int.TryParse(txtThreshold.Text, out int v)) lp.ThresholdMs = v;
            };
            panel.Children.Add(txtThreshold);

            panel.Children.Add(MakeFieldLabel(L.T("config.mode")));
            var cmbMode = new ComboBox
            {
                Margin = new Thickness(0, 4, 0, 8),
                ItemsSource = new[] { L.T("config.mode.once"), L.T("config.mode.hold") },
                SelectedIndex = (int)lp.Mode
            };

            var loopPanel = new StackPanel
            {
                Visibility = lp.Mode == LongPressMode.Hold
                    ? Visibility.Visible : Visibility.Collapsed
            };
            loopPanel.Children.Add(MakeFieldLabel(L.T("config.loopinterval")));
            var txtLoop = new TextBox
            {
                Text = lp.LoopIntervalMs.ToString(),
                Margin = new Thickness(0, 4, 0, 8)
            };
            txtLoop.TextChanged += (s, e) =>
            {
                if (int.TryParse(txtLoop.Text, out int v)) lp.LoopIntervalMs = v;
            };
            loopPanel.Children.Add(txtLoop);

            cmbMode.SelectionChanged += (s, e) =>
            {
                lp.Mode = (LongPressMode)cmbMode.SelectedIndex;
                loopPanel.Visibility = lp.Mode == LongPressMode.Hold
                    ? Visibility.Visible : Visibility.Collapsed;
            };
            panel.Children.Add(cmbMode);
            panel.Children.Add(loopPanel);

            panel.Children.Add(MakeDivider(L.T("config.macrosequence")));
            var seqPanel = new StackPanel();
            RenderSequence(lp.Sequence, seqPanel, isShortPress: false);
            panel.Children.Add(seqPanel);
            panel.Children.Add(MakeAddButtons(lp.Sequence, seqPanel, isShortPress: false));
        }


        private void CommitEditingBinding(bool announceLog)
        {
            if (_editingBinding == null || !_selectedHid.HasValue) return;

            var profile = _profileManager.GetActiveProfile();
            profile.GetActiveBindings()[_selectedHid.Value] = _editingBinding;
            _profileManager.SaveProfile(profile);
            RefreshKeyVisuals(profile);

            if (announceLog)
                AppendLog(L.F("log.savedbinding", HidKeyMap.GetName(_selectedHid.Value), _editingBinding.Label));
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
            => CommitEditingBinding(announceLog: true);


        private void BtnClearKey_Click(object sender, RoutedEventArgs e)
        {
            if (!_selectedHid.HasValue) return;

            var profile = _profileManager.GetActiveProfile();
            profile.GetActiveBindings().Remove(_selectedHid.Value);
            _profileManager.SaveProfile(profile);

            if (_keyMap.TryGetValue(_selectedHid.Value, out var pair))
            {
                pair.btn.Tag = "unassigned";
                pair.lbl.Text = string.Empty;
            }

            _editingBinding = new KeyBindingV2
            {
                HidId = _selectedHid.Value,
                Label = string.Empty,
                IsActive = true,
                ShortPress = new ShortPressConfig
                {
                    Mode = ShortPressMode.Once,
                    LoopIntervalMs = 100,
                    Sequence = new List<MacroEntity>()
                },
                LongPress = null
            };

            RenderConfigPanel();
            AppendLog(L.F("log.clearedbinding", HidKeyMap.GetName(_selectedHid.Value), _selectedHid.Value));
        }

        private Button MakeIconButton(string icon, string colorKey)
        {
            return new Button
            {
                Content = icon,
                Style = (Style)FindResource("ToolbarButtonStyle"),
                Foreground = (SolidColorBrush)FindResource(colorKey),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(4),
                FontSize = 12,
                MinWidth = 24,
                Margin = new Thickness(2, 0, 0, 0)
            };
        }

        private Button MakeTabButton(string text, bool isActive)
        {
            var btn = new Button
            {
                Content = text,
                Style = (Style)FindResource("ToolbarButtonStyle"),
                Padding = new Thickness(0, 8, 0, 8),
                HorizontalContentAlignment = HorizontalAlignment.Center
            };
            ApplyTabButtonStyle(btn, isActive);
            return btn;
        }

        private void ApplyTabButtonStyle(Button btn, bool isActive)
        {
            btn.Background = isActive
                ? (SolidColorBrush)FindResource("AccentBlueBg")
                : (SolidColorBrush)FindResource("BgPanel");
            btn.Foreground = isActive
                ? (SolidColorBrush)FindResource("AccentBlue")
                : (SolidColorBrush)FindResource("TextSecondary");
            btn.BorderBrush = isActive
                ? (SolidColorBrush)FindResource("AccentBlue")
                : (SolidColorBrush)FindResource("BorderLight");
            btn.BorderThickness = new Thickness(0, 0, 0, isActive ? 2 : 0);
            btn.FontWeight = isActive ? FontWeights.SemiBold : FontWeights.Normal;
        }

        private TextBlock MakeFieldLabel(string text) => new TextBlock
        {
            Text = text,
            FontSize = 11,
            Foreground = (SolidColorBrush)FindResource("TextSecondary"),
            Margin = new Thickness(0, 0, 0, 2)
        };

        private UIElement MakeDivider(string title)
        {
            var panel = new DockPanel { Margin = new Thickness(0, 8, 0, 8) };
            var lbl = new TextBlock
            {
                Text = title,
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = (SolidColorBrush)FindResource("TextHint"),
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            var line = new Border
            {
                Height = 1,
                Background = (SolidColorBrush)FindResource("BorderLight"),
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(lbl, Dock.Left);
            panel.Children.Add(lbl);
            panel.Children.Add(line);
            return panel;
        }

    }
}
