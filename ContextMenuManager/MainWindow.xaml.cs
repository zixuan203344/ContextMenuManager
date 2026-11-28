using ContextMenuManager.Controls;
using ContextMenuManager.Methods;
using ContextMenuManager.Properties;
using ContextMenuManager.Views;
using iNKORE.UI.WPF.Modern.Controls;
using iNKORE.UI.WPF.Modern.Controls.Helpers;
using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using DrawingSize = System.Drawing.Size;

namespace ContextMenuManager
{
    public partial class MainWindow : Window
    {
        public static readonly string DefaultText = $"Ver: {InfoHelper.ProductVersion} {InfoHelper.CompanyName}";

        private ShellList ShellList { get => field ??= new(); }
        private ShellNewList ShellNewList { get => field ??= new(); }
        private SendToList SendToList { get => field ??= new(); }
        private OpenWithList OpenWithList { get => field ??= new(); }
        private WinXList WinXList { get => field ??= new(); }
        private EnhanceMenuList EnhanceMenusList { get => field ??= new(); }
        private DetailedEditList DetailedEditList { get => field ??= new(); }
        private GuidBlockedList GuidBlockedList { get => field ??= new(); }
        private IEList IEList { get => field ??= new(); }
        private AppSettingView AppSettingView { get => field ??= new() { OwnerWindow = this }; }
        private LanguagesView LanguagesView { get => field ??= new() { OwnerWindow = this }; }
        private BackupView BackupView { get => field ??= new() { OwnerWindow = this }; }
        private DictionariesView DictionariesView { get => field ??= new(); }
        private AboutAppView AboutAppView { get => field ??= new(); }
        private DonateView DonateView { get => field ??= new(); }

        private TextBox SearchBox { get; set; }

        private UIElement currentListControl;
        private int selectedToolBarIndex = 0;
        private bool initialPagePending = true;


        private readonly int[] lastItemIndex = new int[5];

        public MainWindow()
        {
            InitializeComponent();
            InitializeFileTypeActions();
            InitializeMenuSelection();
            VersionText.Text = DefaultText;
            UpdateThemeButton();

            // 初始化搜索框
            SearchBox = new TextBox
            {
                Width = 300,
                Height = 28,
                Tag = AppString.Other.SearchContent ?? "Search..."
            };

            Title = AppString.General.AppName ?? "ContextMenuManager";
            Icon = AppResources.Logo.ToBitmapSource();

            // Restore saved window size
            var savedSize = AppConfig.MainWindowSize;
            if (savedSize.Width >= 680 && savedSize.Height >= 450)
            {
                Width = savedSize.Width;
                Height = savedSize.Height;
            }
            Topmost = AppConfig.TopMost;

            BuildToolBar();
            SwitchTab(loadContent: false);

            ContentRendered += FinishStartup;
        }

        private void FinishStartup(object sender, EventArgs e)
        {
            ContentRendered -= FinishStartup;
            Dispatcher.InvokeAsync(() =>
            {
                if (!IsLoaded) return;
                if (initialPagePending && !SearchIsActive) SwitchItem();
                initialPagePending = false;
                FirstRunDownloadLanguage();
            }, DispatcherPriority.Background);
        }

        private void BuildToolBar()
        {
            var items = new (string label, string glyph)[]
            {
                (AppString.ToolBar.Home ?? "Home", "\uE80F"),
                (AppString.ToolBar.Type ?? "Type", "\uE8A9"),
                (AppString.ToolBar.Rule ?? "Rule", "\uE90F"),
                (AppString.ToolBar.Refresh ?? "Refresh", "\uE72C"),
                (AppString.ToolBar.About ?? "About", "\uE946"),
            };

            var buttons = new AppBarToggleButton[items.Length];
            for (int i = 0; i < items.Length; i++)
            {
                var (label, glyph) = items[i];

                var button = new AppBarToggleButton
                {
                    Icon = new FontIcon
                    {
                        Glyph = glyph,
                        
                        FontSize = 30
                    },
                    Label = label,
                    Tag = i
                };

                buttons[i] = button;
            }

            for (int i = 0; i < buttons.Length; i++)
            {
                ToolBar.AddButton(buttons[i], i != 3);
            }

            var refreshButton = buttons[3];
            var refreshHelp = IsChinese
                ? "左键刷新当前列表\n右键重启 Windows 资源管理器"
                : "Left-click to refresh the current list\nRight-click to restart Windows Explorer";
            refreshButton.ToolTip = refreshHelp;
            System.Windows.Automation.AutomationProperties.SetHelpText(refreshButton, refreshHelp);
            refreshButton.Click += (_, _) => RefreshApp();
            refreshButton.PreviewMouseRightButtonUp += (_, e) =>
            {
                e.Handled = true;
                ExternalProgram.RestartExplorer();
                ExplorerRestarter.Hide();
            };

            // 搜索框
            ToolBar.AddSearchBox(CreateSearchBoxHost());

            // 切换标签时显示/隐藏搜索框 + 切换侧边栏
            ToolBar.SelectedButtonChanged += (sender, e) =>
            {
                ControlHelper.SetPlaceholderText(SearchBox, AppString.Other.SearchContent ?? "Search...");
                searchBoxHost.Visibility = ToolBar.SelectedIndex == 4
                    ? Visibility.Collapsed
                    : Visibility.Visible;
                OnToolBarSelectionChanged(sender, e);
            };

            SearchBox.TextChanged += SearchBox_TextChanged;

            ToolBar.SelectedIndex = selectedToolBarIndex;
        }

        private void OnToolBarSelectionChanged(object sender, EventArgs e)
        {
            var idx = ToolBar.SelectedIndex;
            if (idx >= 0 && idx != selectedToolBarIndex)
            {
                selectedToolBarIndex = idx;
                SwitchTab();
            }
        }

        private void SwitchTab(bool loadContent = true)
        {
            var isFileTypes = selectedToolBarIndex == 1;
            var items = selectedToolBarIndex switch
            {
                0 => GetGeneralItems(),
                1 => FileTypeGroups.Select(group => group?.Title).ToArray(),
                2 => GetOtherRuleItems(),
                4 => GetAboutItems(),
                _ => []
            };

            updatingSidebar = true;
            try
            {
                SideBar.Items.Clear();
                SideBar.ItemContainerStyle = selectedToolBarIndex is 0 or 1 or 2
                    ? (Style)FindResource("CompactSidebarItemStyle")
                    : null;
                if (HasSearchEntry) SideBar.Items.Add(SearchListLabel);
                foreach (var item in items)
                    SideBar.Items.Add(item == null
                        ? new iNKORE.UI.WPF.Modern.Controls.ListViewItem
                        {
                            Content = new Separator(),
                            HorizontalContentAlignment = HorizontalAlignment.Stretch,
                            Focusable = false,
                            IsEnabled = false,
                        }
                        : item);

                SideBar.SelectedIndex = Math.Min(lastItemIndex[selectedToolBarIndex] + SidebarOffset, SideBar.Items.Count - 1);
                FileTypeSidebar.Visibility = isFileTypes ? Visibility.Visible : Visibility.Collapsed;
                FileTypeGroupActions.Visibility = FileTypeSidebar.Visibility;
                if (isFileTypes) SetFileTypeChildren(SelectedCategoryIndex, selectedTypeChildIndex);
                else FileTypeChildren.ItemsSource = null;
            }
            finally
            {
                updatingSidebar = false;
            }

            ResetTabSearch();
            if (loadContent && !SearchIsActive) SwitchItem();
        }

        private string[] GetGeneralItems()
        {
            return new[]
            {
                AppString.SideBar.File ?? "File",
                AppString.SideBar.Folder ?? "Folder",
                AppString.SideBar.Directory ?? "Directory",
                AppString.SideBar.Background ?? "Background",
                AppString.SideBar.Desktop ?? "Desktop",
                AppString.SideBar.Drive ?? "Drive",
                AppString.SideBar.AllObjects ?? "All Objects",
                AppString.SideBar.Computer ?? "Computer",
                AppString.SideBar.RecycleBin ?? "Recycle Bin",
                AppString.SideBar.Library ?? "Library",
                null,
                AppString.SideBar.New ?? "New",
                AppString.SideBar.SendTo ?? "Send To",
                AppString.SideBar.OpenWith ?? "Open With",
                null,
                AppString.SideBar.WinX ?? "WinX",
            };
        }

        private string[] GetOtherRuleItems()
        {
            return new[]
            {
                AppString.SideBar.EnhanceMenu ?? "Enhance Menu",
                AppString.SideBar.DetailedEdit ?? "Detailed Edit",
                null,
                AppString.SideBar.DragDrop ?? "Drag Drop",
                AppString.SideBar.PublicReferences ?? "Public References",
                AppString.SideBar.IEMenu ?? "IE Menu",
                null,
                AppString.SideBar.GuidBlocked ?? "GUID Blocked",
                AppString.SideBar.CustomRegPath ?? "Custom Reg Path",
            };
        }

        private string[] GetAboutItems()
        {
            return new[]
            {
                AppString.SideBar.AppSetting ?? "Settings",
                AppString.SideBar.AppLanguage ?? "Language",
                AppString.SideBar.BackupRestore ?? "Backup",
                AppString.SideBar.Dictionaries ?? "Dictionaries",
                AppString.SideBar.AboutApp ?? "About",
                AppString.SideBar.Donate ?? "Donate",
            };
        }

        private void SideBar_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (updatingSidebar || selectingSearchResult || SideBar.SelectedIndex < 0 ||
                SideBar.SelectedItem is not string) return;
            if (selectedToolBarIndex == 1)
                SetFileTypeChildren(SelectedCategoryIndex, SelectedCategoryIndex < 0 ? selectedTypeChildIndex : -1);
            SidebarSelectionChanged();
        }

        private void SidebarSelectionChanged()
        {
            if (SelectedCategoryIndex >= 0) lastItemIndex[selectedToolBarIndex] = SelectedCategoryIndex;
            if (HasSearchEntry && SelectedCategoryIndex < 0)
            {
                if (SearchIsActive) QueueTabSearch();
                else ShowSearchView();
                return;
            }
            if (SearchIsActive)
            {
                if (HasSearchEntry) ShowInteractiveCategory();
                else QueueTabSearch();
                return;
            }
            InteractiveSearchResults.Visibility = Visibility.Collapsed;
            SwitchItem();
        }

        private void SwitchItem()
        {
            initialPagePending = false;
            ClearMenuSelection();
            SetMenuSelectionBarVisible(false);
            ClearCategoryFilter();
            if (currentListControl is MyList myList)
            {
                myList.ClearItems();
            }
            currentListControl = null;
            WpfContentHost.Content = null;
            WpfContentHost.Visibility = Visibility.Collapsed;
            ShellList.ReadOnlyLoad = selectingSearchResult;

            if (SelectedCategoryIndex < 0)
            {
                UpdateStatusText(DefaultText);
                return;
            }

            lastItemIndex[selectedToolBarIndex] = SelectedCategoryIndex;

            switch (selectedToolBarIndex)
            {
                case 0: SwitchGeneralItem(); break;
                case 1: SwitchTypeItem(); return;
                case 2: SwitchOtherRuleItem(); break;
                case 4: SwitchAboutItem(); break;
            }

            var categories = selectedToolBarIndex < SearchScenes.Length ? SearchScenes[selectedToolBarIndex] : null;
            var sidebarIndex = SelectedCategoryIndex;
            UpdateStatusText(categories != null && sidebarIndex >= 0 && categories[sidebarIndex] is Scenes scene
                ? GetStatusText(scene) : DefaultText);
        }

        private void SwitchGeneralItem()
        {
            var idx = SelectedCategoryIndex;
            var scenes = SearchScenes[0];

            if (idx is >= 0 and < 10 && scenes[idx] is Scenes scene)
            {
                ShellList.Scene = scene;
                ShellList.LoadItems();
                ShowControl(ShellList);
                return;
            }

            // New=11, SendTo=12, OpenWith=13, WinX=15
            switch (idx)
            {
                case 11: ShellNewList.LoadItems(); ShowControl(ShellNewList); break;
                case 12: SendToList.LoadItems(); ShowControl(SendToList); break;
                case 13: OpenWithList.LoadItems(); ShowControl(OpenWithList); break;
                case 15: WinXList.LoadItems(readOnly: selectingSearchResult); ShowControl(WinXList); break;
            }
        }

        private void SwitchOtherRuleItem()
        {
            switch (SideBar.SelectedIndex)
            {
                case 0:
                    EnhanceMenusList.ScenePath = null;
                    EnhanceMenusList.LoadItems();
                    ShowControl(EnhanceMenusList);
                    break;
                case 1:
                    DetailedEditList.GroupGuid = Guid.Empty;
                    DetailedEditList.LoadItems();
                    ShowControl(DetailedEditList);
                    break;
                case 3:
                    ShellList.Scene = Scenes.DragDrop;
                    ShellList.LoadItems();
                    ShowControl(ShellList);
                    break;
                case 4:
                    ShellList.Scene = Scenes.PublicReferences;
                    ShellList.LoadItems();
                    ShowControl(ShellList);
                    break;
                case 5:
                    IEList.LoadItems();
                    ShowControl(IEList);
                    break;
                case 7:
                    GuidBlockedList.LoadItems();
                    ShowControl(GuidBlockedList);
                    break;
                case 8:
                    ShellList.Scene = Scenes.CustomRegPath;
                    ShellList.LoadItems();
                    ShowControl(ShellList);
                    break;
            }
        }

        private void SwitchAboutItem()
        {
            switch (SideBar.SelectedIndex)
            {
                case 0:
                    AppSettingView.RefreshFromConfig();
                    ShowControl(AppSettingView);
                    break;
                case 1:
                    LanguagesView.LoadLanguages();
                    ShowControl(LanguagesView);
                    break;
                case 2:
                    BackupView.LoadItems();
                    ShowControl(BackupView);
                    break;
                case 3:
                    DictionariesView.LoadText();
                    ShowControl(DictionariesView);
                    break;
                case 4:
                    AboutAppView.RefreshContent();
                    ShowControl(AboutAppView);
                    break;
                case 5:
                    DonateView.RefreshContent();
                    ShowControl(DonateView);
                    break;
            }
        }

        private void ShowControl(UIElement ctrl)
        {
            if (ctrl is MyList list) list.UseCompactRows(selectedToolBarIndex is 0 or 2);
            WpfContentHost.Content = ctrl;
            WpfContentHost.Visibility = Visibility.Visible;
            currentListControl = ctrl;
            SetMenuSelectionBarVisible(ctrl is MyList && selectedToolBarIndex is 0 or 1 or 2);
            if (ctrl is not MyList) UpdateStatusText(DefaultText);
        }

        private void RefreshApp()
        {
            ObjectPath.ClearFilePathDic();
            AppConfig.ReloadConfig();
            GuidInfo.ReloadDics();
            XmlDicHelper.ReloadDics();
            if (SearchIsActive) ResetTabSearch();
            else SwitchItem();
        }

        // Status bar

        internal static string GetStatusText(Scenes scene)
        {
            return scene switch
            {
                Scenes.File => AppString.StatusBar.File,
                Scenes.Folder => AppString.StatusBar.Folder,
                Scenes.Directory => AppString.StatusBar.Directory,
                Scenes.Background => AppString.StatusBar.Background,
                Scenes.Desktop => AppString.StatusBar.Desktop,
                Scenes.Drive => AppString.StatusBar.Drive,
                Scenes.AllObjects => AppString.StatusBar.AllObjects,
                Scenes.Computer => AppString.StatusBar.Computer,
                Scenes.RecycleBin => AppString.StatusBar.RecycleBin,
                Scenes.Library => AppString.StatusBar.Library,
                Scenes.New => AppString.StatusBar.New,
                Scenes.SendTo => AppString.StatusBar.SendTo,
                Scenes.OpenWith => AppString.StatusBar.OpenWith,
                Scenes.WinX => AppString.StatusBar.WinX,
                Scenes.LnkFile => AppString.StatusBar.LnkFile,
                Scenes.UwpLnk => AppString.StatusBar.UwpLnk,
                Scenes.ExeFile => AppString.StatusBar.ExeFile,
                Scenes.DllFile => AppString.StatusBar.DllFile ?? "Context menu for DLL files",
                Scenes.UnknownType => AppString.StatusBar.UnknownType,
                Scenes.CustomExtension => AppString.StatusBar.CustomExtension,
                Scenes.PerceivedType => AppString.StatusBar.PerceivedType,
                Scenes.DirectoryType => AppString.StatusBar.DirectoryType,
                Scenes.MenuAnalysis => AppString.StatusBar.MenuAnalysis,
                Scenes.EnhanceMenu => AppString.StatusBar.EnhanceMenu,
                Scenes.DetailedEdit => AppString.StatusBar.DetailedEdit,
                Scenes.DragDrop => AppString.StatusBar.DragDrop,
                Scenes.PublicReferences => AppString.StatusBar.PublicReferences,
                Scenes.InternetExplorer => AppString.StatusBar.IEMenu,
                Scenes.GuidBlocked => AppString.StatusBar.GuidBlocked,
                Scenes.CustomRegPath => AppString.StatusBar.CustomRegPath,
                _ => null
            } ?? throw new ArgumentException("Unsupported scene for GetStatusText", nameof(scene));
        }

        private void UpdateStatusText(string text)
        {
            StatusText.Text = text == DefaultText ? string.Empty : text;
        }

        private void ThemeButton_Click(object sender, RoutedEventArgs e) => App.ToggleApplicationTheme();

        internal void UpdateThemeButton()
        {
            var dark = App.IsDarkTheme;
            UpdateSelectionColors(dark);
            var chinese = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh";
            var label = chinese
                ? (dark ? "切换到浅色主题" : "切换到深色主题")
                : (dark ? "Switch to light theme" : "Switch to dark theme");
            ThemeButton.Content = dark ? "☀" : "☾";
            ThemeButton.ToolTip = label;
            System.Windows.Automation.AutomationProperties.SetName(ThemeButton, label);
        }

        // Window events

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            ResetTabSearch(restart: false);
            if (ExplorerRestarter.IsPendingRestart)
            {
                var result = AppMessageBox.Show(
                    AppString.Other.RestartExplorer,
                    AppString.General.AppName,
                    MessageBoxButton.OKCancel,
                    MessageBoxImage.Question);
                if (result == MessageBoxResult.OK)
                {
                    ExternalProgram.RestartExplorer();
                    ExplorerRestarter.Hide();
                }
            }

            AppConfig.MainWindowSize = new DrawingSize((int)Width, (int)Height);
            Opacity = 0;
        }

        internal void JumpToScene(Scenes scene)
        {
            var fileType = GetFileTypeLocations().FirstOrDefault(location => location.Scene == scene);
            if (fileType != null)
            {
                selectedTypeChildIndex = fileType.ChildIndex;
                JumpToSidebar(1, fileType.PrimaryIndex);
                return;
            }

            for (var tab = 0; tab < SearchScenes.Length; tab++)
            {
                var index = Array.IndexOf(SearchScenes[tab], (Scenes?)scene);
                if (index < 0) continue;
                JumpToSidebar(tab, index);
                return;
            }

            AppMessageBox.Show(IsChinese
                ? "此文件类型入口已从导航中移除。"
                : "This file type is no longer in the navigation list.");
        }

        private void JumpToSidebar(int tab, int primaryIndex)
        {
            lastItemIndex[tab] = primaryIndex;
            selectedToolBarIndex = tab;
            ToolBar.SelectedIndex = tab;
            SwitchTab();
        }

        private void FirstRunDownloadLanguage()
        {
            if (!AppConfig.IsFirstRun)
            {
                return;
            }

            if (CultureInfo.CurrentUICulture.Name == "zh-CN")
            {
                return;
            }

            var result = AppMessageBox.Show(
                "It is detected that you may be running this program for the first time,\n" +
                "and your system display language is not Simplified Chinese (zh-CN).\n" +
                "Do you need to download another language?",
                AppString.General.AppName,
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                selectedToolBarIndex = 4;
                ToolBar.SelectedIndex = 4;
                SideBar.SelectedIndex = 1;
                LanguagesView.ShowLanguageDialog();
            }
        }
    }
}
