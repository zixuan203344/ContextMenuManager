using ContextMenuManager.Methods;
using iNKORE.UI.WPF.Modern.Controls;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Button = System.Windows.Controls.Button;
using TextBox = System.Windows.Controls.TextBox;

namespace ContextMenuManager
{
    public partial class MainWindow
    {
        private static string FileTypeConfigPath => Path.Combine(AppConfig.ConfigDir, "FileTypes.json");
        private static readonly JsonSerializerOptions FileTypeJsonOptions = new()
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
        };

        private FileTypeGroup GetFileTypeGroup(int index) =>
            index >= 0 && index < FileTypeGroups.Length ? FileTypeGroups[index] : null;

        private static FileTypeGroup[] LoadFileTypeGroups()
        {
            try
            {
                if (File.Exists(FileTypeConfigPath))
                {
                    var groups = JsonSerializer.Deserialize<FileTypeGroup[]>(File.ReadAllText(FileTypeConfigPath), FileTypeJsonOptions);
                    if (groups != null && groups.All(IsValidFileTypeGroup)) return groups;
                    Trace.TraceWarning("The file type navigation configuration is invalid.");
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                Trace.TraceWarning(ex.Message);
            }
            return CreateFileTypeGroups();
        }

        private static bool IsValidFileTypeGroup(FileTypeGroup group)
        {
            if (group == null) return true;
            if (string.IsNullOrWhiteSpace(group.Title) || group.Children == null) return false;
            if (group.StandaloneScene != null)
                return group.Children.Length == 0 && group.StandaloneScene is
                    Scenes.UnknownType or Scenes.CustomExtension or Scenes.PerceivedType or Scenes.DirectoryType or Scenes.MenuAnalysis;

            return group.Children.All(entry => entry != null && !string.IsNullOrWhiteSpace(entry.Title) &&
                (entry.Scene == Scenes.PresetExtension
                    ? TryNormalizeExtension(entry.Extension, out var normalized) && normalized == entry.Extension
                    : entry.Extension == null && entry.Scene is Scenes.LnkFile or Scenes.UwpLnk or Scenes.ExeFile or Scenes.DllFile));
        }

        private void SaveFileTypeGroups(FileTypeGroup[] groups, int groupIndex, int childIndex)
        {
            var path = FileTypeConfigPath;
            var tempPath = $"{path}.{Guid.NewGuid():N}.tmp";
            try
            {
                Directory.CreateDirectory(AppConfig.ConfigDir);
                File.WriteAllText(tempPath, JsonSerializer.Serialize(groups, FileTypeJsonOptions));
                File.Move(tempPath, path, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                try { File.Delete(tempPath); }
                catch (Exception cleanupEx) when (cleanupEx is IOException or UnauthorizedAccessException)
                {
                    Trace.TraceWarning(cleanupEx.Message);
                }
                var message = IsChinese ? "保存文件类型分类失败。" : "Could not save the file type categories.";
                AppMessageBox.Show($"{message}\n{ex.Message}", icon: MessageBoxImage.Error);
                return;
            }

            fileTypeGroups = groups;
            lastItemIndex[1] = groupIndex;
            selectedTypeChildIndex = childIndex;
            SwitchTab();
            if (SideBar.SelectedItem is { } item) SideBar.ScrollIntoView(item);
        }

        private void InitializeFileTypeActions()
        {
            static void Label(Button button, string chinese, string english)
            {
                var text = IsChinese ? chinese : english;
                button.ToolTip = text;
                AutomationProperties.SetName(button, text);
            }

            Label(AddFileTypeGroupButton, "新增一级分类", "Add category");
            Label(EditFileTypeGroupButton, "编辑一级分类", "Edit category");
            Label(DeleteFileTypeGroupButton, "删除一级分类", "Delete category");
            Label(AddFileTypeEntryButton, "新增二级条目", "Add file type");
            Label(EditFileTypeEntryButton, "编辑二级条目", "Edit file type");
            Label(DeleteFileTypeEntryButton, "删除二级条目", "Delete file type");
            UpdateFileTypeActions();
        }

        private void UpdateFileTypeActions()
        {
            var group = selectedToolBarIndex == 1 ? GetFileTypeGroup(SelectedCategoryIndex) : null;
            EditFileTypeGroupButton.IsEnabled = DeleteFileTypeGroupButton.IsEnabled = group != null;
            AddFileTypeEntryButton.IsEnabled = group is { StandaloneScene: null };
            EditFileTypeEntryButton.IsEnabled = DeleteFileTypeEntryButton.IsEnabled =
                AddFileTypeEntryButton.IsEnabled && FileTypeChildren.SelectedItem is FileTypeEntry;
        }

        private void AddFileTypeGroup_Click(object sender, RoutedEventArgs e) => EditFileTypeGroup(add: true);
        private void EditFileTypeGroup_Click(object sender, RoutedEventArgs e) => EditFileTypeGroup(add: false);
        private void AddFileTypeEntry_Click(object sender, RoutedEventArgs e) => EditFileTypeEntry(add: true);
        private void EditFileTypeEntry_Click(object sender, RoutedEventArgs e) => EditFileTypeEntry(add: false);

        private void EditFileTypeGroup(bool add)
        {
            int index = SelectedCategoryIndex;
            var group = GetFileTypeGroup(index);
            if (!add && group == null) return;

            var button = add ? AddFileTypeGroupButton : EditFileTypeGroupButton;
            var edit = ShowFileTypeEditor((string)button.ToolTip, add ? null : group.Title);
            if (edit == null) return;

            if (add)
            {
                SaveFileTypeGroups([.. FileTypeGroups, new(edit.Value.Title, [])], FileTypeGroups.Length, -1);
                return;
            }

            var groups = (FileTypeGroup[])FileTypeGroups.Clone();
            groups[index] = group with { Title = edit.Value.Title };
            SaveFileTypeGroups(groups, index, FileTypeChildren.SelectedIndex);
        }

        private void DeleteFileTypeGroup_Click(object sender, RoutedEventArgs e)
        {
            int index = SelectedCategoryIndex;
            var group = GetFileTypeGroup(index);
            if (group == null || !ConfirmFileTypeDeletion(group.Title, isGroup: true)) return;

            var groups = FileTypeGroups.Where((_, i) => i != index).ToArray();
            int next = Array.FindIndex(groups, index, candidate => candidate != null);
            if (next < 0) next = Array.FindLastIndex(groups, candidate => candidate != null);
            SaveFileTypeGroups(groups, next, -1);
        }

        private void EditFileTypeEntry(bool add)
        {
            int groupIndex = SelectedCategoryIndex;
            if (GetFileTypeGroup(groupIndex) is not { StandaloneScene: null } group) return;
            int childIndex = FileTypeChildren.SelectedIndex;
            var entry = FileTypeChildren.SelectedItem as FileTypeEntry;
            if (!add && entry == null) return;

            var button = add ? AddFileTypeEntryButton : EditFileTypeEntryButton;
            var edit = ShowFileTypeEditor((string)button.ToolTip, add ? null : entry.Title,
                editExtension: true, existingEntry: add ? null : entry);
            if (edit == null) return;

            var updated = edit.Value.Extension.Length == 0
                ? entry with { Title = edit.Value.Title }
                : CreateFileTypeEntry(edit.Value.Title, edit.Value.Extension);

            if (add)
            {
                SaveFileTypeChildren(groupIndex, group, [.. group.Children, updated], group.Children.Length);
                return;
            }

            var children = (FileTypeEntry[])group.Children.Clone();
            children[childIndex] = updated;
            SaveFileTypeChildren(groupIndex, group, children, childIndex);
        }

        private void DeleteFileTypeEntry_Click(object sender, RoutedEventArgs e)
        {
            int groupIndex = SelectedCategoryIndex;
            int childIndex = FileTypeChildren.SelectedIndex;
            if (GetFileTypeGroup(groupIndex) is not { StandaloneScene: null } group ||
                FileTypeChildren.SelectedItem is not FileTypeEntry entry ||
                !ConfirmFileTypeDeletion(entry.Title, isGroup: false)) return;

            var children = group.Children.Where((_, i) => i != childIndex).ToArray();
            SaveFileTypeChildren(groupIndex, group, children, Math.Min(childIndex, children.Length - 1));
        }

        private void SaveFileTypeChildren(int index, FileTypeGroup group, FileTypeEntry[] children, int selectedChild)
        {
            var groups = (FileTypeGroup[])FileTypeGroups.Clone();
            groups[index] = group with { Children = children };
            SaveFileTypeGroups(groups, index, selectedChild);
        }

        private static bool ConfirmFileTypeDeletion(string title, bool isGroup)
        {
            var message = isGroup
                ? (IsChinese ? $"删除分类「{title}」及其中的条目？" : $"Delete the category “{title}” and its entries?")
                : (IsChinese ? $"删除条目「{title}」？" : $"Delete the file type “{title}”?");
            return AppMessageBox.Show(message, button: MessageBoxButton.YesNo, icon: MessageBoxImage.Question)
                == MessageBoxResult.Yes;
        }

        private static string GetFileTypeExtension(FileTypeEntry entry) => entry?.Scene switch
        {
            Scenes.LnkFile => ".lnk",
            Scenes.ExeFile => ".exe",
            Scenes.DllFile => ".dll",
            _ => entry?.Extension ?? string.Empty,
        };

        private static FileTypeEntry CreateFileTypeEntry(string title, string extension) => extension switch
        {
            ".lnk" => new(title, Scenes.LnkFile),
            ".exe" => new(title, Scenes.ExeFile),
            ".dll" => new(title, Scenes.DllFile),
            _ => new(title, Scenes.PresetExtension, extension),
        };

        private static bool TryNormalizeExtension(string input, out string extension)
        {
            extension = null;
            var value = (input ?? string.Empty).Trim();
            if (value.StartsWith('.')) value = value[1..];
            if (value.Length == 0 || value.Contains('.') || value.Any(char.IsWhiteSpace) ||
                value.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return false;
            extension = "." + value.ToLowerInvariant();
            return true;
        }

        private (string Title, string Extension)? ShowFileTypeEditor(string caption, string title,
            bool editExtension = false, FileTypeEntry existingEntry = null)
        {
            var dialog = ContentDialogHost.CreateDialog(caption, this);
            var panel = new StackPanel { MinWidth = 260 };
            var titleBox = new TextBox { Text = title ?? string.Empty };
            AddField(IsChinese ? "显示名称" : "Display name", titleBox);

            var extensionBox = new TextBox { Text = GetFileTypeExtension(existingEntry) };
            var keepUwpScene = existingEntry?.Scene == Scenes.UwpLnk;
            if (editExtension)
            {
                AddField(IsChinese ? "扩展名（如 .txt）" : "Extension (e.g. .txt)", extensionBox);
                if (keepUwpScene)
                    panel.Children.Add(new TextBlock
                    {
                        Text = IsChinese ? "留空保留 UWP 快捷方式入口。" : "Leave blank to keep the UWP shortcut entry.",
                        TextWrapping = TextWrapping.Wrap,
                    });
            }

            dialog.Content = panel;
            titleBox.TextChanged += (_, _) => ValidateInput();
            extensionBox.TextChanged += (_, _) => ValidateInput();
            ValidateInput();
            if (ContentDialogHost.ShowContentDialog(dialog, this) != ContentDialogResult.Primary) return null;

            TryNormalizeExtension(extensionBox.Text, out var extension);
            return (titleBox.Text.Trim(), extension ?? string.Empty);

            void ValidateInput()
            {
                dialog.IsPrimaryButtonEnabled = !string.IsNullOrWhiteSpace(titleBox.Text) &&
                    (!editExtension || TryNormalizeExtension(extensionBox.Text, out _) ||
                        (keepUwpScene && string.IsNullOrWhiteSpace(extensionBox.Text)));
            }

            void AddField(string label, TextBox box)
            {
                panel.Children.Add(new Label { Content = label, Target = box, Padding = new Thickness(0, 0, 0, 4) });
                box.Margin = new Thickness(0, 0, 0, 10);
                panel.Children.Add(box);
            }
        }
    }
}
