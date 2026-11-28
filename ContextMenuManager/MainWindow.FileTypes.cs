using ContextMenuManager.Methods;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace ContextMenuManager
{
    public partial class MainWindow
    {
        private sealed record FileTypeEntry(string Title, Scenes Scene, string Extension = null);
        private sealed record FileTypeGroup(string Title, FileTypeEntry[] Children, Scenes? StandaloneScene = null);

        private FileTypeGroup[] fileTypeGroups;
        private FileTypeGroup[] FileTypeGroups => fileTypeGroups ??= LoadFileTypeGroups();
        private int selectedTypeChildIndex = -1;
        private bool updatingSidebar;

        private static FileTypeGroup[] CreateFileTypeGroups()
        {
            static FileTypeGroup Group(string title, string extensions, params FileTypeEntry[] leadingEntries)
            {
                var entries = extensions.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Select(extension => new FileTypeEntry(extension, Scenes.PresetExtension, "." + extension));
                return new FileTypeGroup(title, [.. leadingEntries, .. entries]);
            }

            return
            [
                new("lnk格式",
                    [new(AppString.SideBar.LnkFile ?? "lnk文件", Scenes.LnkFile),
                     new(AppString.SideBar.UwpLnk ?? "uwp lnk", Scenes.UwpLnk)]),
                Group("程序格式", "ocx drv bat cmd vbs js sys msi",
                    new("exe", Scenes.ExeFile),
                    new("dll", Scenes.DllFile)),
                null,
                Group("源码格式", "c cpp cc cxx h hpp java py js ts jsx tsx go rs rb php cs swift kt scala m mm lua pl r sql sh ps1"),
                Group("网页前端", "html htm css scss sass less vue svelte"),
                Group("标记配置", "xml json yaml yml toml ini cfg conf properties env"),
                Group("构建工程", "makefile cmake gradle pom sln csproj vcxproj pro cargo"),
                Group("文档说明", "md rst txt adoc tex"),
                Group("数据序列", "csv tsv parquet proto avsc"),
                Group("编程其它", "gitignore dockerfile patch diff log"),
                null,
                Group("常见图片", "jpg jpeg png gif ico webp bmp tiff tif heic psd raw"),
                Group("矢量图片", "svg ai eps wmf emf dxf"),
                null,
                Group("文字文档", "doc docx rtf txt odt wps pages tex md"),
                Group("表格文档", "xls xlsx csv ods et numbers"),
                Group("演示文档", "ppt pptx odp dps key"),
                Group("电子图书", "pdf epub mobi azw azw3 djvu"),
                Group("邮件日历", "eml msg pst ost ics vcf"),
                Group("思维导图", "one onenote mm xmind opml"),
                Group("其他办公", "vsd vsdx drawio mpp pub xps"),
                null,
                new(AppString.SideBar.UnknownType ?? "未知格式", [], Scenes.UnknownType),
                new(AppString.SideBar.CustomExtension ?? "自选格式", [], Scenes.CustomExtension),
                new(AppString.SideBar.PerceivedType ?? "感知类型", [], Scenes.PerceivedType),
                new(AppString.SideBar.DirectoryType ?? "目录类型", [], Scenes.DirectoryType),
                new(AppString.SideBar.MenuAnalysis ?? "菜单分析", [], Scenes.MenuAnalysis),
            ];
        }

        private void SetFileTypeChildren(int primaryIndex, int childIndex)
        {
            FileTypeChildren.ItemsSource = GetFileTypeGroup(primaryIndex)?.Children;
            FileTypeChildren.SelectedIndex = childIndex >= 0 && childIndex < FileTypeChildren.Items.Count ? childIndex : -1;
            if (primaryIndex >= 0) selectedTypeChildIndex = FileTypeChildren.SelectedIndex;
            if (FileTypeChildren.SelectedItem is { } item) FileTypeChildren.ScrollIntoView(item);
            UpdateFileTypeActions();
        }

        private void FileTypeChildren_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (updatingSidebar || selectingSearchResult || selectedToolBarIndex != 1 ||
                FileTypeChildren.SelectedIndex < 0) return;
            selectedTypeChildIndex = FileTypeChildren.SelectedIndex;
            UpdateFileTypeActions();
            SidebarSelectionChanged();
        }

        private void SwitchTypeItem()
        {
            var primaryIndex = SelectedCategoryIndex;
            if (GetFileTypeGroup(primaryIndex) is not { } group)
            {
                UpdateStatusText(DefaultText);
                return;
            }

            var entry = FileTypeChildren.SelectedItem as FileTypeEntry;
            if ((entry?.Scene ?? group.StandaloneScene) is not Scenes scene)
            {
                UpdateStatusText(group.Title);
                return;
            }

            ShellList.Scene = scene;
            ShellList.PresetExtension = entry?.Extension;
            ShellList.LoadItems();
            ShowControl(ShellList);
            UpdateStatusText(scene == Scenes.PresetExtension ? $"{group.Title} / {entry.Extension}" : GetStatusText(scene));
        }

        private IEnumerable<SearchLocation> GetFileTypeLocations()
        {
            for (var primary = 0; primary < FileTypeGroups.Length; primary++)
            {
                var group = FileTypeGroups[primary];
                if (group == null) continue;
                if (group.StandaloneScene is Scenes scene)
                    yield return new SearchLocation(scene, primary, group.Title);

                for (var child = 0; child < group.Children.Length; child++)
                {
                    var entry = group.Children[child];
                    yield return new SearchLocation(entry.Scene, primary, $"{group.Title} / {entry.Title}", child, entry.Extension);
                }
            }
        }

        private void SelectSidebarLocation(SearchLocation location)
        {
            updatingSidebar = true;
            try
            {
                SideBar.SelectedIndex = location.PrimaryIndex + SidebarOffset;
                if (SideBar.SelectedItem is { } item) SideBar.ScrollIntoView(item);
                if (selectedToolBarIndex == 1) SetFileTypeChildren(location.PrimaryIndex, location.ChildIndex);
            }
            finally
            {
                updatingSidebar = false;
            }
        }
    }
}
