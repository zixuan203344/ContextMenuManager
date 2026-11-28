using ContextMenuManager.Methods;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security;
using System.Windows;
using System.Xml;

namespace ContextMenuManager.Controls
{
    internal sealed class EnhanceMenuList : SwitchDicList // 其他菜单 增强菜单
    {
        public string ScenePath { get; set; }
        internal bool ReadOnlyLoad { get; set; }

        public override void LoadItems()
        {
            base.LoadItems();
            var index = UseUserDic ? 1 : 0;
            var doc = XmlDicHelper.EnhanceMenusDic[index];
            if (doc?.DocumentElement == null) return;
            foreach (XmlNode xn in doc.DocumentElement.ChildNodes)
            {
                try
                {
                    Image image = null;
                    string text = null;
                    var path = xn.SelectSingleNode("RegPath")?.InnerText;
                    foreach (XmlElement textXE in xn.SelectNodes("Text"))
                    {
                        if (XmlDicHelper.JudgeCulture(textXE))
                        {
                            text = ResourceString.StripMnemonics(ResourceString.GetDirectString(textXE.GetAttribute("Value")));
                        }
                    }
                    if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(text)) continue;
                    if (!string.IsNullOrEmpty(ScenePath) && !path.Equals(ScenePath, StringComparison.OrdinalIgnoreCase)) continue;

                    var iconLocation = xn.SelectSingleNode("Icon")?.InnerText;
                    using (var icon = ResourceIcon.GetIcon(iconLocation))
                    {
                        image = icon?.ToBitmap();
                        image ??= AppImage.NotFound;
                    }
                    var groupItem = new FoldGroupItem(this, path, ObjectPath.PathType.Registry)
                    {
                        Image = image,
                        Text = text
                    };
                    AddItem(groupItem);
                    var shellXN = xn.SelectSingleNode("Shell");
                    var shellExXN = xn.SelectSingleNode("ShellEx");
                    if (shellXN != null) LoadShellItems(shellXN, groupItem);
                    if (shellExXN != null) LoadShellExItems(shellExXN, groupItem);
                    groupItem.SetVisibleWithSubItemCount();
                }
                catch { continue; }
            }
        }

        private void LoadShellItems(XmlNode shellXN, FoldGroupItem groupItem)
        {
            var items = new List<EnhanceShellItem>();
            foreach (XmlElement itemXE in shellXN.SelectNodes("Item"))
            {
                if (!XmlDicHelper.FileExists(itemXE)) continue;
                if (!XmlDicHelper.JudgeCulture(itemXE)) continue;
                if (!XmlDicHelper.JudgeOSVersion(itemXE)) continue;
                var keyName = itemXE.GetAttribute("KeyName");
                if (string.IsNullOrWhiteSpace(keyName)) continue;
                var item = new EnhanceShellItem(this)
                {
                    RegPath = $@"{groupItem.GroupPath}\shell\{keyName}",
                    FoldGroupItem = groupItem,
                    ItemXE = itemXE
                };
                foreach (XmlElement szXE in itemXE.SelectNodes("Value/REG_SZ"))
                {
                    if (!XmlDicHelper.JudgeCulture(szXE)) continue;
                    if (szXE.HasAttribute("MUIVerb")) item.Text = ResourceString.StripMnemonics(ResourceString.GetDirectString(szXE.GetAttribute("MUIVerb")));
                    if (szXE.HasAttribute("Icon")) item.Image = ResourceIcon.GetIcon(szXE.GetAttribute("Icon"))?.ToBitmap();
                    else if (szXE.HasAttribute("HasLUAShield")) item.Image = AppImage.Shield;
                }
                if (item.Image == null)
                {
                    var cmdXE = (XmlElement)itemXE.SelectSingleNode("SubKey/Command");
                    if (cmdXE != null)
                    {
                        Icon icon = null;
                        if (cmdXE.HasAttribute("Default"))
                        {
                            var filePath = ObjectPath.ExtractFilePath(cmdXE.GetAttribute("Default"));
                            icon = ResourceIcon.GetIcon(filePath);
                        }
                        else
                        {
                            var fileXE = cmdXE.SelectSingleNode("FileName");
                            if (fileXE != null)
                            {
                                var filePath = ObjectPath.ExtractFilePath(fileXE.InnerText);
                                icon = ResourceIcon.GetIcon(filePath);
                            }
                        }
                        item.Image = icon?.ToBitmap();
                        icon?.Dispose();
                    }
                }
                item.Image ??= AppImage.NotFound;
                if (string.IsNullOrWhiteSpace(item.Text)) item.Text = ResourceString.StripMnemonics(keyName);
                var tip = "";
                foreach (XmlElement tipXE in itemXE.SelectNodes("Tip"))
                {
                    if (XmlDicHelper.JudgeCulture(tipXE)) tip = tipXE.GetAttribute("Value");
                }
                if (itemXE.GetElementsByTagName("CreateFile").Count > 0)
                {
                    if (!string.IsNullOrWhiteSpace(tip)) tip += "\n";
                    tip += AppString.Tip.CommandFiles;
                }
                ToolTipBox.SetToolTip(item.ChkVisible, tip);
                items.Add(item);
                AddItem(item);
            }
            if (!ReadOnlyLoad && !IsSearchResults && items.Count > 1)
                ConfigureShellSorting(groupItem, items);
            if (!ReadOnlyLoad)
                foreach (var item in items) item.AddUnavailableReorderHandle();
        }

        private void ConfigureShellSorting(FoldGroupItem group, List<EnhanceShellItem> rows)
        {
            var shellPath = ShellList.GetShellPath(group.GroupPath);
            if (shellPath.Equals(ShellItem.CommandStorePath, StringComparison.OrdinalIgnoreCase)) return;
            var names = StringComparer.OrdinalIgnoreCase;
            var byName = rows
                .Where(row => names.Equals(RegistryEx.GetParentPath(row.RegPath), shellPath))
                .GroupBy(row => row.KeyName, names)
                .Where(matches => matches.Count() == 1)
                .ToDictionary(matches => matches.Key, matches => matches.Single(), names);
            if (byName.Count < 2) return;

            ShellVerbOrder displayedOrder = null;

            bool CanMove(EnhanceShellItem source, EnhanceShellItem target) =>
                displayedOrder?.TryMove(source.KeyName, target.KeyName, out _, out _) == true;

            void ApplyOrder(ShellVerbOrder order)
            {
                displayedOrder = order;
                foreach (var row in byName.Values)
                    row.SetReorderAvailability(byName.Values.Any(target => CanMove(row, target)), null);

                if (order == null) return;
                var sorted = order.Order.Where(byName.ContainsKey).Select(name => byName[name]).ToArray();
                var registered = sorted.ToHashSet();
                var current = Controls.Skip(GetItemIndex(group) + 1).Take(rows.Count)
                    .Select(control => (EnhanceShellItem)control.Item).ToArray();
                var index = 0;
                for (var i = 0; i < current.Length; i++)
                    if (registered.Contains(current[i])) current[i] = sorted[index++];
                var firstIndex = GetItemIndex(group) + 1;
                for (var i = 0; i < current.Length; i++)
                    if (GetItemIndex(current[i]) != firstIndex + i)
                        SetItemIndex(current[i], firstIndex + i);
            }

            void RefreshOrder()
            {
                try
                {
                    using var key = RegistryEx.GetRegistryKeyWithoutTakingOwnership(shellPath);
                    ApplyOrder(key == null ? null : new ShellVerbOrder(key));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
                {
                    ApplyOrder(null);
                }
            }

            void Move(EnhanceShellItem source, EnhanceShellItem target)
            {
                try
                {
                    using var key = RegistryEx.GetRegistryKeyWithoutTakingOwnership(shellPath);
                    var fresh = key == null ? null : new ShellVerbOrder(key);
                    if (fresh == null || displayedOrder == null || !fresh.Order.SequenceEqual(displayedOrder.Order, names)
                        || !fresh.TryMove(source.KeyName, target.KeyName, out var value, out var setPosition))
                    {
                        ApplyOrder(fresh);
                        return;
                    }

                    ShellVerbOrder.Save(shellPath, source.KeyName, value, setPosition);
                    ApplyOrder(new ShellVerbOrder(key));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
                {
                    AppMessageBox.Show(ex.Message, icon: MessageBoxImage.Error);
                }
            }

            foreach (var item in byName.Values)
            {
                item.AddReorderHandle(source => source is EnhanceShellItem row && row.FoldGroupItem == group && CanMove(row, item),
                    source => Move((EnhanceShellItem)source, item),
                    () => byName.Values.Any(target => CanMove(item, target)));
                item.RegistrationChanged += RefreshOrder;
            }
            RefreshOrder();
        }

        private void LoadShellExItems(XmlNode shellExXN, FoldGroupItem groupItem)
        {
            foreach (XmlNode itemXN in shellExXN.SelectNodes("Item"))
            {
                if (!XmlDicHelper.FileExists(itemXN)) continue;
                if (!XmlDicHelper.JudgeCulture(itemXN)) continue;
                if (!XmlDicHelper.JudgeOSVersion(itemXN)) continue;
                if (!Guid.TryParse(itemXN.SelectSingleNode("Guid")?.InnerText, out var guid)) continue;
                var item = new EnhanceShellExItem(this)
                {
                    FoldGroupItem = groupItem,
                    ShellExPath = $@"{groupItem.GroupPath}\ShellEx",
                    Image = ResourceIcon.GetIcon(itemXN.SelectSingleNode("Icon")?.InnerText)?.ToBitmap() ?? AppImage.SystemFile,
                    DefaultKeyName = itemXN.SelectSingleNode("KeyName")?.InnerText,
                    Guid = guid
                };
                foreach (XmlNode textXE in itemXN.SelectNodes("Text"))
                {
                    if (XmlDicHelper.JudgeCulture(textXE))
                    {
                        item.Text = ResourceString.StripMnemonics(ResourceString.GetDirectString(textXE.InnerText));
                    }
                }
                if (string.IsNullOrWhiteSpace(item.Text)) item.Text = ResourceString.StripMnemonics(GuidInfo.GetText(guid));
                if (string.IsNullOrWhiteSpace(item.DefaultKeyName)) item.DefaultKeyName = guid.ToString("B");
                var tip = "";
                foreach (XmlElement tipXE in itemXN.SelectNodes("Tip"))
                {
                    if (XmlDicHelper.JudgeCulture(tipXE)) tip = tipXE.GetAttribute("Text");
                }
                ToolTipBox.SetToolTip(item.ChkVisible, tip);
                if (!ReadOnlyLoad) item.AddUnavailableReorderHandle();
                AddItem(item);
            }
        }
    }
}
