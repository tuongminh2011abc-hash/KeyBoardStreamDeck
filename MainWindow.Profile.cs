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
        // ══════════════════════════════════════════════════════════════════════════
        //  Pages (Phân trang trên bàn phím) & Smart Auto-Switch Profile & HUD
        // ══════════════════════════════════════════════════════════════════════════

        private void UpdatePageBarUi()
        {
            var profile = _profileManager.GetActiveProfile();
            int cur = profile.CurrentPageIndex + 1;
            int total = profile.TotalPages;
            TxtPageIndicator.Text = $"Page {cur} / {total}";
            BtnPrevPage.IsEnabled = total > 1;
            BtnNextPage.IsEnabled = total > 1;
            BtnDeletePage.IsEnabled = total > 1;
        }

        private void SwitchPage(int newIndex, bool showHud = true)
        {
            var profile = _profileManager.GetActiveProfile();
            int total = profile.TotalPages;
            if (total <= 0) return;

            int wrapped = ((newIndex % total) + total) % total;
            if (profile.CurrentPageIndex == wrapped) return;

            CommitEditingBinding(announceLog: false);
            profile.CurrentPageIndex = wrapped;
            UpdatePageBarUi();
            RefreshKeyVisuals(profile);

            if (_selectedHid.HasValue)
                OpenConfigPanel(_selectedHid.Value);

            if (showHud)
                ShowHud(profile.Name, $"Page {wrapped + 1} / {total}", "📄");
        }

        private void BtnPrevPage_Click(object sender, RoutedEventArgs e)
        {
            var profile = _profileManager.GetActiveProfile();
            SwitchPage(profile.CurrentPageIndex - 1, showHud: false);
        }

        private void BtnNextPage_Click(object sender, RoutedEventArgs e)
        {
            var profile = _profileManager.GetActiveProfile();
            SwitchPage(profile.CurrentPageIndex + 1, showHud: false);
        }

        private void BtnAddPage_Click(object sender, RoutedEventArgs e)
        {
            var profile = _profileManager.GetActiveProfile();
            profile.ExtraPages ??= new();
            profile.ExtraPages.Add(new System.Collections.Generic.Dictionary<int, KeyBindingV2>());
            _profileManager.SaveProfile(profile);
            SwitchPage(profile.TotalPages - 1, showHud: false);
            AppendLog($"📄 Added Page {profile.TotalPages} to profile '{profile.Name}'");
        }

        private void BtnDeletePage_Click(object sender, RoutedEventArgs e)
        {
            var profile = _profileManager.GetActiveProfile();
            if (profile.TotalPages <= 1) return;

            if (profile.CurrentPageIndex == 0)
            {
                // Move ExtraPages[0] into BindingsV2
                profile.BindingsV2 = profile.ExtraPages[0];
                profile.ExtraPages.RemoveAt(0);
            }
            else
            {
                profile.ExtraPages.RemoveAt(profile.CurrentPageIndex - 1);
                if (profile.CurrentPageIndex >= profile.TotalPages)
                    profile.CurrentPageIndex = profile.TotalPages - 1;
            }

            _profileManager.SaveProfile(profile);
            UpdatePageBarUi();
            RefreshKeyVisuals(profile);
            if (_selectedHid.HasValue)
                OpenConfigPanel(_selectedHid.Value);
        }

        private void OnPageSwitchRequested(object? sender, (string Mode, int TargetPage) req)
        {
            Dispatcher.BeginInvoke(() =>
            {
                var profile = _profileManager.GetActiveProfile();
                int targetIdx = req.Mode switch
                {
                    "Prev"     => profile.CurrentPageIndex - 1,
                    "Specific" => Math.Max(0, req.TargetPage - 1),
                    _          => profile.CurrentPageIndex + 1
                };
                SwitchPage(targetIdx, showHud: true);
            });
        }

        private void UpdateAutoSwitchUi()
        {
            bool enabled = _profileManager.Settings.AutoSwitchProfile;
            BtnAutoSwitch.Content = L.T(enabled ? "btn.autoswitch.on" : "btn.autoswitch.off");

            var profile = _profileManager.GetActiveProfile();
            string target = string.IsNullOrWhiteSpace(profile.TargetProcessName) ? "None" : profile.TargetProcessName;
            BtnBindTargetApp.ToolTip = L.F("btn.bindapp.tooltip", target);
        }

        private void BtnAutoSwitch_Click(object sender, RoutedEventArgs e)
        {
            bool next = !_profileManager.Settings.AutoSwitchProfile;
            _profileManager.Settings.AutoSwitchProfile = next;
            _profileManager.SaveSettings();

            if (next)
                _windowWatcher.Start();
            else
                _windowWatcher.Stop();

            UpdateAutoSwitchUi();
            AppendLog($"🔄 Auto-Switch Profile: {(next ? "ON" : "OFF")}");
        }

        private void BtnBindTargetApp_Click(object sender, RoutedEventArgs e)
        {
            var profile = _profileManager.GetActiveProfile();
            string current = profile.TargetProcessName ?? "";
            string? input = PromptForText(
                "Link Target Application",
                "Process name (e.g. obs64, photoshop, chrome — leave empty to clear):",
                current);

            if (input == null) return;

            string cleaned = input.Trim().Replace(".exe", "", StringComparison.OrdinalIgnoreCase).ToLowerInvariant();
            profile.TargetProcessName = string.IsNullOrEmpty(cleaned) ? null : cleaned;
            _profileManager.SaveProfile(profile);
            UpdateAutoSwitchUi();

            AppendLog(profile.TargetProcessName == null
                ? $"🎯 Cleared target app for profile '{profile.Name}'"
                : $"🎯 Linked profile '{profile.Name}' -> {profile.TargetProcessName}.exe");
        }

        private void OnForegroundProcessChanged(object? sender, string procName)
        {
            if (!_profileManager.Settings.AutoSwitchProfile) return;

            // Bỏ qua chính tiến trình của KeyboardStreamDeck để tránh nhảy profile khi user đang chỉnh cấu hình
            if (procName.Equals("keyboardstreamdeck", StringComparison.OrdinalIgnoreCase))
                return;

            string? matchedId = _profileManager.FindProfileIdByTargetProcess(procName);
            var current = _profileManager.GetActiveProfile();

            if (matchedId != null && matchedId != current.ProfileId)
            {
                if (_autoSwitchedFromProfileId == null)
                    _autoSwitchedFromProfileId = current.ProfileId;

                SwitchToProfileById(matchedId, showHud: true, reason: procName);
            }
            else if (matchedId == null && _autoSwitchedFromProfileId != null)
            {
                string backId = _autoSwitchedFromProfileId;
                _autoSwitchedFromProfileId = null;
                SwitchToProfileById(backId, showHud: true, reason: "Default");
            }
        }

        private void SwitchToProfileById(string profileId, bool showHud, string reason)
        {
            if (_profileManager.SwitchProfile(profileId) == null) return;

            PopulateProfileComboBox();
            var active = _profileManager.GetActiveProfile();
            UpdatePageBarUi();
            UpdateFolderBarUi();
            UpdateAutoSwitchUi();
            RefreshKeyVisuals(active);

            if (_selectedHid.HasValue)
                OpenConfigPanel(_selectedHid.Value);

            AppendLog($"🔄 Auto-switched profile → '{active.Name}' ({reason})");
            if (showHud)
                ShowHud($"Profile: {active.Name}", $"Page {active.CurrentPageIndex + 1} / {active.TotalPages}  •  {reason}", "🔄");
        }


        private void UpdateFolderBarUi()
        {
            var profile = _profileManager.GetActiveProfile();
            if (profile.CurrentFolderId != null &&
                profile.Folders != null &&
                profile.Folders.TryGetValue(profile.CurrentFolderId, out var fld))
            {
                BtnFolderBack.Visibility = Visibility.Visible;
                TxtFolderIndicator.Visibility = Visibility.Visible;
                TxtFolderIndicator.Text = $"📁 {fld.Name}";
            }
            else
            {
                BtnFolderBack.Visibility = Visibility.Collapsed;
                TxtFolderIndicator.Visibility = Visibility.Collapsed;
            }
        }

        private void BtnFolderBack_Click(object sender, RoutedEventArgs e)
        {
            var profile = _profileManager.GetActiveProfile();
            if (profile.FolderStack.Count == 0) return;

            CommitEditingBinding(announceLog: false);
            profile.FolderStack.Pop();
            UpdateFolderBarUi();
            RefreshKeyVisuals(profile);
            if (_selectedHid.HasValue) OpenConfigPanel(_selectedHid.Value);
        }

        private void OnFolderRequested(object? sender, (string FolderId, bool IsBack) req)
        {
            Dispatcher.BeginInvoke(() =>
            {
                var profile = _profileManager.GetActiveProfile();
                CommitEditingBinding(announceLog: false);
                if (req.IsBack)
                {
                    if (profile.FolderStack.Count > 0)
                        profile.FolderStack.Pop();
                }
                else if (!string.IsNullOrWhiteSpace(req.FolderId) &&
                         profile.Folders != null &&
                         profile.Folders.ContainsKey(req.FolderId))
                {
                    profile.FolderStack.Push(req.FolderId);
                    if (profile.Folders.TryGetValue(req.FolderId, out var fld))
                        ShowHud(profile.Name, $"📁 {fld.Name}", "📁");
                }

                UpdateFolderBarUi();
                RefreshKeyVisuals(profile);
                if (_selectedHid.HasValue) OpenConfigPanel(_selectedHid.Value);
            });
        }

        private void OnProfileSwitchRequested(object? sender, string profileId)
        {
            if (string.IsNullOrWhiteSpace(profileId)) return;
            Dispatcher.BeginInvoke(() =>
            {
                _autoSwitchedFromProfileId = null;
                SwitchToProfileById(profileId, showHud: true, reason: "Key Action");
            });
        }


        private bool _isPopulatingProfiles = false;

        private class ProfileListItem
        {
            public string Id { get; set; } = "";
            public string Name { get; set; } = "";
            public override string ToString() => Name;
        }

        private void PopulateProfileComboBox()
        {
            _isPopulatingProfiles = true;

            var list = _profileManager.ListProfiles()
                .Select(p => new ProfileListItem { Id = p.Id, Name = p.Name })
                .ToList();
            CmbProfile.ItemsSource = list;

            string activeId = _profileManager.GetActiveProfile().ProfileId;
            CmbProfile.SelectedItem = list.FirstOrDefault(p => p.Id == activeId);

            _isPopulatingProfiles = false;
        }

        private void CmbProfile_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isPopulatingProfiles) return;
            if (CmbProfile.SelectedItem is not ProfileListItem selected) return;

            if (selected.Id == _profileManager.GetActiveProfile().ProfileId) return;

            CloseConfigPanel();

            var profile = _profileManager.SwitchProfile(selected.Id);
            if (profile != null)
            {
                _autoSwitchedFromProfileId = null;
                UpdatePageBarUi();
                UpdateAutoSwitchUi();
                RefreshKeyVisuals(profile);
                AppendLog(L.F("log.switchprofile", profile.Name));
            }
        }

        private void BtnAddProfile_Click(object sender, RoutedEventArgs e)
        {
            string defaultName = L.F("profile.new.default", _profileManager.ListProfiles().Count + 1);
            string? name = PromptForText(L.T("profile.new.title"), L.T("profile.new.label"), defaultName);
            if (name == null) return;

            CloseConfigPanel();

            var profile = _profileManager.CreateNewProfile(name);
            PopulateProfileComboBox();
            RefreshKeyVisuals(profile);
            AppendLog(L.F("log.createprofile", name));
        }

        private void BtnRenameProfile_Click(object sender, RoutedEventArgs e)
        {
            var active = _profileManager.GetActiveProfile();
            string? newName = PromptForText(L.T("profile.rename.title"), L.T("profile.rename.label"), active.Name);
            if (newName == null || newName.Trim().Length == 0) return;

            active.Name = newName.Trim();
            _profileManager.SaveProfile(active);
            PopulateProfileComboBox();
            AppendLog(L.F("log.renameprofile", newName));
        }

        private void BtnDeleteProfile_Click(object sender, RoutedEventArgs e)
        {
            if (_profileManager.ListProfiles().Count <= 1)
            {
                System.Windows.MessageBox.Show(L.T("profile.delete.lastwarn"),
                    L.T("profile.delete.lastwarn.title"), MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var active = _profileManager.GetActiveProfile();
            var confirm = System.Windows.MessageBox.Show(
                L.F("profile.delete.confirm", active.Name),
                L.T("profile.delete.confirmtitle"), MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes) return;

            CloseConfigPanel();
            _dirtySaveTimer?.Stop();
            _profileDirty = false;

            string deletedId = active.ProfileId;
            string deletedName = active.Name;
            if (_autoSwitchedFromProfileId == deletedId)
                _autoSwitchedFromProfileId = null;

            _profileManager.DeleteProfile(deletedId);
            PopulateProfileComboBox();
            var newActive = _profileManager.GetActiveProfile();
            UpdatePageBarUi();
            UpdateFolderBarUi();
            UpdateAutoSwitchUi();
            RefreshKeyVisuals(newActive);
            AppendLog(L.F("log.deleteprofile", deletedName));
        }

        private void BtnExportProfile_Click(object sender, RoutedEventArgs e)
        {
            var profile = _profileManager.GetActiveProfile();
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                FileName = $"{profile.Name}.json",
                Filter = L.T("profile.export.filter")
            };
            if (dlg.ShowDialog() != true) return;

            string json = JsonSerializer.Serialize(profile, new JsonSerializerOptions { WriteIndented = true });
            System.IO.File.WriteAllText(dlg.FileName, json);
            AppendLog(L.F("log.exportprofile", dlg.FileName));
        }

        private void BtnImportProfile_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Filter = L.T("profile.import.filter")
            };
            if (dlg.ShowDialog() != true) return;

            try
            {
                string json = System.IO.File.ReadAllText(dlg.FileName);
                var imported = JsonSerializer.Deserialize<MacroProfile>(json,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (imported == null) throw new Exception("Cannot read profile");

                imported.ProfileId = Guid.NewGuid().ToString("N");
                _profileManager.SaveProfile(imported);
                _profileManager.SwitchProfile(imported.ProfileId);

                CloseConfigPanel();

                PopulateProfileComboBox();
                RefreshKeyVisuals(imported);
                AppendLog(L.F("log.importprofile", imported.Name));
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(L.F("profile.import.error", ex.Message),
                    L.T("profile.import.errortitle"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }


        private void MarkProfileDirty()
        {
            _profileDirty = true;
            if (_dirtySaveTimer == null)
            {
                _dirtySaveTimer = new System.Windows.Threading.DispatcherTimer();
                _dirtySaveTimer.Interval = TimeSpan.FromMilliseconds(2000);
                _dirtySaveTimer.Tick += (s, e) =>
                {
                    _dirtySaveTimer.Stop();
                    if (_profileDirty)
                    {
                        var profile = _profileManager.GetActiveProfile();
                        if (profile != null)
                            _profileManager.SaveProfile(profile);
                        _profileDirty = false;
                    }
                };
            }
            _dirtySaveTimer.Stop();
            _dirtySaveTimer.Start();
        }

    }
}
