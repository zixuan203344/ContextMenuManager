using ContextMenuManager.Controls.Interfaces;
using ContextMenuManager.Methods;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;

namespace ContextMenuManager.Controls
{
    internal sealed class WinXItem : FoldSubItem, IChkVisibleItem, IBtnShowMenuItem, IBtnMoveUpDownItem, ITsiAdministratorItem,
        ITsiTextItem, ITsiWebSearchItem, ITsiFilePathItem, ITsiDeleteItem, ITsiShortcutCommandItem
    {
        public ContextMenu ContextMenu
        {
            get => Control.ContextMenu;
            set => Control.ContextMenu = value;
        }

        public new WinXList List;

        public WinXItem(WinXList list, string filePath, FoldGroupItem group) : base(list)
        {
            List = list;
            FilePath = filePath;
            FoldGroupItem = group;
            RefreshKeyPath();
            if (list != null)
            {
                InitializeComponents();
                Indent();
            }
        }

        private string filePath;
        public string FilePath
        {
            get => filePath;
            set
            {
                var nextLink = new ShellLink(value);
                ShellLink?.Dispose();
                filePath = value;
                ShellLink = nextLink;
                Text = ResourceString.StripMnemonics(ItemText);
                if (List != null) Image = ItemImage;
            }
        }

        private string keyPath = null;
        private void RefreshKeyPath()
        {
            if (WinOsVersion.Current >= WinOsVersion.Win11)
            {
                keyPath = FilePath[(ItemVisible ? WinXList.WinXPath : WinXList.BackupWinXPath).Length..];
            }
        }

        private string BackupFilePath => $@"{(ItemVisible ? WinXList.BackupWinXPath : WinXList.WinXPath)}{keyPath}";
        private string DefaultFilePath => $@"{WinXList.DefaultWinXPath}{keyPath}";

        private string GroupPath => ((WinXGroupItem)FoldGroupItem).GroupPath;

        public string ItemText
        {
            get
            {
                var name = ShellLink.Description?.Trim();
                if (string.IsNullOrWhiteSpace(name)) name = DesktopIni.GetLocalizedFileNames(FilePath, true);
                if (name == string.Empty) name = Path.GetFileNameWithoutExtension(FilePath);
                return name;
            }
            set
            {
                ShellLink.Description = value;
                ShellLink.Save();

                if (WinOsVersion.Current >= WinOsVersion.Win11)
                {
                    DesktopIni.SetLocalizedFileNames(FilePath, value);

                    if (ItemVisible)
                    {
                        DesktopIni.SetLocalizedFileNames(DefaultFilePath, value);
                    }
                }
                else
                {
                    DesktopIni.SetLocalizedFileNames(FilePath, value);
                }
                Text = ResourceString.StripMnemonics(ResourceString.GetDirectString(value));
                ExplorerRestarter.Show();
            }
        }

        // Win11需要改变两处快捷方式，Win10仅需要隐藏一处快捷方式
        public bool ItemVisible
        {
            get => (WinOsVersion.Current >= WinOsVersion.Win11) ?
                    FilePath[..WinXList.WinXPath.Length].Equals(WinXList.WinXPath, StringComparison.OrdinalIgnoreCase) :
                    (File.GetAttributes(FilePath) & FileAttributes.Hidden) != FileAttributes.Hidden;
            set
            {
                static void CreateGroupPath(string dirPath)
                {
                    if (!Directory.Exists(dirPath))
                    {
                        // 创建目录文件夹
                        Directory.CreateDirectory(dirPath);

                        // 初始化desktop.ini文件
                        var iniPath = $@"{dirPath}\desktop.ini";
                        File.WriteAllText(iniPath, string.Empty, Encoding.Unicode);
                        File.SetAttributes(iniPath, File.GetAttributes(iniPath) | FileAttributes.Hidden | FileAttributes.System);
                    }
                }

                if (WinOsVersion.Current >= WinOsVersion.Win11)
                {
                    // 处理用户WinX菜单目录
                    var name = DesktopIni.GetLocalizedFileNames(FilePath);
                    var dirPath = Path.GetDirectoryName(BackupFilePath);
                    CreateGroupPath(dirPath);
                    File.Move(FilePath, BackupFilePath);
                    // 处理用户WinX菜单目录下的desktop.ini文件（确保移动后名称在本地化下相同）
                    DesktopIni.DeleteLocalizedFileNames(FilePath);
                    if (name != string.Empty) DesktopIni.SetLocalizedFileNames(BackupFilePath, name);
                    // 处理默认WinX菜单目录
                    if (value)  // 从禁用变为启用
                    {
                        var defaultDirPath = Path.GetDirectoryName(DefaultFilePath);
                        CreateGroupPath(defaultDirPath);
                        File.Copy(BackupFilePath, DefaultFilePath, true);
                        if (name != string.Empty) DesktopIni.SetLocalizedFileNames(DefaultFilePath, name);
                        if (Directory.GetFiles(GroupPath, "*.lnk").Length == 1)
                        {
                            ((WinXGroupItem)FoldGroupItem).ignoreChange = true;
                            ((WinXGroupItem)FoldGroupItem).ChkChecked = true;
                        }
                    }
                    else  // 从启用变为禁用
                    {
                        File.Delete(DefaultFilePath);
                        DesktopIni.DeleteLocalizedFileNames(DefaultFilePath);
                        if (Directory.GetFiles(GroupPath, "*.lnk").Length == 0)
                        {
                            ((WinXGroupItem)FoldGroupItem).ignoreChange = true;
                            ((WinXGroupItem)FoldGroupItem).ChkChecked = false;
                        }
                    }
                    // 文件与备份文件目录交换
                    FilePath = BackupFilePath;
                }
                else
                {
                    var attributes = File.GetAttributes(FilePath);
                    if (value)
                    {
                        attributes &= ~FileAttributes.Hidden;
                    }
                    else
                    {
                        attributes |= FileAttributes.Hidden;
                    }
                    File.SetAttributes(FilePath, attributes);
                }
                ExplorerRestarter.Show();
            }
        }

        public Icon ItemIcon
        {
            get
            {
                var iconLocation = ShellLink.IconLocation;
                var iconPath = iconLocation.IconPath;
                var iconIndex = iconLocation.IconIndex;
                if (string.IsNullOrEmpty(iconPath)) iconPath = FilePath;
                var icon = ResourceIcon.GetIcon(iconPath, iconIndex);
                if (icon == null)
                {
                    var path = ItemFilePath;
                    if (File.Exists(path)) icon = ResourceIcon.GetExtensionIcon(path);
                    else if (Directory.Exists(path)) icon = ResourceIcon.GetFolderIcon(path);
                }
                return icon;
            }
        }

        public string ItemFilePath
        {
            get
            {
                var path = ShellLink.TargetPath;
                if (!File.Exists(path) && !Directory.Exists(path)) path = FilePath;
                return path;
            }
        }

        public ShellLink ShellLink { get; private set; }
        public string SearchText => $"{AppString.SideBar.WinX} {Text}";
        public string FileName => Path.GetFileName(FilePath);
        private System.Drawing.Image ItemImage => ItemIcon?.ToBitmap() ?? AppImage.NotFound;

        public bool ChkChecked
        {
            get => ChkVisible.IsOn;
            set => ChkVisible.IsOn = value;
        }

        public VisibleCheckBox ChkVisible { get; set; }
        public MenuButton BtnShowMenu { get; set; }
        public ChangeTextMenuItem TsiChangeText { get; set; }
        public WebSearchMenuItem TsiSearch { get; set; }
        public FilePropertiesMenuItem TsiFileProperties { get; set; }
        public FileLocationMenuItem TsiFileLocation { get; set; }
        public ShortcutCommandMenuItem TsiChangeCommand { get; set; }
        public RunAsAdministratorItem TsiAdministrator { get; set; }
        public DeleteMeMenuItem TsiDeleteMe { get; set; }
        public MoveButton BtnMoveUp { get; set; }
        public MoveButton BtnMoveDown { get; set; }

        private RToolStripMenuItem TsiDetails { get; set; }
        private RToolStripMenuItem TsiChangeGroup { get; set; }

        private void InitializeComponents()
        {
            BtnShowMenu = new MenuButton(this);
            ChkVisible = new VisibleCheckBox(this);
            BtnMoveDown = new MoveButton(this, false);
            BtnMoveUp = new MoveButton(this, true);
            TsiChangeText = new ChangeTextMenuItem(this);
            TsiChangeCommand = new ShortcutCommandMenuItem(this);
            TsiAdministrator = new RunAsAdministratorItem(this);
            TsiSearch = new WebSearchMenuItem(this);
            TsiFileLocation = new FileLocationMenuItem(this);
            TsiFileProperties = new FilePropertiesMenuItem(this);
            TsiDeleteMe = new DeleteMeMenuItem(this);
            TsiDetails = new(AppString.Menu.Details);
            TsiChangeGroup = new(AppString.Menu.ChangeGroup);

            foreach (var item in new Control[] { TsiChangeText, new RToolStripSeparator(),
                TsiChangeGroup, new RToolStripSeparator(), TsiAdministrator, new RToolStripSeparator(),
                TsiDetails, new RToolStripSeparator(), TsiDeleteMe })
            {
                Control.ContextMenu.Items.Add(item);
            }

            foreach (var item in new Control[] { TsiSearch,
                new RToolStripSeparator(), TsiChangeCommand, TsiFileProperties, TsiFileLocation })
            {
                TsiDetails.Items.Add(item);
            }

            TsiChangeGroup.Click += (sender, e) => ChangeGroup();
            BtnMoveDown.Click += (sender, e) => MoveItem(false);
            BtnMoveUp.Click += (sender, e) => MoveItem(true);
            TsiChangeCommand.Click += (sender, e) =>
            {
                if (TsiChangeCommand.ChangeCommand(ShellLink))
                {
                    Image = ItemImage;
                    WinXHasher.HashLnk(FilePath);
                    ExplorerRestarter.Show();
                }
            };
        }

        private void ChangeGroup()
        {
            void ChangeFileGroup(string selectText, bool isWinX, out string lnkPath)
            {
                var meFilePath = isWinX ? FilePath : DefaultFilePath;
                var meDirPath = $@"{(isWinX ? WinXList.WinXPath : WinXList.DefaultWinXPath)}\{selectText}";

                var count = Directory.GetFiles(meDirPath, "*.lnk").Length;
                // TODO: 修复本组内顺序的问题
                var num = (count + 1).ToString().PadLeft(2, '0');
                var partName = FileName;
                var index = partName.IndexOf(" - ");
                if (index > 0) partName = partName[(index + 3)..];
                lnkPath = $@"{meDirPath}\{num} - {partName}";
                lnkPath = ObjectPath.GetNewPathWithIndex(lnkPath, ObjectPath.PathType.File);
                var text = DesktopIni.GetLocalizedFileNames(meFilePath);
                DesktopIni.DeleteLocalizedFileNames(meFilePath);
                if (text != string.Empty) DesktopIni.SetLocalizedFileNames(lnkPath, text);
                File.Move(meFilePath, lnkPath);
            }

            var dlg = new SelectDialog
            {
                Title = AppString.Dialog.SelectGroup,
                Items = WinXList.GetGroupNames(),
                Selected = FoldGroupItem.Text
            };
            if (dlg.ShowDialog() != true) return;
            if (dlg.Selected == FoldGroupItem.Text) return;

            ChangeFileGroup(dlg.Selected, true, out var lnkPath);
            if (WinOsVersion.Current >= WinOsVersion.Win11)
            {
                ChangeFileGroup(dlg.Selected, false, out _);
            }
            FilePath = lnkPath;
            RefreshKeyPath();

            for (var i = 0; i < List.Controls.Count; i++)
            {
                if (List.Controls[i].Item is WinXGroupItem groupItem && groupItem.Text == dlg.Selected)
                {
                    List.SetItemIndex(this, i + 1);
                    Visible = !groupItem.IsFold;
                    ((WinXGroupItem)FoldGroupItem).RemoveWinXItem(this);
                    FoldGroupItem = groupItem;
                    groupItem.AddWinXItem(this);
                    break;
                }
            }
            ExplorerRestarter.Show();
        }

        private void MoveItem(bool isUp)
        {
            var rows = List.Controls;
            var index = List.GetItemIndex(this) + (isUp ? -1 : 1);
            if (index >= 0 && index < rows.Count && rows[index].Item is WinXItem target)
                MoveTo(target);
        }

        internal bool CanMoveTo(WinXItem target) =>
            AppConfig.WinXSortable && !List.IsOrderFiltered && FoldGroupItem == target.FoldGroupItem &&
            List.GetItemIndex(this) >= 0 && List.GetItemIndex(target) >= 0;

        internal void MoveTo(WinXItem target)
        {
            if (target == this || !CanMoveTo(target)) return;
            var from = List.GetItemIndex(this);
            var to = List.GetItemIndex(target);
            var first = Math.Min(from, to);
            var previous = List.Controls.Skip(first).Take(Math.Abs(from - to) + 1).Select(row => (WinXItem)row.Item).ToList();
            var ordered = new List<WinXItem>(previous);
            ordered.RemoveAt(from - first);
            ordered.Insert(to - first, this);

            var moves = new List<ShortcutMove>();
            var newPaths = new Dictionary<WinXItem, string>();
            try
            {
                for (var i = 0; i < previous.Count; i++)
                {
                    var item = ordered[i];
                    var prefix = previous[i].FileName.Split(" - ", 2)[0];
                    var itemName = item.FileName.Split(" - ", 2);
                    if (!int.TryParse(prefix, out _) || itemName.Length != 2)
                        throw new IOException("Win+X shortcuts must be numbered before reordering.");
                    var nextName = $"{prefix} - {itemName[1]}";
                    var newPath = Path.Combine(Path.GetDirectoryName(item.FilePath), nextName);
                    newPaths.Add(item, newPath);
                    AddShortcutMove(moves, item.FilePath, newPath);
                    if (WinOsVersion.Current >= WinOsVersion.Win11 && item.ItemVisible && File.Exists(item.DefaultFilePath))
                    {
                        var defaultPath = item.DefaultFilePath;
                        AddShortcutMove(moves, defaultPath, Path.Combine(Path.GetDirectoryName(defaultPath), nextName));
                    }
                }
                ApplyShortcutMoves(moves);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or AggregateException)
            {
                AppMessageBox.Show(ex.Message, icon: MessageBoxImage.Error);
                return;
            }
            foreach (var (item, path) in newPaths)
            {
                item.FilePath = path;
                item.RefreshKeyPath();
            }
            List.SetItemIndex(this, to);
            ExplorerRestarter.Show();
        }

        private sealed record ShortcutMove(string Original, string Destination)
        {
            public string Temporary { get; } = Path.Combine(Path.GetDirectoryName(Original), $".{Guid.NewGuid():N}.tmp");
            public string DisplayName { get; } = DesktopIni.GetLocalizedFileNames(Original);
        }

        private static void AddShortcutMove(List<ShortcutMove> moves, string original, string destination)
        {
            if (!original.Equals(destination, StringComparison.OrdinalIgnoreCase))
                moves.Add(new ShortcutMove(original, destination));
        }

        private static void ApplyShortcutMoves(List<ShortcutMove> moves)
        {
            var originals = moves.Select(move => move.Original).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var move in moves)
            {
                if (File.Exists(move.Destination) && !originals.Contains(move.Destination))
                    throw new IOException($"Win+X: {move.Destination}");
            }
            var metadata = moves.Select(move => DesktopIni.GetDesktopIniPath(move.Original))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToDictionary(path => path, path => File.Exists(path) ? File.ReadAllBytes(path) : null);
            var staged = new List<ShortcutMove>();
            var completed = new List<ShortcutMove>();
            var updateMetadata = false;
            try
            {
                foreach (var move in moves)
                {
                    File.Move(move.Original, move.Temporary);
                    staged.Add(move);
                }
                foreach (var move in staged)
                {
                    File.Move(move.Temporary, move.Destination);
                    completed.Add(move);
                }
                updateMetadata = true;
                foreach (var move in moves) DesktopIni.DeleteLocalizedFileNames(move.Original);
                foreach (var move in moves)
                    if (!string.IsNullOrEmpty(move.DisplayName))
                        DesktopIni.SetLocalizedFileNames(move.Destination, move.DisplayName);
            }
            catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                var failures = new List<Exception> { failure };
                void Restore(Action action)
                {
                    try { action(); }
                    catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
                    { failures.Add(error); }
                }
                foreach (var move in completed) Restore(() => File.Move(move.Destination, move.Temporary));
                foreach (var move in staged) Restore(() => File.Move(move.Temporary, move.Original));
                if (updateMetadata)
                    foreach (var (path, content) in metadata)
                        Restore(() =>
                        {
                            if (content == null) File.Delete(path);
                            else File.WriteAllBytes(path, content);
                        });
                if (failures.Count > 1) throw new AggregateException(failures);
                throw;
            }
        }

        public void DeleteMe()
        {
            File.Delete(FilePath);
            DesktopIni.DeleteLocalizedFileNames(FilePath);
            if (ItemVisible)
            {
                File.Delete(DefaultFilePath);
                DesktopIni.DeleteLocalizedFileNames(DefaultFilePath);
            }
            ((WinXGroupItem)FoldGroupItem).RemoveWinXItem(this);
            ExplorerRestarter.Show();
            ShellLink.Dispose();
        }
    }
}
