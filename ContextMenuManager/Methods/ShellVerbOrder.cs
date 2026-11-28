using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace ContextMenuManager.Methods
{
    internal sealed class ShellVerbOrder
    {
        private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;
        private static readonly char[] Separators = [',', ' ', '\t'];
        private readonly string[] names;
        private readonly Dictionary<string, string> positions = new(Names);
        private readonly HashSet<string> disabledVerbs = new(Names);
        private readonly bool keepsNoDefault;
        private readonly bool canWriteOrder;
        private readonly string defaultVerb;
        private readonly string[] baseOrder;
        private readonly string[] currentOrder;

        private static readonly string[] ConditionalVerbValues =
        [
            "LegacyDisable", "ProgrammaticAccessOnly", "Extended", "AppliesTo",
            "HideBasedOnVelocityId", "ShowBasedOnVelocityId", "OnlyInBrowserWindow",
            "SuppressionPolicy", "SuppressionPolicyEx", "CommandStateHandler", "ExplorerCommandHandler"
        ];

        public ShellVerbOrder(RegistryKey shell)
        {
            names = shell.GetSubKeyNames();
            var value = shell.GetValue("", null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            var order = value as string;
            var hasOrderValue = !string.IsNullOrEmpty(order);
            var configured = order?.Split(Separators, StringSplitOptions.RemoveEmptyEntries) ?? [];
            foreach (var name in names)
            {
                using var verb = shell.OpenSubKey(name);
                if (verb?.GetValue("LegacyDisable") != null || verb?.GetValue("ProgrammaticAccessOnly") != null)
                    disabledVerbs.Add(name);
                var position = verb?.GetValue("Position") as string;
                if (Names.Equals(position, "Top")) positions[name] = "Top";
                if (Names.Equals(position, "Bottom")) positions[name] = "Bottom";
            }
            defaultVerb = hasOrderValue
                ? configured.FirstOrDefault(name => names.Contains(name, Names))
                : names.FirstOrDefault(name => Names.Equals(name, "open")) ?? names.FirstOrDefault();
            keepsNoDefault = hasOrderValue && defaultVerb == null;
            using var defaultKey = defaultVerb == null ? null : shell.OpenSubKey(defaultVerb);
            canWriteOrder = (value == null || value is string && shell.GetValueKind("") == RegistryValueKind.String)
                && configured.All(name => names.Contains(name, Names))
                && defaultKey != null
                && CanSerialize(defaultVerb)
                && !defaultKey.GetValueNames().Any(name => ConditionalVerbValues.Contains(name, Names))
                && (defaultKey.GetValue("CommandFlags") is not int flags || (flags & 8) == 0);
            var preferredOrder = hasOrderValue ? configured : defaultVerb is null ? [] : [defaultVerb];
            baseOrder = preferredOrder.Where(name => names.Contains(name, Names)).Concat(names).Distinct(Names).ToArray();
            currentOrder = ApplyPositions(baseOrder);
        }

        public IReadOnlyList<string> Order => currentOrder;
        public bool IsDisabled(string name) => disabledVerbs.Contains(name);

        private string[] ApplyPositions(IEnumerable<string> order, string moved = null, string newPosition = null)
        {
            var entries = order.ToArray();
            string Position(string name) => Names.Equals(name, moved) ? newPosition : positions.GetValueOrDefault(name);
            return entries.Where(name => Position(name) == "Top").Reverse()
                .Concat(entries.Where(name => Position(name) == null))
                .Concat(entries.Where(name => Position(name) == "Bottom")).ToArray();
        }

        private bool IsFixed(string name) => Names.Equals(name, defaultVerb) || positions.ContainsKey(name);
        private static bool CanSerialize(string name) => name.IndexOfAny(Separators) < 0;

        public bool CanStart(string name) => !IsDisabled(name) &&
            (keepsNoDefault || canWriteOrder && !IsFixed(name)) &&
            currentOrder.Any(target => TryMove(name, target, out _, out _));

        public bool TryMove(string source, string target, out string value, out bool setPosition)
        {
            value = null;
            setPosition = false;
            if (IsDisabled(source) || IsDisabled(target)) return false;
            if (!keepsNoDefault && (!canWriteOrder || IsFixed(source) || IsFixed(target))) return false;
            var from = Array.FindIndex(currentOrder, name => Names.Equals(name, source));
            var to = Array.FindIndex(currentOrder, name => Names.Equals(name, target));
            if (from < 0 || to < 0 || from == to) return false;
            var desired = currentOrder.ToList();
            desired.RemoveAt(from);
            desired.Insert(to, source);

            if (defaultVerb == null)
            {
                // A nonempty verb list would give a menu with "none" a default action.
                // Only accept drops that a single Position change can express exactly.
                setPosition = true;
                foreach (var position in new[] { null, "Top", "Bottom" })
                {
                    if (!SameEnabledOrder(desired, ApplyPositions(names, source, position))) continue;
                    value = position;
                    return true;
                }
                return false;
            }

            var movable = new Queue<string>(desired.Where(name => !IsFixed(name)));
            var reordered = baseOrder.Select(name => IsFixed(name) ? name : movable.Dequeue()).ToArray();
            var serializable = reordered.Where(CanSerialize).ToArray();

            // Windows appends verbs that are omitted from the explicit list in registry order.
            // This allows usable verbs to move even when an unrelated key contains a delimiter.
            for (var length = serializable.Length; length > 0; length--)
            {
                var prefix = serializable.Take(length);
                var candidate = ApplyPositions(prefix.Concat(names).Distinct(Names));
                if (!SameEnabledOrder(desired, candidate)) continue;
                value = string.Join(",", prefix);
                return true;
            }
            return false;
        }

        private bool SameEnabledOrder(IEnumerable<string> desired, IEnumerable<string> candidate) =>
            desired.Where(name => !IsDisabled(name)).SequenceEqual(candidate.Where(name => !IsDisabled(name)), Names);

        public static void Save(string shellPath, string source, string value, bool setPosition)
        {
            var writePath = setPosition ? $@"{shellPath}\{source}" : shellPath;
            using (var writeKey = RegistryEx.GetRegistryKeyWithoutTakingOwnership(writePath, writable: true))
            {
                if (writeKey == null) throw new IOException(writePath);
                if (setPosition && value == null) writeKey.DeleteValue("Position", false);
                else writeKey.SetValue(setPosition ? "Position" : "", value, RegistryValueKind.String);
            }
            NotifyExplorer();
        }

        public static void NotifyExplorer() => SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);

        [DllImport("shell32.dll", ExactSpelling = true)]
        private static extern void SHChangeNotify(uint eventId, uint flags, IntPtr item1, IntPtr item2);
    }
}
