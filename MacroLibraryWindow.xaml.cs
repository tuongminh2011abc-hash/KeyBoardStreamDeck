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

    public partial class MacroLibraryWindow : Window
    {
        private readonly MacroLibraryManager _library;
        private MacroLibraryItem? _selectedItem;
        private KeyboardRecorder? _activeRecorder;

        public MacroLibraryWindow(MacroLibraryManager library)
        {
            InitializeComponent();
            _library = library;
            RenderTree();
        }

        private void BtnBack_Click(object sender, RoutedEventArgs e) => Close();

        private void BtnGoToRoot_Click(object sender, RoutedEventArgs e)
        {
            _selectedItem = null;
            RenderTree();
            RenderDetailEmpty();
        }

        private List<MacroLibraryItem> GetTargetList()
            => _selectedItem is RecordedMacroFolder folder ? folder.Children : _library.RootItems;

        private void RenderTree()
        {
            TreePanel.Children.Clear();
            RenderTreeLevel(_library.RootItems, TreePanel, depth: 0);
        }

        private void RenderTreeLevel(List<MacroLibraryItem> items, StackPanel container, int depth)
        {
            foreach (var item in items)
            {
                container.Children.Add(MakeTreeRow(item, items, container, depth));

                if (item is RecordedMacroFolder folder && !folder.IsCollapsed)
                {
                    var childContainer = new StackPanel { Margin = new Thickness(depth == 0 ? 18 : 14, 0, 0, 0) };
                    container.Children.Add(childContainer);
                    RenderTreeLevel(folder.Children, childContainer, depth + 1);
                }
            }
        }

        private UIElement MakeTreeRow(
            MacroLibraryItem item, List<MacroLibraryItem> parentList, StackPanel parentContainer, int depth)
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

            string icon = isFolder
                ? (((RecordedMacroFolder)item).IsCollapsed ? "📁" : "📂")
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
                    $"Delete \"{item.Name}\"?" + (isFolder ? " (This will delete all items inside)" : ""),
                    "Confirm Delete", MessageBoxButton.YesNo, MessageBoxImage.Warning);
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
            string? name = PromptRenameDialog("New Folder");
            if (name == null) return;

            GetTargetList().Add(new RecordedMacroFolder { Name = name });
            _library.Save();
            RenderTree();
        }

        private void BtnAddMacroLib_Click(object sender, RoutedEventArgs e)
        {

            var targetList = GetTargetList();

            var overlay = new MacroRecordingOverlayWindow(this);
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
                            "No keys were pressed before pressing F10 — nothing to save.",
                            "No data", MessageBoxButton.OK, MessageBoxImage.Information);
                        return;
                    }

                    string? name = PromptRenameDialog($"Macro {targetList.Count + 1}");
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
                    $"Could not start recording: {ex.Message}",
                    "Record Mode Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private KeyPressStep? _selectedStep;

        private void RenderDetailEmpty()
        {
            TxtDetailTitle.Text = "Select a macro to view details";
            BtnDeleteMacroStep.Visibility = Visibility.Collapsed;
            StepsPanel.Children.Clear();
        }

        private void RenderDetailFolderSelected(RecordedMacroFolder folder)
        {
            TxtDetailTitle.Text = $"📁 {folder.Name} — new items will be added here";
            BtnDeleteMacroStep.Visibility = Visibility.Collapsed;
            StepsPanel.Children.Clear();

            StepsPanel.Children.Add(new TextBlock
            {
                Text = folder.Children.Count == 0
                    ? "This folder is empty. Click \"🔴 Record New Macro\" or \"📁 Add Folder\" on the left to add items."
                    : $"This folder contains {folder.Children.Count} items. Select a macro on the left to view details.",
                Foreground = (SolidColorBrush)FindResource("TextHint"),
                TextWrapping = TextWrapping.Wrap
            });
        }

        private void RenderDetail(RecordedMacro macro)
        {
            TxtDetailTitle.Text = $"Keys in \"{macro.Name}\"";
            BtnDeleteMacroStep.Visibility = Visibility.Visible;
            _selectedStep = null;
            StepsPanel.Children.Clear();

            foreach (var step in macro.Steps)
                StepsPanel.Children.Add(MakeStepRow(macro, step));
        }

        private UIElement MakeStepRow(RecordedMacro macro, KeyPressStep step)
        {
            bool isSelected = _selectedStep == step;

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
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });

            Brush fg = isSelected
                ? (SolidColorBrush)FindResource("TextOnAccent")
                : (SolidColorBrush)FindResource("TextPrimary");

            var iconText = new TextBlock { Text = "⌨", FontSize = 14, Foreground = fg, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(iconText, 0);
            grid.Children.Add(iconText);

            var nameText = new TextBlock
            {
                Text = step.DisplayName,
                FontWeight = FontWeights.SemiBold,
                Foreground = fg,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(nameText, 1);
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
            Grid.SetColumn(arrowText, 2);
            grid.Children.Add(arrowText);

            var delayText = new TextBlock
            {
                Text = $"{step.DelayMs} ms",
                Foreground = (SolidColorBrush)FindResource("TextHint"),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(delayText, 3);
            grid.Children.Add(delayText);

            row.Child = grid;

            row.MouseLeftButtonUp += (s, e) =>
            {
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
                Title = $"Edit: {step.DisplayName}",
                Width = 320,
                SizeToContent = SizeToContent.Height,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                ResizeMode = ResizeMode.NoResize,
                Background = (SolidColorBrush)FindResource("BgPanel")
            };

            var stack = new StackPanel { Margin = new Thickness(18) };

            stack.Children.Add(new TextBlock { Text = "Key Direction", Foreground = (SolidColorBrush)FindResource("TextHint"), Margin = new Thickness(0, 0, 0, 4) });
            var cmbDir = new ComboBox
            {
                ItemsSource = new[] { "↓ Press (KeyDown)", "↑ Release (KeyUp)" },
                SelectedIndex = step.IsKeyDown ? 0 : 1,
                Margin = new Thickness(0, 0, 0, 12)
            };
            stack.Children.Add(cmbDir);

            stack.Children.Add(new TextBlock { Text = "Delay after step (ms)", Foreground = (SolidColorBrush)FindResource("TextHint"), Margin = new Thickness(0, 0, 0, 4) });
            var txtDelay = new TextBox { Text = step.DelayMs.ToString(), Margin = new Thickness(0, 0, 0, 16) };
            stack.Children.Add(txtDelay);

            var btnPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var btnSave = new Button { Content = "Save", Style = (Style)FindResource("AccentButtonStyle"), MinWidth = 80, Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
            var btnCancel = new Button { Content = "Cancel", Style = (Style)FindResource("ToolbarButtonStyle"), MinWidth = 80, IsCancel = true };

            btnSave.Click += (s, e) =>
            {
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
                Title = "Enter Name",
                Width = 340,
                SizeToContent = SizeToContent.Height,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                ResizeMode = ResizeMode.NoResize,
                Background = (SolidColorBrush)FindResource("BgPanel")
            };

            var stack = new StackPanel { Margin = new Thickness(16) };
            var txtInput = new TextBox { Text = defaultValue, Margin = new Thickness(0, 0, 0, 12) };
            stack.Children.Add(txtInput);

            var btnPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var btnOk = new Button { Content = "OK", Style = (Style)FindResource("AccentButtonStyle"), MinWidth = 80, Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
            var btnCancel = new Button { Content = "Cancel", Style = (Style)FindResource("ToolbarButtonStyle"), MinWidth = 80, IsCancel = true };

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
