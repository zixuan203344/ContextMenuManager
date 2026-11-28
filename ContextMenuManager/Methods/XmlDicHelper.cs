using ContextMenuManager.Properties;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using System.Xml;

namespace ContextMenuManager.Methods
{
    internal static class XmlDicHelper
    {
        private static Lazy<DictionarySnapshot> dictionaries = new(LoadDictionaries);
        private static readonly Lock dictionaryFileLock = new();

        private static DictionarySnapshot Current => Volatile.Read(ref dictionaries).Value;
        public static IReadOnlyList<XmlDocument> EnhanceMenusDic => Current.EnhanceMenus;
        public static IReadOnlyList<XmlDocument> DetailedEditDic => Current.DetailedEdit;
        public static IReadOnlyList<XmlDocument> UwpModeItemsDic => Current.UwpModeItems;
        public static IReadOnlyDictionary<string, bool> EnhanceMenuPathDic => Current.EnhanceMenuPaths;
        public static IReadOnlyDictionary<Guid, bool> DetailedEditGuidDic => Current.DetailedEditGuids;

        private sealed record DictionarySnapshot(
            XmlDocument[] EnhanceMenus, XmlDocument[] DetailedEdit, XmlDocument[] UwpModeItems,
            Dictionary<string, bool> EnhanceMenuPaths, Dictionary<Guid, bool> DetailedEditGuids);

        public static void ReloadDics() =>
            Volatile.Write(ref dictionaries, new Lazy<DictionarySnapshot>(LoadDictionaries));

        private static DictionarySnapshot LoadDictionaries()
        {
            XmlDocument LoadXml(string xmlPath)
            {
                if (!File.Exists(xmlPath)) return null;
                try
                {
                    var doc = new XmlDocument();
                    var encoding = EncodingType.GetType(xmlPath);
                    var xml = File.ReadAllText(xmlPath, encoding).Trim();
                    doc.LoadXml(xml);
                    return doc;
                }
                catch (Exception e)
                {
                    Debug.WriteLine(e);
                    // Do not call a modal dialog while the lazy snapshot is still initializing.
                    Application.Current?.Dispatcher.InvokeAsync(
                        () => AppMessageBox.Show(e.Message + "\n" + xmlPath), DispatcherPriority.Background);
                    return null;
                }
            }

            XmlDocument[] LoadDic(string webPath, string userPath, Func<string> defaultContent)
            {
                lock (dictionaryFileLock)
                {
                    if (!File.Exists(webPath)) File.WriteAllText(webPath, defaultContent(), Encoding.Unicode);
                }
                return [LoadXml(webPath), LoadXml(userPath)];
            }

            var uwpModeItems = LoadDic(AppConfig.WebUwpModeItemsDic,
                AppConfig.UserUwpModeItemsDic, () => AppResources.UwpModeItemsDic);
            var enhanceMenus = LoadDic(AppConfig.WebEnhanceMenusDic,
                AppConfig.UserEnhanceMenusDic, () => AppResources.EnhanceMenusDic);
            var detailedEdit = LoadDic(AppConfig.WebDetailedEditDic,
                AppConfig.UserDetailedEditDic, () => AppResources.DetailedEditDic);

            var enhanceMenuPaths = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < enhanceMenus.Length; i++)
            {
                var doc = enhanceMenus[i];
                if (doc?.DocumentElement == null) continue;
                foreach (XmlNode pathXN in doc.SelectNodes("Data/Group/RegPath"))
                {
                    enhanceMenuPaths.TryAdd(pathXN.InnerText, i == 1);
                }
            }

            var detailedEditGuids = new Dictionary<Guid, bool>();
            for (var i = 0; i < detailedEdit.Length; i++)
            {
                var doc = detailedEdit[i];
                if (doc?.DocumentElement == null) continue;
                foreach (XmlNode guidXN in doc.SelectNodes("Data/Group/Guid"))
                {
                    if (Guid.TryParse(guidXN.InnerText, out var guid))
                        detailedEditGuids.TryAdd(guid, i == 1);
                }
            }
            return new DictionarySnapshot(enhanceMenus, detailedEdit, uwpModeItems, enhanceMenuPaths, detailedEditGuids);
        }

        public static bool JudgeOSVersion(XmlNode itemXN)
        {
            //return true;//测试用
            static bool JudgeOne(XmlNode osXN)
            {
                var ver = new Version(osXN.InnerText);
                var osVer = Environment.OSVersion.Version;
                var compare = osVer.CompareTo(ver);
                var symbol = ((XmlElement)osXN).GetAttribute("Compare");
                return symbol switch
                {
                    ">" => compare > 0,
                    "<" => compare < 0,
                    "=" => compare == 0,
                    ">=" => compare >= 0,
                    "<=" => compare <= 0,
                    _ => true,
                };
            }

            foreach (XmlNode osXN in itemXN.SelectNodes("OSVersion"))
            {
                if (!JudgeOne(osXN)) return false;
            }
            return true;
        }

        public static bool FileExists(XmlNode itemXN)
        {
            //return true;//测试用
            foreach (XmlNode feXN in itemXN.SelectNodes("FileExists"))
            {
                var path = Environment.ExpandEnvironmentVariables(feXN.InnerText);
                if (!File.Exists(path)) return false;
            }
            return true;
        }

        public static bool JudgeCulture(XmlNode itemXN, bool isBackup = false)
        {
            var culture = itemXN.SelectSingleNode("Culture")?.InnerText;
            if (string.IsNullOrEmpty(culture)) return true;
            if (isBackup)
            {
                // 备份时不区分语言，默认只备份en-US的项
                if (culture.Equals("en-US", StringComparison.OrdinalIgnoreCase)) return true;
                else return false;
            }
            if (culture.Equals(AppConfig.Language, StringComparison.OrdinalIgnoreCase)) return true;
            if (culture.Equals(CultureInfo.CurrentUICulture.Name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static byte[] ConvertToBinary(string value)
        {
            try
            {
                var strs = value.Split(' ');
                var bs = new byte[strs.Length];
                for (var i = 0; i < strs.Length; i++)
                {
                    bs[i] = Convert.ToByte(strs[i], 16);
                }
                return bs;
            }
            catch { return null; }
        }

        public static RegistryValueKind GetValueKind(string type, RegistryValueKind defaultKind)
        {
            return type.ToUpper() switch
            {
                "REG_SZ" => RegistryValueKind.String,
                "REG_BINARY" => RegistryValueKind.Binary,
                "REG_DWORD" => RegistryValueKind.DWord,
                "REG_QWORD" => RegistryValueKind.QWord,
                "REG_MULTI_SZ" => RegistryValueKind.MultiString,
                "REG_EXPAND_SZ" => RegistryValueKind.ExpandString,
                _ => defaultKind,
            };
        }
    }
}
