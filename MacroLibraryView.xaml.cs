using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using KeyboardStreamDeck.Models;

namespace KeyboardStreamDeck
{

    public partial class MacroLibraryView : UserControl
    {

        private MacroLibraryManager _library = null!;
        private MacroLibraryItem? _selectedItem;

        private readonly HashSet<MacroLibraryItem> _selectedForBulk = new();
        private KeyboardRecorder? _activeRecorder;
        private bool _initialized = false;

        public event EventHandler? BackRequested;

        public MacroLibraryView()
        {
            InitializeComponent();
        }

        public void Initialize(MacroLibraryManager library)
        {
            _library = library;
            _initialized = true;
            TxtHeaderTitle.Text = L.T("lib.title");
            TxtMacroListLabel.Text = L.T("lib.macrolist");
            TxtSearchLabel.Text = L.T("lib.search.label");
            BtnBack.Content = L.T("lib.back");
            BtnGoToRoot.Content = L.T("lib.root");
            BtnAddFolder.Content = L.T("lib.addfolder");
            BtnAddMacroLib.Content = L.T("lib.recordmacro");
            BtnExportLibrary.Content = L.T("lib.export");
            BtnImportLibrary.Content = L.T("lib.import");
            BtnDeleteMacroStep.Content = L.T("lib.deletestep");
            TxtDetailTitle.Text = L.T("lib.selectdetail");
            RenderTree();
        }

        public void RefreshOnShow()
        {
            if (_initialized) RenderTree();
        }

        private void BtnBack_Click(object sender, RoutedEventArgs e)
            => BackRequested?.Invoke(this, EventArgs.Empty);

        private void BtnGoToRoot_Click(object sender, RoutedEventArgs e)
        {
            _selectedItem = null;
            RenderTree();
            RenderDetailEmpty();
        }

        private List<MacroLibraryItem> GetTargetList()
            => _selectedItem is RecordedMacroFolder folder ? folder.Children : _library.RootItems;

        private string _searchQuery = string.Empty;

        private bool ItemMatchesSearch(MacroLibraryItem item)
        {
            if (string.IsNullOrWhiteSpace(_searchQuery)) return true;
            if (item.Name.Contains(_searchQuery, StringComparison.OrdinalIgnoreCase)) return true;
            if (item is RecordedMacroFolder folder)
                return folder.Children.Any(ItemMatchesSearch);
            return false;
        }

        private void RenderTree()
        {
            TreePanel.Children.Clear();

            var allItems = new List<MacroLibraryItem>();
            CollectAllItems(_library.RootItems, allItems);
            _selectedForBulk.RemoveWhere(i => !allItems.Contains(i));

            var visibleItems = string.IsNullOrWhiteSpace(_searchQuery)
                ? allItems
                : allItems.Where(ItemMatchesSearch).ToList();

            if (visibleItems.Count > 0)
                TreePanel.Children.Add(MakeBulkActionBar(visibleItems));

            RenderTreeLevel(_library.RootItems, TreePanel, depth: 0);

            if (!string.IsNullOrWhiteSpace(_searchQuery)
                && !_library.RootItems.Any(ItemMatchesSearch))
            {
                TreePanel.Children.Add(new TextBlock
                {
                    Text = L.F("lib.nomatch", _searchQuery),
                    Foreground = (SolidColorBrush)FindResource("TextHint"),
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(4, 8, 4, 0)
                });
            }
        }

        private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            _searchQuery = TxtSearch.Text;
            RenderTree();
        }

        private static void CollectAllItems(List<MacroLibraryItem> items, List<MacroLibraryItem> result)
        {
            foreach (var item in items)
            {
                result.Add(item);
                if (item is RecordedMacroFolder folder)
                    CollectAllItems(folder.Children, result);
            }
        }

        private UIElement MakeBulkActionBar(List<MacroLibraryItem> allItems)
        {
            int selectedCount = allItems.Count(i => _selectedForBulk.Contains(i));

            var bar = new Border
            {
                Background = selectedCount > 0
                    ? (SolidColorBrush)FindResource("AccentBlueBg")
                    : (SolidColorBrush)FindResource("BgHover"),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 6, 8, 6),
                Margin = new Thickness(0, 0, 0, 8)
            };

            var wrap = new WrapPanel { Orientation = Orientation.Horizontal };

            bool allSelected = selectedCount == allItems.Count && allItems.Count > 0;
            var btnSelectAll = new Button
            {
                Content = L.T(allSelected ? "lib.deselectall" : "lib.selectall"),
                Style = (Style)FindResource("ToolbarButtonStyle"),
                FontSize = 11,
                Padding = new Thickness(6, 2, 6, 2),
                Margin = new Thickness(0, 0, 8, 4)
            };
            btnSelectAll.Click += (s, e) =>
            {
                if (allSelected)
                    _selectedForBulk.Clear();
                else
                    foreach (var i in allItems) _selectedForBulk.Add(i);
                RenderTree();
            };
            wrap.Children.Add(btnSelectAll);

            if (selectedCount >= 1)
            {
                wrap.Children.Add(new TextBlock
                {
                    Text = L.F("lib.selecteditems", selectedCount),
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = (SolidColorBrush)FindResource("TextPrimary"),
                    FontSize = 12,
                    Margin = new Thickness(0, 0, 12, 4)
                });

                var btnBulkDelete = new Button
                {
                    Content = L.F("lib.deleteitems", selectedCount),
                    Style = (Style)FindResource("DangerButtonStyle"),
                    FontSize = 11,
                    Padding = new Thickness(6, 2, 6, 2),
                    Margin = new Thickness(0, 0, 0, 4)
                };
                btnBulkDelete.Click += (s, e) =>
                {
                    var confirm = System.Windows.MessageBox.Show(
                        L.F("lib.deleteitems.confirm", selectedCount),
                        L.T("lib.deleteitems.confirmtitle"), MessageBoxButton.YesNo, MessageBoxImage.Warning);
                    if (confirm != MessageBoxResult.Yes) return;

                    foreach (var item in _selectedForBulk.ToList())
                        _library.RemoveItemById(item.Id);

                    _selectedForBulk.Clear();
                    if (_selectedItem != null && !ItemStillExists(_library.RootItems, _selectedItem.Id))
                    {
                        _selectedItem = null;
                        RenderDetailEmpty();
                    }
                    _library.Save();
                    RenderTree();
                };
                wrap.Children.Add(btnBulkDelete);
            }

            bar.Child = wrap;
            return bar;
        }

        private static bool IsDescendantOf(DependencyObject? source, DependencyObject ancestor)
        {
            var current = source;
            while (current != null)
            {
                if (ReferenceEquals(current, ancestor)) return true;
                current = VisualTreeHelper.GetParent(current);
            }
            return false;
        }

        private static bool ItemStillExists(List<MacroLibraryItem> items, string id)
        {
            foreach (var item in items)
            {
                if (item.Id == id) return true;
                if (item is RecordedMacroFolder f && ItemStillExists(f.Children, id)) return true;
            }
            return false;
        }

        private void RenderTreeLevel(List<MacroLibraryItem> items, StackPanel container, int depth)
        {
            bool searching = !string.IsNullOrWhiteSpace(_searchQuery);

            foreach (var item in items)
            {

                if (searching && !ItemMatchesSearch(item)) continue;

                container.Children.Add(MakeTreeRow(item, items, container, depth, forceExpandIcon: searching));

                if (item is RecordedMacroFolder folder)
                {

                    bool shouldExpand = searching || !folder.IsCollapsed;
                    if (shouldExpand)
                    {
                        var childContainer = new StackPanel { Margin = new Thickness(depth == 0 ? 18 : 14, 0, 0, 0) };
                        container.Children.Add(childContainer);
                        RenderTreeLevel(folder.Children, childContainer, depth + 1);
                    }
                }
            }
        }

        private UIElement MakeTreeRow(
            MacroLibraryItem item, List<MacroLibraryItem> parentList, StackPanel parentContainer, int depth,
            bool forceExpandIcon = false)
        {
            bool isSelected = _selectedItem?.Id == item.Id;
            bool isFolder = item is RecordedMacroFolder;

            var row = new Border
            {
                Background = isSelected
                    ? (SolidColorBrush)FindResource("AccentBlue")
                    : Brushes.Transparent,
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(8, 6, 8, 6),
                Margin = new Thickness(0, 1, 0, 1),
                Cursor = Cursors.Hand
            };

            var dock = new DockPanel();

            var chkBulk = new CheckBox
            {
                IsChecked = _selectedForBulk.Contains(item),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            };
            chkBulk.Checked += (s, e) =>
            {
                _selectedForBulk.Add(item);
                Dispatcher.BeginInvoke(new Action(RenderTree));
            };
            chkBulk.Unchecked += (s, e) =>
            {
                _selectedForBulk.Remove(item);
                Dispatcher.BeginInvoke(new Action(RenderTree));
            };
            DockPanel.SetDock(chkBulk, Dock.Left);
            dock.Children.Add(chkBulk);

            string icon = isFolder
                ? ((((RecordedMacroFolder)item).IsCollapsed && !forceExpandIcon) ? "📁" : "📂")
                : "🔴";
            var iconText = new TextBlock
            {
                Text = icon,
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(iconText, Dock.Left);
            dock.Children.Add(iconText);

            var btnDelete = new Button
            {
                Content = "✕",
                Style = (Style)FindResource("ToolbarButtonStyle"),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(4),
                MinWidth = 22,
                FontSize = 11,
                Foreground = (SolidColorBrush)FindResource("AccentRed")
            };
            btnDelete.Click += (s, e) =>
            {
                e.Handled = true;
                var confirm = System.Windows.MessageBox.Show(
                    L.F("lib.deleteitem.confirm", item.Name, isFolder ? L.T("lib.deleteitem.confirm.folder") : ""),
                    L.T("bulk.delete.confirmtitle"), MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (confirm != MessageBoxResult.Yes) return;

                parentList.Remove(item);
                _library.Save();
                if (_selectedItem?.Id == item.Id)
                {
                    _selectedItem = null;
                    RenderDetailEmpty();
                }
                RenderTree();
            };
            DockPanel.SetDock(btnDelete, Dock.Right);
            dock.Children.Add(btnDelete);

            var nameText = new TextBlock
            {
                Text = item.Name,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = isSelected
                    ? (SolidColorBrush)FindResource("TextOnAccent")
                    : (SolidColorBrush)FindResource("TextPrimary"),
                FontWeight = isFolder ? FontWeights.SemiBold : FontWeights.Normal
            };
            dock.Children.Add(nameText);

            row.Child = dock;

            row.MouseLeftButtonUp += (s, e) =>
            {

                if (IsDescendantOf(e.OriginalSource as DependencyObject, chkBulk)
                    || IsDescendantOf(e.OriginalSource as DependencyObject, btnDelete))
                    return;

                if (isFolder)
                {
                    ((RecordedMacroFolder)item).IsCollapsed = !((RecordedMacroFolder)item).IsCollapsed;
                    _selectedItem = item;
                    _library.Save();
                    RenderTree();
                    RenderDetailFolderSelected((RecordedMacroFolder)item);
                }
                else
                {
                    _selectedItem = item;
                    RenderTree();
                    RenderDetail((RecordedMacro)item);
                }
            };

            row.MouseLeftButtonDown += (s, e) =>
            {
                if (IsDescendantOf(e.OriginalSource as DependencyObject, chkBulk)
                    || IsDescendantOf(e.OriginalSource as DependencyObject, btnDelete))
                    return;

                if (e.ClickCount == 2)
                {
                    string? newName = PromptRenameDialog(item.Name);
                    if (newName != null)
                    {
                        item.Name = newName;
                        _library.Save();
                        RenderTree();
                        if (_selectedItem?.Id == item.Id && item is RecordedMacro rm)
                            RenderDetail(rm);
                    }
                }
            };

            return row;
        }

        private void BtnAddFolder_Click(object sender, RoutedEventArgs e)
        {
            string? name = PromptRenameDialog(L.T("lib.newfolder"));
            if (name == null) return;

            GetTargetList().Add(new RecordedMacroFolder { Name = name });
            _library.Save();
            RenderTree();
        }

        private static readonly System.Text.Json.JsonSerializerOptions LibraryExportJsonOptions = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        private void BtnExportLibrary_Click(object sender, RoutedEventArgs e)
        {
            if (_library.RootItems.Count == 0)
            {
                System.Windows.MessageBox.Show(
                    L.T("lib.empty.export"),
                    L.T("lib.empty.export.title"), MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = L.T("lib.export.title"),
                Filter = "JSON file (*.json)|*.json",
                FileName = "macro_library_export.json"
            };
            if (dlg.ShowDialog() != true) return;

            try
            {
                string json = System.Text.Json.JsonSerializer.Serialize(_library.RootItems, LibraryExportJsonOptions);
                System.IO.File.WriteAllText(dlg.FileName, json);
                System.Windows.MessageBox.Show(
                    L.F("lib.export.success", dlg.FileName),
                    L.T("lib.export.success.title"), MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(
                    L.F("lib.export.error", ex.Message),
                    L.T("lib.export.error.title"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnImportLibrary_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = L.T("lib.import.title"),
                Filter = "JSON file (*.json)|*.json"
            };
            if (dlg.ShowDialog() != true) return;

            List<MacroLibraryItem>? imported;
            try
            {
                string json = System.IO.File.ReadAllText(dlg.FileName);
                imported = System.Text.Json.JsonSerializer.Deserialize<List<MacroLibraryItem>>(json, LibraryExportJsonOptions);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(
                    L.F("lib.import.invalid", ex.Message),
                    L.T("lib.import.error.title"), MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            if (imported == null || imported.Count == 0)
            {
                System.Windows.MessageBox.Show(
                    L.T("lib.import.nodata"),
                    L.T("lib.import.error.title"), MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            RegenerateLibraryIds(imported);

            GetTargetList().AddRange(imported);
            _library.Save();
            RenderTree();

            System.Windows.MessageBox.Show(
                L.F("lib.import.success", imported.Count),
                L.T("lib.import.success.title"), MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private static void RegenerateLibraryIds(List<MacroLibraryItem> items)
        {
            foreach (var item in items)
            {
                item.Id = Guid.NewGuid().ToString();
                if (item is RecordedMacroFolder folder)
                    RegenerateLibraryIds(folder.Children);
            }
        }

        private void BtnAddMacroLib_Click(object sender, RoutedEventArgs e)
        {

            var targetList = GetTargetList();

            var overlay = new MacroRecordingOverlayWindow(Window.GetWindow(this));
            var recorder = new KeyboardRecorder();
            _activeRecorder = recorder;
            bool finished = false;

            void FinishRecording()
            {
                if (finished) return;
                finished = true;
                Dispatcher.Invoke(() =>
                {
                    var recordedSeq = recorder.StopRecording();
                    _activeRecorder = null;
                    overlay.Close();

                    if (recordedSeq.Steps.Count == 0)
                    {
                        System.Windows.MessageBox.Show(
                            L.T("lib.recording.nodata"),
                            L.T("lib.recording.nodata.title"), MessageBoxButton.OK, MessageBoxImage.Information);
                        return;
                    }

                    string? name = PromptRenameDialog(L.F("lib.recording.newmacro", targetList.Count + 1));
                    if (name == null) return;

                    var newMacro = new RecordedMacro
                    {
                        Name = name,
                        Steps = recordedSeq.Steps.Cast<KeyPressStep>().ToList()
                    };
                    targetList.Add(newMacro);
                    _library.Save();

                    _selectedItem = newMacro;
                    RenderTree();
                    RenderDetail(newMacro);
                });
            }

            recorder.KeyEventRecorded += (_, ev) =>
                overlay.AddRecordedKey(ev.DisplayName, ev.IsKeyDown, ev.DelayMs, ev.TotalEvents);

            recorder.RecordingStopped += (_, _) => FinishRecording();
            overlay.StopRequested += (_, _) => FinishRecording();

            overlay.CancelRequested += (_, _) =>
            {
                finished = true;
                recorder.CancelRecording();
                _activeRecorder = null;
                overlay.Close();
            };

            overlay.Closed += (s, e2) =>
            {
                if (!finished)
                {
                    recorder.CancelRecording();
                    _activeRecorder = null;
                }
            };

            try
            {
                recorder.StartRecording();
                overlay.ShowDialog();
            }
            catch (Exception ex)
            {
                _activeRecorder = null;
                System.Windows.MessageBox.Show(
                    L.F("lib.recording.error", ex.Message),
                    L.T("lib.recording.error.title"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private KeyPressStep? _selectedStep;

        private readonly HashSet<KeyPressStep> _selectedSteps = new();

        private void RenderDetailEmpty()
        {
            TxtDetailTitle.Text = L.T("lib.detail.selectmacro");
            BtnDeleteMacroStep.Visibility = Visibility.Collapsed;
            StepsPanel.Children.Clear();
        }

        private void RenderDetailFolderSelected(RecordedMacroFolder folder)
        {
            TxtDetailTitle.Text = L.F("lib.detail.folder", folder.Name);
            BtnDeleteMacroStep.Visibility = Visibility.Collapsed;
            StepsPanel.Children.Clear();

            StepsPanel.Children.Add(new TextBlock
            {
                Text = folder.Children.Count == 0
                    ? L.T("lib.detail.folder.empty")
                    : L.F("lib.detail.folder.items", folder.Children.Count),
                Foreground = (SolidColorBrush)FindResource("TextHint"),
                TextWrapping = TextWrapping.Wrap
            });
        }

        private void RenderDetail(RecordedMacro macro)
        {
            TxtDetailTitle.Text = L.F("lib.detail.keysin", macro.Name);
            BtnDeleteMacroStep.Visibility = Visibility.Collapsed;
            _selectedStep = null;
            _selectedSteps.RemoveWhere(s => !macro.Steps.Contains(s));
            StepsPanel.Children.Clear();

            if (macro.Steps.Count > 0)
                StepsPanel.Children.Add(MakeStepsBulkActionBar(macro));

            foreach (var step in macro.Steps)
                StepsPanel.Children.Add(MakeStepRow(macro, step));
        }

        private UIElement MakeStepsBulkActionBar(RecordedMacro macro)
        {
            int selectedCount = macro.Steps.Count(s => _selectedSteps.Contains(s));
            bool allSelected = selectedCount == macro.Steps.Count && macro.Steps.Count > 0;

            var bar = new Border
            {
                Background = selectedCount > 0
                    ? (SolidColorBrush)FindResource("AccentBlueBg")
                    : (SolidColorBrush)FindResource("BgHover"),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 6, 8, 6),
                Margin = new Thickness(0, 0, 0, 8)
            };

            var wrap = new WrapPanel { Orientation = Orientation.Horizontal };

            var btnSelectAll = new Button
            {
                Content = L.T(allSelected ? "lib.deselectall" : "lib.selectall"),
                Style = (Style)FindResource("ToolbarButtonStyle"),
                FontSize = 11,
                Padding = new Thickness(6, 2, 6, 2),
                Margin = new Thickness(0, 0, 8, 4)
            };
            btnSelectAll.Click += (s, e) =>
            {
                if (allSelected)
                    _selectedSteps.Clear();
                else
                    foreach (var st in macro.Steps) _selectedSteps.Add(st);
                RenderDetail(macro);
            };
            wrap.Children.Add(btnSelectAll);

            if (selectedCount >= 1)
            {
                wrap.Children.Add(new TextBlock
                {
                    Text = L.F("lib.step.selecteditems", selectedCount),
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = (SolidColorBrush)FindResource("TextPrimary"),
                    FontSize = 12,
                    Margin = new Thickness(0, 0, 12, 4)
                });

                var btnBulkDelay = new Button
                {
                    Content = L.T("lib.step.editdelay"),
                    Style = (Style)FindResource("ToolbarButtonStyle"),
                    FontSize = 11,
                    Padding = new Thickness(6, 2, 6, 2),
                    Margin = new Thickness(0, 0, 8, 4)
                };
                btnBulkDelay.Click += (s, e) =>
                {
                    string? input = PromptRenameDialog("50");
                    if (input == null) return;
                    if (!int.TryParse(input.Trim(), out int ms) || ms < 0)
                    {
                        System.Windows.MessageBox.Show(
                            L.T("lib.step.invaliddelay"),
                            L.T("bulk.invalidvalue.title"), MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    foreach (var st in _selectedSteps) st.DelayMs = ms;
                    _library.Save();
                    RenderDetail(macro);
                };
                wrap.Children.Add(btnBulkDelay);

                var btnBulkKey = new Button
                {
                    Content = L.F("lib.step.changekey", selectedCount),
                    Style = (Style)FindResource("ToolbarButtonStyle"),
                    FontSize = 11,
                    Padding = new Thickness(6, 2, 6, 2),
                    Margin = new Thickness(0, 0, 8, 4)
                };
                btnBulkKey.Click += (s, e) =>
                {
                    var captured = PromptCaptureSingleKey();
                    if (captured == null) return;

                    foreach (var st in _selectedSteps)
                    {
                        st.VkCode = captured.Value.vk;
                        st.DisplayName = captured.Value.name;
                    }
                    _library.Save();
                    RenderDetail(macro);
                };
                wrap.Children.Add(btnBulkKey);

                var btnBulkDelete = new Button
                {
                    Content = L.F("lib.step.deletesteps", selectedCount),
                    Style = (Style)FindResource("DangerButtonStyle"),
                    FontSize = 11,
                    Padding = new Thickness(6, 2, 6, 2),
                    Margin = new Thickness(0, 0, 0, 4)
                };
                btnBulkDelete.Click += (s, e) =>
                {
                    var confirm = System.Windows.MessageBox.Show(
                        L.T("lib.step.delete.confirm"),
                        L.T("bulk.delete.confirmtitle"), MessageBoxButton.YesNo, MessageBoxImage.Warning);
                    if (confirm != MessageBoxResult.Yes) return;

                    foreach (var st in _selectedSteps.ToList())
                        macro.Steps.Remove(st);
                    _selectedSteps.Clear();
                    _library.Save();
                    RenderDetail(macro);
                };
                wrap.Children.Add(btnBulkDelete);
            }

            bar.Child = wrap;
            return bar;
        }

        private UIElement MakeStepRow(RecordedMacro macro, KeyPressStep step)
        {
            bool isSelected = _selectedStep == step;
            bool isBulkChecked = _selectedSteps.Contains(step);

            var row = new Border
            {
                Background = isSelected
                    ? (SolidColorBrush)FindResource("AccentBlue")
                    : (SolidColorBrush)FindResource("BgPanel"),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 0, 4),
                Cursor = Cursors.Hand
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });

            Brush fg = isSelected
                ? (SolidColorBrush)FindResource("TextOnAccent")
                : (SolidColorBrush)FindResource("TextPrimary");

            var chkBulk = new CheckBox
            {
                IsChecked = isBulkChecked,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            chkBulk.Checked += (s, e) =>
            {
                _selectedSteps.Add(step);
                Dispatcher.BeginInvoke(new Action(() => RenderDetail(macro)));
            };
            chkBulk.Unchecked += (s, e) =>
            {
                _selectedSteps.Remove(step);
                Dispatcher.BeginInvoke(new Action(() => RenderDetail(macro)));
            };
            Grid.SetColumn(chkBulk, 0);
            grid.Children.Add(chkBulk);

            var iconText = new TextBlock { Text = "⌨", FontSize = 14, Foreground = fg, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(iconText, 1);
            grid.Children.Add(iconText);

            var nameText = new TextBlock
            {
                Text = step.DisplayName,
                FontWeight = FontWeights.SemiBold,
                Foreground = fg,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(nameText, 2);
            grid.Children.Add(nameText);

            var arrowText = new TextBlock
            {
                Text = step.IsKeyDown ? "↓" : "↑",
                FontSize = 14,
                Margin = new Thickness(0, 0, 16, 0),
                Foreground = step.IsKeyDown
                    ? (SolidColorBrush)FindResource("AccentGreen")
                    : (SolidColorBrush)FindResource("AccentRed"),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(arrowText, 3);
            grid.Children.Add(arrowText);

            var delayText = new TextBlock
            {
                Text = $"{step.DelayMs} ms",
                Foreground = (SolidColorBrush)FindResource("TextHint"),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(delayText, 4);
            grid.Children.Add(delayText);

            row.Child = grid;

            row.MouseLeftButtonUp += (s, e) =>
            {

                if (IsDescendantOf(e.OriginalSource as DependencyObject, chkBulk))
                    return;

                _selectedStep = step;
                RenderDetail(macro);
                ShowStepEditor(macro, step);
            };

            return row;
        }

        private void ShowStepEditor(RecordedMacro macro, KeyPressStep step)
        {
            var dlg = new Window
            {
                Title = L.F("lib.step.edit.title", step.DisplayName),
                Width = 320,
                SizeToContent = SizeToContent.Height,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = Window.GetWindow(this),
                ResizeMode = ResizeMode.NoResize,
                Background = (SolidColorBrush)FindResource("BgPanel")
            };

            var stack = new StackPanel { Margin = new Thickness(18) };

            stack.Children.Add(new TextBlock { Text = L.T("lib.step.key"), Foreground = (SolidColorBrush)FindResource("TextHint"), Margin = new Thickness(0, 0, 0, 4) });

            ushort newVkCode = step.VkCode;
            string newDisplayName = step.DisplayName;

            var keyRow = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            keyRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            keyRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var txtKeyPreview = new TextBox
            {
                Text = $"{newDisplayName}  (VK 0x{newVkCode:X2})",
                IsReadOnly = true,
                VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            Grid.SetColumn(txtKeyPreview, 0);
            keyRow.Children.Add(txtKeyPreview);

            var btnCaptureKey = new Button
            {
                Content = L.T("lib.step.capturekey"),
                Style = (Style)FindResource("ToolbarButtonStyle"),
                Padding = new Thickness(8, 4, 8, 4)
            };
            btnCaptureKey.Click += (s, e) =>
            {
                var captured = PromptCaptureSingleKey();
                if (captured == null) return;
                newVkCode = captured.Value.vk;
                newDisplayName = captured.Value.name;
                txtKeyPreview.Text = $"{newDisplayName}  (VK 0x{newVkCode:X2})";
            };
            Grid.SetColumn(btnCaptureKey, 1);
            keyRow.Children.Add(btnCaptureKey);

            stack.Children.Add(keyRow);

            stack.Children.Add(new TextBlock { Text = L.T("lib.step.direction"), Foreground = (SolidColorBrush)FindResource("TextHint"), Margin = new Thickness(0, 0, 0, 4) });
            var cmbDir = new ComboBox
            {
                ItemsSource = new[] { L.T("leaf.key.down"), L.T("leaf.key.up") },
                SelectedIndex = step.IsKeyDown ? 0 : 1,
                Margin = new Thickness(0, 0, 0, 12)
            };
            stack.Children.Add(cmbDir);

            stack.Children.Add(new TextBlock { Text = L.T("lib.step.delayafter"), Foreground = (SolidColorBrush)FindResource("TextHint"), Margin = new Thickness(0, 0, 0, 4) });
            var txtDelay = new TextBox { Text = step.DelayMs.ToString(), Margin = new Thickness(0, 0, 0, 16) };
            stack.Children.Add(txtDelay);

            var btnPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var btnSave = new Button { Content = L.T("dialog.save"), Style = (Style)FindResource("AccentButtonStyle"), MinWidth = 80, Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
            var btnCancel = new Button { Content = L.T("dialog.cancel"), Style = (Style)FindResource("ToolbarButtonStyle"), MinWidth = 80, IsCancel = true };

            btnSave.Click += (s, e) =>
            {
                step.VkCode = newVkCode;
                step.DisplayName = newDisplayName;
                step.IsKeyDown = cmbDir.SelectedIndex == 0;
                if (int.TryParse(txtDelay.Text, out int ms) && ms >= 0)
                    step.DelayMs = ms;

                _library.Save();
                dlg.DialogResult = true;
            };
            btnCancel.Click += (s, e) => dlg.DialogResult = false;

            btnPanel.Children.Add(btnSave);
            btnPanel.Children.Add(btnCancel);
            stack.Children.Add(btnPanel);
            dlg.Content = stack;

            bool? result = dlg.ShowDialog();
            if (result == true)
                RenderDetail(macro);
        }

        private (ushort vk, string name)? PromptCaptureSingleKey()
        {
            var dlg = new Window
            {
                Title = L.T("lib.step.pressnewkey.title"),
                Width = 320,
                Height = 160,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = Window.GetWindow(this),
                ResizeMode = ResizeMode.NoResize,
                Background = (SolidColorBrush)FindResource("BgPanel"),
                Topmost = true,
                ShowInTaskbar = false
            };

            var stack = new StackPanel { Margin = new Thickness(20), VerticalAlignment = VerticalAlignment.Center };
            var txtPrompt = new TextBlock
            {
                Text = L.T("lib.step.pressnewkey.hint"),
                Foreground = (SolidColorBrush)FindResource("AccentBlue"),
                FontWeight = FontWeights.Bold,
                FontSize = 14,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            stack.Children.Add(txtPrompt);

            var btnCancel = new Button
            {
                Content = L.T("dialog.cancel"),
                Style = (Style)FindResource("ToolbarButtonStyle"),
                Margin = new Thickness(0, 16, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center,
                MinWidth = 100
            };
            btnCancel.Click += (s, e) => dlg.DialogResult = false;
            stack.Children.Add(btnCancel);
            dlg.Content = stack;

            (ushort vk, string name)? captured = null;

            dlg.PreviewKeyDown += (s, e) =>
            {

                Key key = e.Key == Key.System ? e.SystemKey : e.Key;
                if (key == Key.None) return;

                int vkInt = KeyInterop.VirtualKeyFromKey(key);
                if (vkInt <= 0 || vkInt > 0xFF) return;

                ushort vk = (ushort)vkInt;
                captured = (vk, VkToDisplayName(vk));
                e.Handled = true;
                dlg.DialogResult = true;
            };

            dlg.Loaded += (s, e) => dlg.Focus();

            bool? result = dlg.ShowDialog();
            return (result == true) ? captured : null;
        }

        private static string VkToDisplayName(ushort vk) => vk switch
        {
            >= 0x30 and <= 0x39 => ((char)vk).ToString(),
            >= 0x41 and <= 0x5A => ((char)vk).ToString(),
            0x20 => "Space",
            0x0D => "Enter",
            0x1B => "Escape",
            0x09 => "Tab",
            0x08 => "Backspace",
            0x2E => "Delete",
            0x2D => "Insert",
            0x24 => "Home",
            0x23 => "End",
            0x21 => "PageUp",
            0x22 => "PageDown",
            0x25 => "Left",
            0x26 => "Up",
            0x27 => "Right",
            0x28 => "Down",
            0x10 => "Shift",
            0xA0 => "LShift",
            0xA1 => "RShift",
            0x11 => "Ctrl",
            0xA2 => "LCtrl",
            0xA3 => "RCtrl",
            0x12 => "Alt",
            0xA4 => "LAlt",
            0xA5 => "RAlt",
            0x5B => "LWin",
            0x5C => "RWin",
            0x14 => "CapsLock",
            >= 0x70 and <= 0x87 => $"F{vk - 0x6F}",
            _ => $"VK_0x{vk:X2}"
        };

        private void BtnDeleteMacroStep_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedItem is not RecordedMacro macro || _selectedStep == null) return;

            macro.Steps.Remove(_selectedStep);
            _selectedStep = null;
            _library.Save();
            RenderDetail(macro);
        }

        private string? PromptRenameDialog(string defaultValue)
        {
            var dlg = new Window
            {
                Title = L.T("dialog.entername"),
                Width = 340,
                SizeToContent = SizeToContent.Height,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = Window.GetWindow(this),
                ResizeMode = ResizeMode.NoResize,
                Background = (SolidColorBrush)FindResource("BgPanel")
            };

            var stack = new StackPanel { Margin = new Thickness(16) };
            var txtInput = new TextBox { Text = defaultValue, Margin = new Thickness(0, 0, 0, 12) };
            stack.Children.Add(txtInput);

            var btnPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var btnOk = new Button { Content = L.T("dialog.ok"), Style = (Style)FindResource("AccentButtonStyle"), MinWidth = 80, Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
            var btnCancel = new Button { Content = L.T("dialog.cancel"), Style = (Style)FindResource("ToolbarButtonStyle"), MinWidth = 80, IsCancel = true };

            bool confirmed = false;
            btnOk.Click += (s, e) => { confirmed = true; dlg.DialogResult = true; };
            btnCancel.Click += (s, e) => dlg.DialogResult = false;

            btnPanel.Children.Add(btnOk);
            btnPanel.Children.Add(btnCancel);
            stack.Children.Add(btnPanel);
            dlg.Content = stack;

            txtInput.Focus();
            txtInput.SelectAll();

            bool? result = dlg.ShowDialog();
            return (result == true && confirmed) ? txtInput.Text.Trim() : null;
        }
    }
}
