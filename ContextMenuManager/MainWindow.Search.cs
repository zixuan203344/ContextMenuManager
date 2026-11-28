using ContextMenuManager.Controls;
using ContextMenuManager.Controls.Interfaces;
using ContextMenuManager.Methods;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace ContextMenuManager
{
    public partial class MainWindow
    {
        private static readonly Scenes?[][] SearchScenes =
        [
            [Scenes.File, Scenes.Folder, Scenes.Directory, Scenes.Background, Scenes.Desktop, Scenes.Drive,
                Scenes.AllObjects, Scenes.Computer, Scenes.RecycleBin, Scenes.Library, null, Scenes.New,
                Scenes.SendTo, Scenes.OpenWith, null, Scenes.WinX],
            [],
            [Scenes.EnhanceMenu, Scenes.DetailedEdit, null, Scenes.DragDrop, Scenes.PublicReferences,
                Scenes.InternetExplorer, null, Scenes.GuidBlocked, Scenes.CustomRegPath],
        ];

        private readonly SearchService tabSearch = new();
        private readonly Dictionary<MyListItem, TabSearchHit> searchOrigins = [];
        private readonly List<SearchSource> interactiveSources = [];
        private readonly Dictionary<MyUserControl, Visibility> filteredVisibility = [];
        private DispatcherTimer searchTimer;
        private bool searchIndexReady;
        private bool buildingSearchIndex;
        private int searchGeneration;
        private bool selectingSearchResult;
        private Grid searchBoxHost;
        private Border searchActivityBorder;
        private RotateTransform searchActivityRotation;

        private bool HasSearchEntry => selectedToolBarIndex is 0 or 1;
        private int SidebarOffset => HasSearchEntry ? 1 : 0;
        private int SelectedCategoryIndex => SideBar.SelectedIndex - SidebarOffset;
        private static bool IsChinese => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh";
        private static string SearchListLabel => IsChinese ? "搜索列表" : "Search Results";

        private bool SearchIsActive => selectedToolBarIndex < SearchScenes.Length
            && !string.IsNullOrWhiteSpace(SearchBox?.Text);

        private sealed record SearchLocation(Scenes Scene, int PrimaryIndex, string Category, int ChildIndex = -1, string Extension = null);
        private sealed record SearchSource(SearchLocation[] Locations, MyList List);

        private sealed record TabSearchHit(SearchLocation Location, string Title, string Identity)
        {
            public string DisplayText => $"{Title}    ·    {Location.Category}";
        }

        private sealed class SearchIndexItem : MyListItem, ISearchable
        {
            private readonly string[] keywords;
            private readonly int priority;

            public SearchIndexItem(MyListItem source) : base(null)
            {
                Text = source.Text;
                SubText = source.SubText;
                if (source is ISearchable searchable)
                {
                    keywords = searchable.GetSearchKeywords();
                    priority = searchable.GetSearchPriority();
                }
            }

            public string[] GetSearchKeywords() => keywords;
            public int GetSearchPriority() => priority;
        }

        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (SearchIsActive) QueueTabSearch();
            else if (SideBar.SelectedIndex >= 0)
            {
                ResetTabSearch();
                if (HasSearchEntry && SelectedCategoryIndex < 0)
                {
                    updatingSidebar = true;
                    try
                    {
                        SideBar.SelectedIndex = lastItemIndex[selectedToolBarIndex] + SidebarOffset;
                        if (selectedToolBarIndex == 1) SetFileTypeChildren(SelectedCategoryIndex, selectedTypeChildIndex);
                    }
                    finally
                    {
                        updatingSidebar = false;
                    }
                }
                SwitchItem();
            }
        }

        private Grid CreateSearchBoxHost()
        {
            searchActivityRotation = new RotateTransform(0, 0.5, 0.5);
            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1),
                RelativeTransform = searchActivityRotation,
                GradientStops =
                [
                    new GradientStop(Color.FromRgb(0x27, 0xC9, 0xF3), 0),
                    new GradientStop(Color.FromRgb(0x68, 0x6D, 0xFF), 0.32),
                    new GradientStop(Color.FromRgb(0xE8, 0x55, 0xBD), 0.64),
                    new GradientStop(Color.FromRgb(0x27, 0xC9, 0xF3), 1),
                ],
            };
            searchActivityBorder = new Border
            {
                BorderBrush = brush,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(6),
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed,
            };
            SearchBox.Margin = new Thickness(2);
            searchBoxHost = new Grid();
            searchBoxHost.Children.Add(SearchBox);
            searchBoxHost.Children.Add(searchActivityBorder);
            return searchBoxHost;
        }

        private void SetSearchActivity(bool active)
        {
            if (searchActivityBorder == null || active == (searchActivityBorder.Visibility == Visibility.Visible)) return;
            searchActivityBorder.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
            searchActivityRotation.BeginAnimation(RotateTransform.AngleProperty, active
                ? new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1.4)) { RepeatBehavior = RepeatBehavior.Forever }
                : null);
        }

        private void ResetTabSearch(bool restart = true)
        {
            ClearMenuSelection();
            SetMenuSelectionBarVisible(false);
            searchTimer?.Stop();
            SetSearchActivity(false);
            searchGeneration++;
            tabSearch.Clear();
            searchOrigins.Clear();
            InteractiveSearchResults.Visibility = Visibility.Collapsed;
            InteractiveSearchGroups.Children.Clear();
            foreach (var source in interactiveSources) source.List.ClearItems();
            interactiveSources.Clear();
            searchIndexReady = false;
            buildingSearchIndex = false;
            ClearCategoryFilter();
            SearchResultsList.ItemsSource = null;
            SearchResultsList.Visibility = Visibility.Collapsed;
            if (restart && SearchIsActive) QueueTabSearch();
        }

        private void QueueTabSearch(bool selectSearchEntry = true)
        {
            ClearMenuSelection();
            ClearCategoryFilter();
            if (selectSearchEntry && HasSearchEntry && SelectedCategoryIndex >= 0)
            {
                updatingSidebar = true;
                try
                {
                    SideBar.SelectedIndex = 0;
                    SideBar.ScrollIntoView(SideBar.SelectedItem);
                    if (selectedToolBarIndex == 1) SetFileTypeChildren(-1, -1);
                }
                finally
                {
                    updatingSidebar = false;
                }
            }
            ShowSearchView();
            SetSearchActivity(true);
            if (searchTimer == null)
            {
                searchTimer = new DispatcherTimer(DispatcherPriority.Background)
                {
                    Interval = TimeSpan.FromMilliseconds(160)
                };
                searchTimer.Tick += async (_, _) =>
                {
                    searchTimer.Stop();
                    await ShowTabSearchResultsAsync();
                };
            }
            searchTimer.Stop();
            searchTimer.Start();
        }

        private void ShowSearchView()
        {
            WpfContentHost.Visibility = Visibility.Collapsed;
            InteractiveSearchResults.Visibility = HasSearchEntry ? Visibility.Visible : Visibility.Collapsed;
            SearchResultsList.Visibility = HasSearchEntry ? Visibility.Collapsed : Visibility.Visible;
            if (!HasSearchEntry) SearchResultsList.ItemsSource = null;
            if (!SearchIsActive) UpdateStatusText(DefaultText);
            SetMenuSelectionBarVisible(HasSearchEntry);
        }

        private async System.Threading.Tasks.Task ShowTabSearchResultsAsync()
        {
            if (!SearchIsActive || buildingSearchIndex) return;
            var generation = searchGeneration;
            buildingSearchIndex = true;
            try
            {
                if (!searchIndexReady)
                {
                    var locations = selectedToolBarIndex == 1 ? GetFileTypeLocations()
                        : SearchScenes[selectedToolBarIndex].Select((scene, index) => scene is Scenes value
                            ? new SearchLocation(value, index, SideBar.Items[index + SidebarOffset] as string) : null)
                            .Where(location => location != null);
                    foreach (var group in locations.GroupBy(location => (location.Scene, location.Extension)))
                    {
                        await Dispatcher.Yield(DispatcherPriority.Background);
                        if (searchGeneration != generation || !SearchIsActive) return;
                        IndexSearchSource(group.ToArray());
                    }
                    if (!HasSearchEntry) tabSearch.Initialize(searchOrigins.Keys);
                    searchIndexReady = true;
                }

                if (HasSearchEntry) ShowInteractiveCategory();
                else
                {
                    var results = tabSearch.Search(SearchBox.Text).Select(result => searchOrigins[result.Item]).ToArray();
                    SearchResultsList.ItemsSource = results;
                    ShowSearchStatus(results.Length, tabSearch.TotalItemCount);
                }
            }
            finally
            {
                if (searchGeneration == generation)
                {
                    buildingSearchIndex = false;
                    searchTimer.Stop();
                    SetSearchActivity(false);
                }
            }
        }

        private void IndexSearchSource(SearchLocation[] locations)
        {
            var location = locations[0];
            var list = CreateSearchList(location.Scene, location.Extension);
            var keepList = false;
            try
            {
                if (HasSearchEntry)
                {
                    list.PrepareSearchResults();
                    list.UseCompactRows(selectedToolBarIndex == 0);
                }
                LoadSearchList(list);
                var items = list.Controls.Select(row => row.Item).Where(IsSearchItem);
                if (HasSearchEntry)
                {
                    if (!items.Any(HasMenuActions)) return;
                    interactiveSources.Add(new SearchSource(locations, list));
                    keepList = true;
                }
                else
                {
                    foreach (var item in items)
                    {
                        var identity = SearchIdentity(item);
                        searchOrigins.Add(new SearchIndexItem(item), new TabSearchHit(location, item.Text, identity));
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or COMException)
            {
                Debug.WriteLine(ex);
            }
            finally
            {
                if (!keepList) list.ClearItems();
            }
        }

        private static bool HasMenuActions(MyListItem item) =>
            item is IChkVisibleItem { ChkVisible: not null } and IBtnShowMenuItem { BtnShowMenu: not null };

        private void ShowInteractiveCategory(MyListItem selectedItem = null)
        {
            if (!searchIndexReady) return;
            ClearMenuSelection();
            ShowSearchView();

            var primary = SelectedCategoryIndex;
            var child = selectedToolBarIndex == 1 ? FileTypeChildren.SelectedIndex : -1;
            var sources = interactiveSources.Select(source => (
                Source: source,
                Locations: source.Locations.Where(location => primary < 0 ||
                    (location.PrimaryIndex == primary && (child < 0 || location.ChildIndex == child))).ToArray()))
                .Where(entry => entry.Locations.Length > 0).ToArray();
            var allItems = sources.SelectMany(entry => entry.Source.List.Controls)
                .Select(row => row.Item).Where(item => IsSearchItem(item) && HasMenuActions(item));
            tabSearch.Initialize(allItems);
            var results = tabSearch.Search(SearchBox.Text);
            var groups = results.GroupBy(result => result.Item.List)
                .ToDictionary(group => group.Key, group => group.Select(result => result.Item).ToHashSet());

            // Detach only the list hosts. Rows stay in their original list so menu actions keep their owner and order.
            foreach (var panel in InteractiveSearchGroups.Children.OfType<StackPanel>()) panel.Children.Clear();
            InteractiveSearchGroups.Children.Clear();
            var sourceByList = sources.ToDictionary(entry => entry.Source.List, entry => entry.Locations);
            foreach (var (list, matches) in groups)
            {
                // Search loads Win+X read-only. Preserve the defaults before making its actions available.
                if (list is WinXList) AppConfig.BackupWinX();
                var locations = sourceByList[list];
                var section = new StackPanel();
                var headings = new WrapPanel { Margin = new Thickness(12, 6, 12, 0) };
                foreach (var location in locations)
                {
                    var link = new Button { Content = location.Category, Margin = new Thickness(0, 0, 6, 4) };
                    link.Click += (_, _) => NavigateInteractiveResult(location);
                    headings.Children.Add(link);
                }
                section.Children.Add(headings);
                foreach (var row in list.Controls)
                {
                    var matchesQuery = matches.Contains(row.Item);
                    row.Visibility = matchesQuery ? Visibility.Visible : Visibility.Collapsed;
                    if (matchesQuery)
                        row.Item.SetSearchNavigation(() => NavigateInteractiveResult(locations[0], row.Item));
                }
                section.Children.Add(list);
                InteractiveSearchGroups.Children.Add(section);
            }
            ShowSearchStatus(results.Count, tabSearch.TotalItemCount);
            if (selectedItem?.Control is { } selectedRow && SelectMenuRow(selectedRow, ModifierKeys.None))
            {
                Dispatcher.InvokeAsync(() => selectedRow.BringIntoView(), DispatcherPriority.Loaded);
            }
            else
            {
                RefreshMenuSelection();
                InteractiveSearchResults.ScrollToTop();
            }
        }

        private void NavigateInteractiveResult(SearchLocation location, MyListItem item = null)
        {
            SelectSidebarLocation(location);
            lastItemIndex[selectedToolBarIndex] = location.PrimaryIndex;
            ShowInteractiveCategory(item);
        }

        private static MyList CreateSearchList(Scenes scene, string extension) => scene switch
        {
            Scenes.New => new ShellNewList(),
            Scenes.SendTo => new SendToList(),
            Scenes.OpenWith => new OpenWithList(),
            Scenes.WinX => new WinXList(),
            Scenes.EnhanceMenu => new EnhanceMenuList { ReadOnlyLoad = true },
            Scenes.DetailedEdit => new DetailedEditList(),
            Scenes.InternetExplorer => new IEList(),
            Scenes.GuidBlocked => new GuidBlockedList(),
            _ => new ShellList { Scene = scene, PresetExtension = extension, ReadOnlyLoad = true }
        };

        private static void LoadSearchList(MyList list)
        {
            switch (list)
            {
                case ShellNewList shellNew: shellNew.LoadItems(); break;
                case SendToList sendTo: sendTo.LoadItems(); break;
                case OpenWithList openWith: openWith.LoadItems(); break;
                case WinXList winX: winX.LoadItems(readOnly: true); break;
                case EnhanceMenuList enhance: enhance.LoadItems(); break;
                case DetailedEditList detailed: detailed.LoadItems(); break;
                case IEList ie: ie.LoadItems(); break;
                case GuidBlockedList blocked: blocked.LoadItems(); break;
                case ShellList shell: shell.LoadItems(); break;
            }
        }

        private static bool IsSearchItem(MyListItem item) => !string.IsNullOrWhiteSpace(item.Text)
            && item is not (NewItem or ShellList.SelectItem or FoldGroupItem
                or ShellNewList.ShellNewLockItem or ShellNewList.ShellNewSeparator);

        private static string SearchIdentity(MyListItem item)
        {
            var location = item switch
            {
                ITsiRegPathItem reg => $"{reg.RegPath}|{reg.ValueName}",
                WinXItem winX => $"{Path.GetDirectoryName(winX.FilePath)}|{winX.ItemFilePath}",
                ITsiFilePathItem file => file.ItemFilePath,
                _ => item.SubText
            };
            return $"{item.GetType().Name}|{item.Text}|{location}";
        }

        private void RuleSearchResult_DoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left || !SearchIsActive ||
                ItemsControl.ContainerFromElement(SearchResultsList, e.OriginalSource as DependencyObject) is not ListBoxItem
                    { Content: TabSearchHit result }) return;
            e.Handled = true;
            selectingSearchResult = true;
            try
            {
                SearchResultsList.Visibility = Visibility.Collapsed;
                SelectSidebarLocation(result.Location);
                SwitchItem();
                if (currentListControl is not MyList list) return;
                list.IsOrderFiltered = true;
                var rows = list.Controls;
                var categorySearch = new SearchService();
                categorySearch.Initialize(rows.Select(row => row.Item).Where(IsSearchItem));
                var matches = categorySearch.Search(SearchBox.Text).Select(hit => hit.Item).ToHashSet();
                foreach (var row in rows)
                {
                    filteredVisibility.Add(row, row.Visibility);
                    row.Visibility = matches.Contains(row.Item) ? Visibility.Visible : Visibility.Collapsed;
                }
                ShowSearchStatus(matches.Count, categorySearch.TotalItemCount);
                var selected = rows.FirstOrDefault(row => matches.Contains(row.Item) &&
                    string.Equals(SearchIdentity(row.Item), result.Identity, StringComparison.OrdinalIgnoreCase));
                selected ??= rows.FirstOrDefault(row => matches.Contains(row.Item) && row.Item.Text == result.Title);
                if (selected != null)
                {
                    selected.Focusable = true;
                    selected.Focus();
                    selected.BringIntoView();
                }
            }
            finally
            {
                selectingSearchResult = false;
            }
        }

        private void ClearCategoryFilter()
        {
            foreach (var (row, visibility) in filteredVisibility) row.Visibility = visibility;
            filteredVisibility.Clear();
            if (currentListControl is MyList list) list.IsOrderFiltered = false;
        }

        private void ShowSearchStatus(int count, int total)
        {
            var message = AppString.Other.StatusSearch
                ?? "Search '%searchText' - Find %visibleCount items (%totalCount items in total)";
            UpdateStatusText(message.Replace("%searchText", SearchBox.Text)
                .Replace("%visibleCount", count.ToString())
                .Replace("%totalCount", total.ToString()));
        }
    }
}
