using ContextMenuManager.Controls;
using ContextMenuManager.Controls.Interfaces;
using ContextMenuManager.Methods;
using iNKORE.UI.WPF.Modern.Controls;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Threading;

namespace ContextMenuManager
{
    public partial class MainWindow
    {
        private readonly HashSet<MyUserControl> selectedMenuRows = [];
        private MyUserControl selectionAnchor;
        private bool updatingMenuSelection;
        private bool applyingMenuSelection;

        private void InitializeMenuSelection()
        {
            var label = IsChinese ? "批量启用或禁用所选项目" : "Enable or disable selected items";
            MenuSelectionToggle.ToolTip = label;
            System.Windows.Automation.AutomationProperties.SetName(MenuSelectionToggle, label);
            MenuSelectionDelete.Content = AppString.Menu.Delete ?? (IsChinese ? "删除" : "Delete");
            MenuSelectionDelete.ToolTip = IsChinese ? "永久删除选中的菜单项" : "Permanently delete selected menu entries";
            SearchSelectAll.Content = IsChinese ? "全选" : "Select all";
            SearchSelectNone.Content = IsChinese ? "全不选" : "Deselect all";
            SearchInvertSelection.Content = IsChinese ? "反选" : "Invert";
            MenuContentArea.AddHandler(ToggleSwitch.ToggledEvent, new RoutedEventHandler(MenuRowToggle_Toggled));
        }

        private void UpdateSelectionColors(bool dark)
        {
            SolidColorBrush CreateBrush(byte red, byte green, byte blue)
            {
                var brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
                brush.Freeze();
                return brush;
            }

            var selected = dark ? CreateBrush(39, 79, 125) : CreateBrush(195, 224, 255);
            var hovered = dark ? CreateBrush(47, 94, 146) : CreateBrush(176, 213, 252);
            Resources["MenuRowSelectedBrush"] = selected;
            Resources["ListViewItemBackgroundSelected"] = selected;
            Resources["ListViewItemBackgroundSelectedPointerOver"] = hovered;
            Resources["ListViewItemBackgroundSelectedPressed"] = hovered;
            Resources["ListViewItemSelectedBackgroundThemeBrush"] = selected;
            Resources["ListViewItemSelectedPointerOverBackgroundThemeBrush"] = hovered;
        }

        private IEnumerable<MyUserControl> MenuRowsInDisplayOrder()
        {
            if (InteractiveSearchResults.Visibility == Visibility.Visible)
                return InteractiveSearchGroups.Children.OfType<StackPanel>()
                    .SelectMany(section => section.Children.OfType<MyList>())
                    .SelectMany(list => list.Controls)
                    .Where(IsSelectableMenuRow);

            return WpfContentHost.Visibility == Visibility.Visible && currentListControl is MyList list
                ? list.Controls.Where(IsSelectableMenuRow)
                : [];
        }

        private static bool IsSelectableMenuRow(MyUserControl row) =>
            row.Visibility == Visibility.Visible && (IsSearchItem(row.Item) ||
                row.Item is FoldGroupItem and IChkVisibleItem);

        private static DependencyObject InputParent(DependencyObject element) => element switch
        {
            Visual or Visual3D => VisualTreeHelper.GetParent(element),
            FrameworkContentElement content => content.Parent,
            ContentElement content => ContentOperations.GetParent(content),
            _ => LogicalTreeHelper.GetParent(element),
        };

        private void MenuContent_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var clickPath = new List<DependencyObject>();
            for (var element = e.OriginalSource as DependencyObject; element != null; element = InputParent(element))
            {
                if (element is MyUserControl row)
                {
                    if (clickPath.Any(row.Item.IsRowAction)) return;
                    var modifiers = Keyboard.Modifiers;
                    if (!SelectMenuRow(row, modifiers)) return;
                    if (modifiers == ModifierKeys.None && e.ClickCount == 2 && row.Item.SearchNavigation is { } navigate)
                    {
                        e.Handled = true;
                        navigate();
                    }
                    else if ((modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) != 0)
                    {
                        e.Handled = true;
                    }
                    return;
                }
                if (element == MenuContentArea || element is ButtonBase or ToggleSwitch or TextBoxBase) return;
                clickPath.Add(element);
            }
        }

        private bool SelectMenuRow(MyUserControl row, ModifierKeys modifiers)
        {
            var rows = MenuRowsInDisplayOrder().ToList();
            var index = rows.IndexOf(row);
            if (index < 0) return false;

            var control = (modifiers & ModifierKeys.Control) != 0;
            var shift = (modifiers & ModifierKeys.Shift) != 0;
            var anchorIndex = shift ? rows.IndexOf(selectionAnchor) : -1;
            if (anchorIndex >= 0)
            {
                if (!control) ClearMenuSelection(keepAnchor: true);
                for (var i = Math.Min(index, anchorIndex); i <= Math.Max(index, anchorIndex); i++)
                    SetMenuRowSelected(rows[i], true);
            }
            else
            {
                var select = !control || !selectedMenuRows.Contains(row);
                if (!control) ClearMenuSelection();
                SetMenuRowSelected(row, select);
                selectionAnchor = row;
            }
            RefreshMenuSelection();
            return true;
        }

        private void SetMenuRowSelected(MyUserControl row, bool selected)
        {
            var changed = selected ? selectedMenuRows.Add(row) : selectedMenuRows.Remove(row);
            if (!changed) return;
            row.SetMenuSelected(selected);
            if (selected)
            {
                row.Unloaded += SelectedRow_Unloaded;
                row.IsVisibleChanged += SelectedRow_IsVisibleChanged;
            }
            else
            {
                row.Unloaded -= SelectedRow_Unloaded;
                row.IsVisibleChanged -= SelectedRow_IsVisibleChanged;
            }
        }

        private void SelectedRow_Unloaded(object sender, RoutedEventArgs e) =>
            Dispatcher.InvokeAsync(RefreshMenuSelection, DispatcherPriority.Loaded);

        private void SelectedRow_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e) =>
            Dispatcher.InvokeAsync(RefreshMenuSelection, DispatcherPriority.Loaded);

        private void ClearMenuSelection(bool keepAnchor = false)
        {
            foreach (var row in selectedMenuRows.ToArray()) SetMenuRowSelected(row, false);
            if (!keepAnchor) selectionAnchor = null;
        }

        private void SetMenuSelectionBarVisible(bool visible)
        {
            MenuSelectionBar.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            RefreshMenuSelection();
        }

        private IChkVisibleItem[] SelectedToggleItems() => selectedMenuRows.Select(row => row.Item)
            .OfType<IChkVisibleItem>().Where(item => item.ChkVisible is { IsEnabled: true, Visibility: Visibility.Visible }).ToArray();

        private bool InInteractiveSearch => SearchIsActive && InteractiveSearchResults.Visibility == Visibility.Visible;

        private void SearchSelectAll_Click(object sender, RoutedEventArgs e) => ApplySearchSelection(_ => true);

        private void SearchSelectNone_Click(object sender, RoutedEventArgs e) => ApplySearchSelection(_ => false);

        private void SearchInvertSelection_Click(object sender, RoutedEventArgs e) => ApplySearchSelection(selected => !selected);

        private void ApplySearchSelection(Func<bool, bool> select)
        {
            if (applyingMenuSelection || !InInteractiveSearch) return;
            foreach (var row in MenuRowsInDisplayOrder())
                SetMenuRowSelected(row, select(selectedMenuRows.Contains(row)));

            selectionAnchor = null;
            RefreshMenuSelection();
        }

        private static bool CanDeleteMenuRow(MyUserControl row) =>
            row.Item is ITsiDeleteItem { TsiDeleteMe: { IsEnabled: true } } &&
            row.Item is not (ShellItem { CanDelete: false } or ShellExItem { CanDelete: false });

        private void MenuSelectionDelete_Click(object sender, RoutedEventArgs e)
        {
            if (applyingMenuSelection || !InInteractiveSearch) return;
            var rows = MenuRowsInDisplayOrder().Where(selectedMenuRows.Contains).ToArray();
            var deletable = rows.Where(CanDeleteMenuRow).ToArray();
            if (deletable.Length == 0) return;

            // The same registration can appear in more than one search section.
            var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var targets = deletable.Select(row => row.Item).Where(item =>
            {
                var path = item switch
                {
                    ITsiRegDeleteItem reg => reg.RegPath,
                    SendToItem sendTo => sendTo.FilePath,
                    WinXItem winX => winX.FilePath,
                    _ => null
                };
                return string.IsNullOrEmpty(path) || seenPaths.Add(path);
            }).ToArray();

            var message = IsChinese
                ? $"确定永久删除选中的 {targets.Length} 个菜单项？\n此操作不会创建备份，删除后无法恢复。"
                : $"Permanently delete {targets.Length} selected menu entries?\nNo backup will be created. This action cannot be undone.";
            var skipped = rows.Length - deletable.Length;
            if (skipped > 0)
                message += IsChinese ? $"\n另有 {skipped} 个选中项无法删除。" : $"\n{skipped} other selected entries cannot be deleted.";

            var title = IsChinese ? "确认永久删除" : "Confirm permanent deletion";
            if (System.Windows.MessageBox.Show(this, message, title, MessageBoxButton.OKCancel,
                MessageBoxImage.Warning, MessageBoxResult.Cancel) != MessageBoxResult.OK) return;

            var failed = 0;
            applyingMenuSelection = true;
            try
            {
                foreach (var item in targets)
                {
                    try
                    {
                        var regPath = (item as ITsiRegDeleteItem)?.RegPath;
                        ((ITsiDeleteItem)item).DeleteMe();
                        if (regPath != null && RegistryEx.KeyExists(regPath))
                        {
                            failed++;
                            continue;
                        }
                        item.List.RemoveItem(item);
                        item.Dispose();
                    }
                    catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or SecurityException
                        or COMException or ArgumentException or InvalidOperationException)
                    {
                        failed++;
                    }
                }
            }
            finally
            {
                applyingMenuSelection = false;
                ResetTabSearch(restart: false);
                if (SearchIsActive) QueueTabSearch(selectSearchEntry: false);
            }

            if (failed > 0)
                AppMessageBox.Show(IsChinese ? $"有 {failed} 个菜单项未能删除。" : $"{failed} menu entries could not be deleted.",
                    icon: MessageBoxImage.Warning);
        }

        private void RefreshMenuSelection()
        {
            if (applyingMenuSelection) return;
            var inSearch = InInteractiveSearch;
            var visibleRowCount = 0;
            if (inSearch || selectedMenuRows.Count > 0)
            {
                var visibleRows = MenuRowsInDisplayOrder().ToHashSet();
                visibleRowCount = visibleRows.Count;
                foreach (var row in selectedMenuRows.Where(row => !visibleRows.Contains(row)).ToArray())
                    SetMenuRowSelected(row, false);
            }
            var toggles = SelectedToggleItems();
            var enabled = toggles.Count(item => item.ChkVisible.IsOn);
            var mixed = enabled > 0 && enabled < toggles.Length;
            var count = selectedMenuRows.Count;
            MenuSelectionText.Text = count == 0
                ? (IsChinese ? "Ctrl 多选 · Shift 连选" : "Ctrl-click to select · Shift-click for a range")
                : (IsChinese ? $"已选 {count} 项" : $"{count} selected") +
                  (mixed ? (IsChinese ? " · 状态混合" : " · Mixed states") : string.Empty);

            updatingMenuSelection = true;
            try
            {
                var searchActionsVisibility = inSearch ? Visibility.Visible : Visibility.Collapsed;
                SearchSelectionActions.Visibility = MenuSelectionDelete.Visibility = searchActionsVisibility;
                SearchSelectAll.IsEnabled = visibleRowCount > count;
                SearchSelectNone.IsEnabled = count > 0;
                SearchInvertSelection.IsEnabled = visibleRowCount > 0;
                MenuSelectionDelete.IsEnabled = inSearch && selectedMenuRows.Any(CanDeleteMenuRow);
                MenuSelectionToggle.IsEnabled = toggles.Length > 0;
                MenuSelectionToggle.IsOn = toggles.Length > 0 && enabled == toggles.Length;
            }
            finally
            {
                updatingMenuSelection = false;
            }
        }

        private void MenuRowToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (e.OriginalSource is VisibleCheckBox && selectedMenuRows.Count > 0) RefreshMenuSelection();
        }

        private void MenuSelectionToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (updatingMenuSelection || applyingMenuSelection || !MenuSelectionToggle.IsEnabled) return;
            var turnOn = MenuSelectionToggle.IsOn;
            var failed = 0;
            applyingMenuSelection = true;
            try
            {
                foreach (var item in SelectedToggleItems())
                {
                    try
                    {
                        if (!item.ChkVisible.TrySetMenuVisibility(item, turnOn)) failed++;
                    }
                    catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or SecurityException or COMException)
                    {
                        failed++;
                    }
                }
            }
            finally
            {
                applyingMenuSelection = false;
                RefreshMenuSelection();
            }
            if (failed > 0) UpdateStatusText(IsChinese
                ? $"{failed} 项未能切换到所请求的状态"
                : $"{failed} items could not be switched to the requested state");
        }
    }
}
