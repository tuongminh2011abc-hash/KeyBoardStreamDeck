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

using WinFormsNotifyIcon = System.Windows.Forms.NotifyIcon;
using WinFormsContextMenu = System.Windows.Forms.ContextMenuStrip;
using WinFormsMenuItem = System.Windows.Forms.ToolStripMenuItem;
using WinFormsSeparator = System.Windows.Forms.ToolStripSeparator;
using WinFormsSystemIcons = System.Drawing.SystemIcons;
using Button = System.Windows.Controls.Button;
using Color = System.Windows.Media.Color;

namespace KeyboardStreamDeck
{
    public partial class MainWindow : Window
    {

        private readonly DeviceConnectionService _deviceService = new();
        private bool _realClose = false;

        private ProfileManager _profileManager = new();

        private MacroExecutionEngine _execEngine = new();

        private MacroLibraryManager _macroLibrary = new();

        private readonly KeyboardStreamDeck.Plugins.PluginLoader _pluginLoader = new();
        private readonly ActiveWindowWatcher _windowWatcher = new();
        private HudOverlayWindow? _hudOverlay;
        private MiniDeckWindow? _miniDeck;
        private FloatingTimerWindow? _floatingTimer;
        private string? _autoSwitchedFromProfileId = null;
        private readonly HashSet<byte> _activeToggleHids = new();
        private KeyBindingV2? _copiedKeyBinding = null;
        private System.Windows.Point _dragStartPoint;
        private byte? _dragSourceHid = null;

        private WinFormsNotifyIcon? _trayIcon;

        private const int WM_DEVICECHANGE = 0x0219;
        private const int DBT_DEVICEARRIVAL = 0x8000;
        private const int DBT_DEVICEREMOVECOMPLETE = 0x8004;

        private Dictionary<byte, (Button btn, TextBlock lbl)> _keyMap = new();
        private static readonly Dictionary<string, System.Windows.Media.Imaging.BitmapImage> _iconCache =
            new(StringComparer.OrdinalIgnoreCase);

        private ContextMenu? _keyContextMenu = null;
        private byte? _contextMenuTargetHid = null;

        private byte? _selectedHid = null;
        private KeyBindingV2? _editingBinding = null;

        private readonly HashSet<MacroEntity> _selectedEntities = new();
        private int _activeTab = 0;
        private StackPanel? _tabContentContainer = null;
        private Button? _btnTabShort = null;
        private Button? _btnTabLong = null;

        private MacroEntity? _clipboard = null;

        private readonly KeyBindingUndoManager _undoManager = new();
        private System.Windows.Threading.DispatcherTimer? _colorSaveTimer = null;
        private readonly System.Text.StringBuilder _rawReportSb = new(128);

        private bool _profileDirty = false;
        private System.Windows.Threading.DispatcherTimer? _dirtySaveTimer;


        private bool _isResizing = false;
        private bool _isResettingColor = false;
        private double _resizeStartX = 0;
        private double _resizeStartWidth = 0;
        private const double PANEL_MIN_WIDTH = 300;
        private const double PANEL_MAX_WIDTH = 700;

        private const int MAX_LOG = 300;

        public MainWindow()
        {
            InitializeComponent();
            SetWindowIcon();
            BuildKeyMap();
            BuildTrayIcon();

            _macroLibrary.Load();
            _execEngine.LibraryManager = _macroLibrary;

            _pluginLoader.LoadPlugins();
            _execEngine.PluginLoader = _pluginLoader;

            _execEngine.StepExecuted += (s, msg) => AppendLog(msg);
            _execEngine.EngineError += (s, msg) => AppendLog($"⚠ {msg}");
            _execEngine.ToggleStateChanged += OnToggleStateChanged;
            _execEngine.PageSwitchRequested += OnPageSwitchRequested;
            _execEngine.ProfileSwitchRequested += OnProfileSwitchRequested;
            _execEngine.FolderRequested += OnFolderRequested;
            _execEngine.HudNotificationRequested += (_, n) =>
                Dispatcher.BeginInvoke(() => ShowHud(n.Title, n.Subtitle, n.Icon));
            _execEngine.TimerStarted += (_, t) =>
            {
                if (!t.ShowFloating) return;
                Dispatcher.BeginInvoke(() =>
                {
                    _floatingTimer ??= new FloatingTimerWindow();
                    _floatingTimer.AddOrStartTimer(t.TimerId, t.Label, t.TotalSeconds);
                });
            };
            _execEngine.TimerTicked += (_, t) =>
                Dispatcher.BeginInvoke(() => _floatingTimer?.UpdateTimer(t.TimerId, t.RemainingSeconds));
            _execEngine.TimerFinished += (_, t) =>
                Dispatcher.BeginInvoke(() => _floatingTimer?.FinishTimer(t.TimerId, t.Cancelled));
            _execEngine.KeyToggleVisualChanged += OnKeyToggleVisualChanged;

            _windowWatcher.ForegroundProcessChanged += OnForegroundProcessChanged;

            _deviceService.StatusChanged += (s, msg) => AppendLog(msg);
            _deviceService.RawReportReceived += OnRawReport;
            _deviceService.KeyDown += OnHidKeyDown;
            _deviceService.KeyUp += OnHidKeyUp;
            _deviceService.LongPressTriggered += OnLongPressTriggered;

            this.Loaded += MainWindow_Loaded;
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            _profileManager.Initialize();
            ThemeService.ApplyTheme(_profileManager.Settings.ThemeId);
            L.SetLanguage(_profileManager.Settings.Language == "vi" ? AppLanguage.Vietnamese : AppLanguage.English);
            ApplyStaticUiText();
            PopulateProfileComboBox();
            PopulateLayoutComboBox();
            BuildKeyMap();
            RefreshKeyVisuals(_profileManager.GetActiveProfile());
            UpdateAutoStartButton();
            UpdateAutoSwitchUi();
            UpdatePageBarUi();
            if (_profileManager.Settings.AutoSwitchProfile)
                _windowWatcher.Start();
            this.Closing += MainWindow_Closing;
            this.PreviewKeyDown += MainWindow_PreviewKeyDown;

            // Kết nối thiết bị ngay khi nạp xong, không trì hoãn Background priority
            Dispatcher.InvokeAsync(DoConnect);
        }

        // Áp dụng lại toàn bộ text tĩnh trên toolbar chính theo ngôn ngữ hiện tại
        private void ApplyStaticUiText()
        {
            BtnConnect.Content = L.T(_deviceService.IsConnected ? "btn.disconnect" : "btn.connect");
            BtnConfig.Content = L.T("btn.config");
            BtnAutoStart.Content = L.T(AutoStartService.IsAutoStartEnabled() ? "btn.autostart.on" : "btn.autostart.off");
            BtnTheme.Content = $"🎨  {ThemeService.GetTheme(_profileManager.Settings.ThemeId).Name}";
            BtnTheme.ToolTip = L.Pick("Change UI theme", "Đổi chủ đề giao diện");
            BtnLanguage.Content = L.CurrentLanguage == AppLanguage.English ? "🌐  VI" : "🌐  EN";
            BtnSettings.Content = L.T("btn.settings");
            BtnMacroLibrary.Content = L.T("btn.macrolibrary");
            BtnGuide.Content = L.Pick("ℹ  Guide", "ℹ  Thông tin");
            BtnGuide.ToolTip = L.Pick("Feature guide & documentation", "Thông tin & hướng dẫn toàn bộ tính năng");
            BtnStopToggle.Content = L.T("banner.stop");
            TxtLogTitle.Text = L.T("log.title");
            BtnClearLog.Content = L.T("log.clear");
            if (_deviceService.IsConnected)
                TxtStatus.Text = L.T("status.active");
            else if (TxtStatus.Text.StartsWith("🔴"))
                TxtStatus.Text = L.T("status.failed");
            else
                TxtStatus.Text = L.T("status.connecting");
            BtnAddProfile.ToolTip = L.T("btn.addprofile.tooltip");
            BtnRenameProfile.ToolTip = L.T("btn.renameprofile.tooltip");
            BtnDeleteProfile.ToolTip = L.T("btn.deleteprofile.tooltip");
            BtnExportProfile.ToolTip = L.T("btn.exportprofile.tooltip");
            BtnImportProfile.ToolTip = L.T("btn.importprofile.tooltip");
            CmbLayout.ToolTip = L.T("cmb.layout.tooltip");
            UpdateAutoSwitchUi();
            if (TxtLastKey.Text.StartsWith("Last key:") || TxtLastKey.Text.StartsWith("Phím vừa nhấn:"))
                TxtLastKey.Text = L.T("lastkey.none");
        }

        private void BtnLanguage_Click(object sender, RoutedEventArgs e)
        {
            L.Toggle();
            _profileManager.Settings.Language = L.CurrentLanguage == AppLanguage.Vietnamese ? "vi" : "en";
            _profileManager.SaveSettings();

            ApplyStaticUiText();
            PopulateLayoutComboBox();
            RefreshKeyVisuals(_profileManager.GetActiveProfile());
            if (_selectedHid.HasValue)
                RenderConfigPanel();
            if (_macroLibraryInitialized)
                MacroLibraryPanel.Initialize(_macroLibrary);

            AppendLog(L.F("log.language", L.CurrentLanguage == AppLanguage.Vietnamese ? "Tiếng Việt" : "English"));
        }

        private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            bool ctrl = Keyboard.Modifiers == ModifierKeys.Control;

            if (ctrl && e.Key == Key.N)
            {
                BtnAddProfile_Click(this, new RoutedEventArgs());
                e.Handled = true;
            }
            else if (ctrl && e.Key == Key.S)
            {
                if (_selectedHid.HasValue && ConfigPanelColumn.Width.Value >= PANEL_MIN_WIDTH)
                {
                    BtnSave_Click(this, new RoutedEventArgs());
                    e.Handled = true;
                }
            }
            else if (ctrl && e.Key == Key.E)
            {
                BtnExportProfile_Click(this, new RoutedEventArgs());
                e.Handled = true;
            }
            else if (ctrl && e.Key == Key.Z)
            {
                if (Keyboard.FocusedElement is TextBox) return;
                PerformUndo();
                e.Handled = true;
            }
            else if (ctrl && e.Key == Key.Y)
            {
                if (Keyboard.FocusedElement is TextBox) return;
                PerformRedo();
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                if (ConfigPanelColumn.Width.Value >= PANEL_MIN_WIDTH)
                {
                    CloseConfigPanel();
                    e.Handled = true;
                }
            }
        }

        private void SetWindowIcon()
        {
            try
            {
                string iconPath = System.IO.Path.Combine(
                    AppContext.BaseDirectory, "app_runtime_icon.ico");
                if (!System.IO.File.Exists(iconPath)) return;
                using var sysIcon = new System.Drawing.Icon(iconPath, 64, 64);
                this.Icon = System.Windows.Interop.Imaging
                    .CreateBitmapSourceFromHIcon(
                        sysIcon.Handle,
                        System.Windows.Int32Rect.Empty,
                        System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
            }
            catch { }
        }

        private bool _isPopulatingLayout = false;

        private void PopulateLayoutComboBox()
        {
            _isPopulatingLayout = true;
            try
            {
                bool isVi = L.CurrentLanguage == AppLanguage.Vietnamese;
                var layouts = KeyboardLayoutDefinitions.GetAvailableLayouts(isVi);
                CmbLayout.ItemsSource = layouts;
                string currentId = _profileManager.Settings.KeyboardLayout ?? "NavNumpad";
                var selected = System.Linq.Enumerable.FirstOrDefault(layouts, l => l.Id == currentId)
                            ?? layouts[0];
                CmbLayout.SelectedItem = selected;
            }
            finally
            {
                _isPopulatingLayout = false;
            }
        }

        private void CmbLayout_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isPopulatingLayout) return;
            if (CmbLayout.SelectedItem is not LayoutOption opt) return;

            if (_profileManager.Settings.KeyboardLayout == opt.Id) return;

            _profileManager.Settings.KeyboardLayout = opt.Id;
            _profileManager.SaveSettings();

            _iconCache.Clear();
            BuildKeyMap();
            RefreshKeyVisuals(_profileManager.GetActiveProfile());

            // Nếu phím đang chọn không thuộc layout mới thì đóng panel cấu hình
            if (_selectedHid.HasValue && !_keyMap.ContainsKey(_selectedHid.Value))
            {
                CloseConfigPanel();
            }

            AppendLog(L.F("log.layout.changed", opt.DisplayName));
        }

        private void BuildKeyMap()
        {
            string layoutId = _profileManager.Settings?.KeyboardLayout ?? "NavNumpad";
            var keyStyle = (Style)FindResource("NumKeyStyle");
            _keyMap = KeyboardLayoutDefinitions.RenderLayout(layoutId, KeyboardLayoutHost, keyStyle, NumKey_Click);

            foreach (var (hid, (btn, _)) in _keyMap)
            {
                AttachKeyInteractions(btn, hid);
            }
        }

        private void AttachKeyInteractions(Button btn, byte hid)
        {
            btn.PreviewMouseLeftButtonDown += (_, e) =>
            {
                _dragStartPoint = e.GetPosition(this);
                _dragSourceHid = hid;
            };

            btn.MouseMove += (_, e) =>
            {
                if (e.LeftButton != MouseButtonState.Pressed || _dragSourceHid != hid) return;
                var pos = e.GetPosition(this);
                if (Math.Abs(pos.X - _dragStartPoint.X) > 10 || Math.Abs(pos.Y - _dragStartPoint.Y) > 10)
                {
                    _dragSourceHid = null;
                    DragDrop.DoDragDrop(btn, new DataObject("HidKey", hid), DragDropEffects.Move);
                }
            };

            btn.DragOver += (_, e) =>
            {
                e.Effects = e.Data.GetDataPresent("HidKey") ? DragDropEffects.Move : DragDropEffects.None;
                e.Handled = true;
            };

            btn.Drop += (_, e) =>
            {
                if (!e.Data.GetDataPresent("HidKey")) return;
                byte srcHid = (byte)e.Data.GetData("HidKey");
                if (srcHid == hid) return;

                SwapKeyBindings(srcHid, hid);
                e.Handled = true;
            };

            btn.ContextMenu = GetOrCreateKeyContextMenu();
            btn.ContextMenuOpening += (_, _) => _contextMenuTargetHid = hid;
        }

        private ContextMenu GetOrCreateKeyContextMenu()
        {
            if (_keyContextMenu != null) return _keyContextMenu;

            var menu = new ContextMenu();
            var miCopy = new MenuItem { Header = "📋 Copy Key Binding" };
            miCopy.Click += (_, _) => { if (_contextMenuTargetHid is byte h) CopyKeyBinding(h); };

            var miPaste = new MenuItem { Header = "📥 Paste Key Binding" };
            miPaste.Click += (_, _) => { if (_contextMenuTargetHid is byte h) PasteKeyBinding(h); };

            var miClear = new MenuItem { Header = "🗑 Clear Key Binding" };
            miClear.Click += (_, _) => { if (_contextMenuTargetHid is byte h) ClearKeyBindingByHid(h); };

            menu.Items.Add(miCopy);
            menu.Items.Add(miPaste);
            menu.Items.Add(new Separator());
            menu.Items.Add(miClear);
            menu.Opened += (_, _) => miPaste.IsEnabled = _copiedKeyBinding != null;

            _keyContextMenu = menu;
            return _keyContextMenu;
        }

        private void SwapKeyBindings(byte srcHid, byte dstHid)
        {
            CommitEditingBinding(announceLog: false);
            var profile = _profileManager.GetActiveProfile();
            var bindings = profile.GetActiveBindings();

            bindings.TryGetValue(srcHid, out var srcVal);
            bindings.TryGetValue(dstHid, out var dstVal);

            if (srcVal != null)
            {
                srcVal.HidId = dstHid;
                bindings[dstHid] = srcVal;
            }
            else
            {
                bindings.Remove(dstHid);
            }

            if (dstVal != null)
            {
                dstVal.HidId = srcHid;
                bindings[srcHid] = dstVal;
            }
            else
            {
                bindings.Remove(srcHid);
            }

            _profileManager.SaveProfile(profile);
            RefreshKeyVisuals(profile);
            if (_selectedHid == srcHid || _selectedHid == dstHid)
                OpenConfigPanel(dstHid);
            AppendLog($"🔀 Swapped key {HidKeyMap.GetName(srcHid)} ↔ {HidKeyMap.GetName(dstHid)}");
        }

        private void CopyKeyBinding(byte hid)
        {
            CommitEditingBinding(announceLog: false);
            var profile = _profileManager.GetActiveProfile();
            if (!profile.GetActiveBindings().TryGetValue(hid, out var b)) return;
            string json = JsonSerializer.Serialize(b);
            _copiedKeyBinding = JsonSerializer.Deserialize<KeyBindingV2>(json);
            AppendLog($"📋 Copied binding from {HidKeyMap.GetName(hid)}");
        }

        private void PasteKeyBinding(byte hid)
        {
            if (_copiedKeyBinding == null) return;
            CommitEditingBinding(announceLog: false);
            var profile = _profileManager.GetActiveProfile();
            string json = JsonSerializer.Serialize(_copiedKeyBinding);
            var clone = JsonSerializer.Deserialize<KeyBindingV2>(json);
            if (clone == null) return;
            clone.HidId = hid;
            profile.GetActiveBindings()[hid] = clone;
            _profileManager.SaveProfile(profile);
            RefreshKeyVisuals(profile);
            if (_selectedHid == hid) OpenConfigPanel(hid);
            AppendLog($"📥 Pasted binding to {HidKeyMap.GetName(hid)}");
        }

        private void ClearKeyBindingByHid(byte hid)
        {
            var profile = _profileManager.GetActiveProfile();
            if (profile.GetActiveBindings().Remove(hid))
            {
                _profileManager.SaveProfile(profile);
                RefreshKeyVisuals(profile);
                if (_selectedHid == hid) OpenConfigPanel(hid);
                AppendLog($"🗑 Cleared {HidKeyMap.GetName(hid)}");
            }
        }

        private void ShowHud(string title, string subtitle, string icon = "⌨")
        {
            if (_hudOverlay == null)
                _hudOverlay = new HudOverlayWindow();
            _hudOverlay.ShowNotification(title, subtitle, icon);
        }

        private void BtnStopSound_Click(object sender, RoutedEventArgs e)
        {
            AudioSoundboardService.StopAll();
            AppendLog("🔇 Stopped all soundboard audio");
        }

        private void BtnGuide_Click(object sender, RoutedEventArgs e)
        {
            var guide = new FeatureGuideWindow(this);
            guide.ShowDialog();
        }

        private void BtnMiniDeck_Click(object sender, RoutedEventArgs e)
        {
            if (_miniDeck == null)
            {
                _miniDeck = new MiniDeckWindow();
                _miniDeck.BindSettings(_profileManager.Settings, () => _profileManager.SaveSettings());
                _miniDeck.PageSwitchClicked += delta =>
                {
                    var profile = _profileManager.GetActiveProfile();
                    SwitchPage(profile.CurrentPageIndex + delta, showHud: true);
                };
                _miniDeck.FolderBackClicked += () => BtnFolderBack_Click(this, new RoutedEventArgs());
                _miniDeck.ResetCountsClicked += () =>
                {
                    var profile = _profileManager.GetActiveProfile();
                    foreach (var b in profile.GetActiveBindings().Values)
                        b.PressCount = 0;
                    _profileManager.SaveProfile(profile);
                    _miniDeck?.Refresh(profile, _activeToggleHids);
                    AppendLog("↺ Reset press counts on current page");
                };
                _miniDeck.VirtualKeyPressed += hid =>
                {
                    var profile = _profileManager.GetActiveProfile();
                    if (profile.GetActiveBindings().TryGetValue(hid, out var v2) && v2.IsActive)
                    {
                        v2.PressCount++;
                        _profileManager.SaveProfile(profile);
                        string label = string.IsNullOrEmpty(v2.Label) ? HidKeyMap.GetName(hid) : v2.Label;
                        _execEngine.OnShortPress(hid, v2.ShortPress, label);
                        FlashKey(hid);
                        _miniDeck?.UpdateKeyCount(hid, v2.PressCount);
                        _miniDeck?.FlashKey(hid);
                    }
                };
            }

            if (_miniDeck.IsVisible)
            {
                _miniDeck.Hide();
            }
            else
            {
                _miniDeck.Refresh(_profileManager.GetActiveProfile(), _activeToggleHids);
                _miniDeck.Show();
            }
        }

        private void RefreshKeyVisuals(MacroProfile profile)
        {
            foreach (var (hid, (btn, lbl)) in _keyMap)
            {
                if (profile.GetActiveBindings().TryGetValue(hid, out var v2))
                {
                    bool isToggled = _activeToggleHids.Contains(hid);
                    bool hasContent = (v2.ShortPress?.Sequence.Count ?? 0) > 0
                                   || (v2.LongPress?.Sequence.Count ?? 0) > 0;
                    btn.Tag = v2.IsActive
                               ? (isToggled ? "active" : (hasContent ? "assigned" : "unassigned"))
                               : "inactive";

                    string activeLbl = isToggled && !string.IsNullOrWhiteSpace(v2.ToggleActiveLabel)
                        ? v2.ToggleActiveLabel!
                        : v2.Label;

                    string baseLabel = string.IsNullOrEmpty(activeLbl)
                               ? (hasContent ? "" : string.Empty)
                               : activeLbl;

                    btn.Opacity = v2.IsActive ? 1.0 : 0.4;
                    lbl.Text = v2.IsActive
                        ? baseLabel
                        : ("" + (string.IsNullOrEmpty(baseLabel) ? "" : " " + baseLabel));

                    string? iconPath = isToggled && !string.IsNullOrWhiteSpace(v2.ToggleActiveIconPath)
                        ? v2.ToggleActiveIconPath
                        : v2.IconPath;
                    ApplyKeyIcon(btn, iconPath);
                    ApplyKeyColor(btn, lbl, v2, isToggled);
                    continue;
                }

                ApplyKeyIcon(btn, null);
                bool assignedOld = profile.Bindings.TryGetValue(hid, out var old)
                                   && old.ShortPressAction != null;
                btn.Tag = assignedOld ? "assigned" : "unassigned";
                btn.Opacity = 1.0;
                lbl.Text = assignedOld
                    ? (string.IsNullOrEmpty(old!.Label) ? "" : old.Label)
                    : string.Empty;
            }

            if (_miniDeck != null && _miniDeck.IsVisible)
                _miniDeck.Refresh(profile, _activeToggleHids);
        }

        private static void ApplyKeyIcon(Button btn, string? iconPath)
        {
            if (btn.Content is not StackPanel panel) return;
            System.Windows.Controls.Image? img = null;
            TextBlock? txt = null;
            foreach (var child in panel.Children)
            {
                if (child is System.Windows.Controls.Image i && i.Name == "KeyIconImg") img = i;
                else if (child is TextBlock t && t.Name == "KeyIconTxt") txt = t;
            }
            if (img == null || txt == null) return;

            if (string.IsNullOrWhiteSpace(iconPath))
            {
                img.Visibility = Visibility.Collapsed;
                img.Source = null;
                txt.Visibility = Visibility.Collapsed;
                txt.Text = string.Empty;
                return;
            }

            if (File.Exists(iconPath))
            {
                try
                {
                    string fullPath = Path.GetFullPath(iconPath);
                    if (!_iconCache.TryGetValue(fullPath, out var bmp))
                    {
                        bmp = new System.Windows.Media.Imaging.BitmapImage();
                        bmp.BeginInit();
                        bmp.UriSource = new Uri(fullPath, UriKind.Absolute);
                        bmp.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                        bmp.EndInit();
                        bmp.Freeze();
                        _iconCache[fullPath] = bmp;
                    }
                    img.Source = bmp;
                    img.Visibility = Visibility.Visible;
                    txt.Visibility = Visibility.Collapsed;
                    return;
                }
                catch { }
            }

            img.Visibility = Visibility.Collapsed;
            img.Source = null;
            txt.Text = iconPath;
            txt.Visibility = Visibility.Visible;
        }

        private async void FlashKey(byte hid)
        {
            if (!_keyMap.TryGetValue(hid, out var pair)) return;
            var (btn, _) = pair;
            string prevTag = btn.Tag?.ToString() ?? "unassigned";
            btn.Tag = "active";
            await System.Threading.Tasks.Task.Delay(180);
            if (btn.Tag?.ToString() == "active")
                btn.Tag = prevTag;
        }

        public void ResizeGrip_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed) return;
            _isResizing = true;
            _resizeStartX = e.GetPosition(this).X;
            _resizeStartWidth = ConfigPanelColumn.Width.Value;
            (sender as UIElement)?.CaptureMouse();
            e.Handled = true;
        }

        public void ResizeGrip_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isResizing) return;
            double delta = _resizeStartX - e.GetPosition(this).X;
            double newWidth = Math.Max(PANEL_MIN_WIDTH,
                             Math.Min(PANEL_MAX_WIDTH, _resizeStartWidth + delta));
            ConfigPanelColumn.Width = new GridLength(newWidth);
        }

        public void ResizeGrip_MouseUp(object sender, MouseButtonEventArgs e)
        {
            _isResizing = false;
            (sender as UIElement)?.ReleaseMouseCapture();
        }

        private void NumKey_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn) return;
            if (btn.DataContext is not byte hid) return;
            OpenConfigPanel(hid);
        }

        private void BtnConfig_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedHid.HasValue) OpenConfigPanel(_selectedHid.Value);
            else AppendLog(L.T("log.hint.selectkey"));
        }

        private void ApplyKeyColor(Button btn, TextBlock lbl, KeyBindingV2 binding, bool isToggled = false)
        {
            string? bgHex = isToggled && !string.IsNullOrWhiteSpace(binding.ToggleActiveKeyColor)
                ? binding.ToggleActiveKeyColor
                : binding.KeyColor;

            if (!string.IsNullOrEmpty(bgHex))
            {
                try
                {
                    var bg = (Color)ColorConverter.ConvertFromString(bgHex);
                    btn.Background = new SolidColorBrush(bg);

                    var textColor = GetContrastColor(bg);
                    lbl.Foreground = new SolidColorBrush(textColor);
                }
                catch { }
            }
            else
            {
                btn.ClearValue(Button.BackgroundProperty);
                lbl.ClearValue(TextBlock.ForegroundProperty);
            }

            string? borderHex = isToggled && !string.IsNullOrWhiteSpace(binding.ToggleActiveBorderColor)
                ? binding.ToggleActiveBorderColor
                : binding.BorderColor;

            if (!string.IsNullOrEmpty(borderHex))
            {
                try
                {
                    var border = (Color)ColorConverter.ConvertFromString(borderHex);
                    btn.BorderBrush = new SolidColorBrush(border);
                }
                catch { }
            }
            else
            {
                btn.ClearValue(Button.BorderBrushProperty);
            }
        }

        private static Color GetContrastColor(Color background)
        {

            double r = SRGBToLinear(background.R / 255.0);
            double g = SRGBToLinear(background.G / 255.0);
            double b = SRGBToLinear(background.B / 255.0);

            double luminance = 0.2126 * r + 0.7152 * g + 0.0722 * b;

            if (luminance > 0.35)
            {

                byte dr = (byte)Math.Max(0, background.R - 80);
                byte dg = (byte)Math.Max(0, background.G - 80);
                byte db = (byte)Math.Max(0, background.B - 80);
                return Color.FromRgb(dr, dg, db);
            }
            else
            {

                byte lr = (byte)Math.Min(255, background.R + 120);
                byte lg = (byte)Math.Min(255, background.G + 120);
                byte lb = (byte)Math.Min(255, background.B + 120);
                return Color.FromRgb(lr, lg, lb);
            }
        }

        private static double SRGBToLinear(double c)
        {
            return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }
        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            var source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            source?.AddHook(WndProc);
        }

        private System.IntPtr WndProc(System.IntPtr hwnd, int msg, System.IntPtr wParam, System.IntPtr lParam, ref bool handled)
        {
            if (msg == WM_DEVICECHANGE)
            {
                int wp = wParam.ToInt32();
                if (wp == DBT_DEVICEREMOVECOMPLETE && _deviceService.IsConnected)
                {
                    AppendLog(L.T("log.deviceunplugged"));
                    Dispatcher.Invoke(DoDisconnect);
                }
                else if (wp == DBT_DEVICEARRIVAL && !_deviceService.IsConnected)
                {
                    AppendLog(L.T("log.devicedetected"));
                    System.Threading.Tasks.Task.Delay(1500).ContinueWith(_ =>
                        Dispatcher.Invoke(() =>
                        {
                            if (!_deviceService.IsConnected) DoConnect();
                        }));
                }
            }
            return System.IntPtr.Zero;
        }

        private void BuildTrayIcon()
        {
            var menu = new WinFormsContextMenu();
            var itemShow = new WinFormsMenuItem("Show Main Window");
            itemShow.Click += (s, e) => Dispatcher.Invoke(ShowMainWindow);
            var itemConnect = new WinFormsMenuItem("Connect");
            itemConnect.Click += (s, e) =>
                Dispatcher.Invoke(() => { if (!_deviceService.IsConnected) DoConnect(); });
            var itemDisconnect = new WinFormsMenuItem("Disconnect");
            itemDisconnect.Click += (s, e) => Dispatcher.Invoke(DoDisconnect);
            var itemExit = new WinFormsMenuItem("Exit");
            itemExit.Click += (s, e) =>
            {
                _realClose = true;
                Dispatcher.Invoke(() => System.Windows.Application.Current.Shutdown());
            };
            menu.Items.Add(itemShow);
            menu.Items.Add(itemConnect);
            menu.Items.Add(itemDisconnect);
            menu.Items.Add(new WinFormsSeparator());
            menu.Items.Add(itemExit);

            System.Drawing.Icon trayImg;
            try
            {
                string p = System.IO.Path.Combine(AppContext.BaseDirectory, "app_runtime_icon.ico");
                trayImg = System.IO.File.Exists(p)
                    ? new System.Drawing.Icon(p, 32, 32)
                    : WinFormsSystemIcons.Application;
            }
            catch { trayImg = WinFormsSystemIcons.Application; }

            _trayIcon = new WinFormsNotifyIcon
            {
                Text = "KeyboardStreamDeck",
                Icon = trayImg,
                ContextMenuStrip = menu,
                Visible = true
            };
            _trayIcon.DoubleClick += (s, e) => Dispatcher.Invoke(ShowMainWindow);
        }

        private void ShowMainWindow()
        {
            Show(); WindowState = WindowState.Normal; Activate();
        }

        private void BtnAutoStart_Click(object sender, RoutedEventArgs e)
        {
            bool isEnabled = AutoStartService.IsAutoStartEnabled();
            if (AutoStartService.SetAutoStart(!isEnabled, out string? errorMessage))
            {
                if (!isEnabled)
                    AppendLog(L.F("log.autostart.on", AutoStartService.GetExePath()));
                else
                    AppendLog(L.T("log.autostart.off"));
            }
            else
            {
                System.Windows.MessageBox.Show(
                    errorMessage ?? L.T("settings.autostart.pathnotfound"),
                    L.T("dialog.error"), MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            UpdateAutoStartButton();
        }

        private void UpdateAutoStartButton()
        {
            BtnAutoStart.Content = L.T(AutoStartService.IsAutoStartEnabled() ? "btn.autostart.on" : "btn.autostart.off");
        }

        private void BtnTheme_Click(object sender, RoutedEventArgs e)
        {
            var picker = new ThemePickerWindow(this, _profileManager.Settings.ThemeId);
            if (picker.ShowDialog() == true)
            {
                var applied = ThemeService.ApplyTheme(picker.SelectedThemeId);
                _profileManager.Settings.ThemeId = applied.Id;
                _profileManager.Settings.IsDarkMode = applied.IsDark;
                RefreshThemeUi();
                _profileManager.SaveSettings();

                BtnTheme.Content = $"🎨  {applied.Name}";
                AppendLog(L.Pick($"🎨 Theme changed to: {applied.Name}", $"🎨 Đã đổi chủ đề giao diện: {applied.Name}"));
            }
            else
            {
                RefreshThemeUi();
            }
        }

        private void RefreshThemeUi()
        {
            RefreshKeyVisuals(_profileManager.GetActiveProfile());

            if (_selectedHid.HasValue)
                RenderConfigPanel();

            if (_deviceService.IsConnected)
                TxtStatus.Foreground = (SolidColorBrush)FindResource("AccentGreen");
            else if (TxtStatus.Text == L.T("status.failed"))
                TxtStatus.Foreground = (SolidColorBrush)FindResource("AccentRed");
            else
                TxtStatus.Foreground = (SolidColorBrush)FindResource("AccentOrange");
        }

        private void AppendLog(string msg)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(() => AppendLog(msg));
                return;
            }
            LstLog.Items.Add($"[{DateTime.Now:HH:mm:ss.fff}] {msg}");
            if (IsVisible && LstLog.Items.Count > 0)
                LstLog.ScrollIntoView(LstLog.Items[^1]);
            while (LstLog.Items.Count > MAX_LOG)
                LstLog.Items.RemoveAt(0);
        }

        private void BtnClearLog_Click(object sender, RoutedEventArgs e)
            => LstLog.Items.Clear();

        private void MainWindow_Closing(object? sender,
            System.ComponentModel.CancelEventArgs e)
        {

            CommitEditingBinding(announceLog: false);

            if (!_realClose)
            {
                e.Cancel = true;
                Hide();
            }
            else
            {
                _execEngine.CancelAll();
                AudioSoundboardService.StopAll();
                _windowWatcher.Dispose();
                _hudOverlay?.Close();
                _miniDeck?.Close();
                _floatingTimer?.Close();
                _deviceService.Dispose();
                if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                    _trayIcon.Dispose();
                }
            }
        }

        private string? PromptForText(string title, string label, string defaultText)
        {
            var dialog = new RenameDialog(defaultText)
            {
                Title = title,
                Owner = this
            };
            if (dialog.ShowDialog() == true)
            {
                return dialog.NewName;
            }
            return null;
        }

        private void BtnSettings_Click(object sender, RoutedEventArgs e)
        {
            int oldVid = _profileManager.Settings.TargetVid;
            int oldPid = _profileManager.Settings.TargetPid;
            var win = new SettingsWindow(_profileManager)
            {
                Owner = this
            };
            if (win.ShowDialog() == true)
            {
                if (oldVid != _profileManager.Settings.TargetVid || oldPid != _profileManager.Settings.TargetPid)
                {
                    DoDisconnect();
                    DoConnect();
                }
            }
        }

        private bool _macroLibraryInitialized = false;

        private void BtnMacroLibrary_Click(object sender, RoutedEventArgs e)
        {
            if (!_macroLibraryInitialized)
            {
                MacroLibraryPanel.Initialize(_macroLibrary);
                MacroLibraryPanel.BackRequested += (s, e2) =>
                {
                    MacroLibraryPanel.Visibility = Visibility.Collapsed;
                    RootContentGrid.Visibility = Visibility.Visible;
                };
                _macroLibraryInitialized = true;
            }
            else
            {
                MacroLibraryPanel.RefreshOnShow();
            }

            RootContentGrid.Visibility = Visibility.Collapsed;
            MacroLibraryPanel.Visibility = Visibility.Visible;
        }
}
}
