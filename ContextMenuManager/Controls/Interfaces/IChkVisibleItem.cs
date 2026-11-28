using ContextMenuManager.Methods;
using iNKORE.UI.WPF.Modern.Controls;
using System;
using System.Windows;

namespace ContextMenuManager.Controls.Interfaces
{
    internal interface IChkVisibleItem
    {
        bool ItemVisible { get; set; }
        VisibleCheckBox ChkVisible { get; set; }
    }

    internal sealed class VisibleCheckBox : ToggleSwitch
    {
        public Action CheckChanged;

        public Func<bool> PreCheckChanging;

        private bool _loading;
        private bool _reverted;
        private bool _initialized;

        public VisibleCheckBox()
        {
            MinWidth = 0;
            Header = OnContent = OffContent = null;
            Toggled += VisibleCheckBox_Toggled;
        }

        public VisibleCheckBox(IChkVisibleItem item, bool isShellStoreDialog = false) : this()
        {
            var listItem = (MyListItem)item;
            listItem.AddCtr(this);

            listItem.Control.Loaded += (s, e) =>
            {
                _loading = true;
                try
                {
                    IsOn = item.ItemVisible;
                    if (!_initialized)
                    {
                        CheckChanged += () => item.ItemVisible = IsOn;
                        _initialized = true;
                    }
                    if (listItem is FoldSubItem subItem && subItem.FoldGroupItem != null) return;
                    if (isShellStoreDialog) return;
                    if (AppConfig.HideDisabledItems && !listItem.List.IsSearchResults) listItem.Visible = IsOn;
                }
                finally
                {
                    _loading = false;
                }
            };
        }

        private void VisibleCheckBox_Toggled(object sender, RoutedEventArgs e)
        {
            if (!_loading) CheckChanged?.Invoke();
        }

        internal bool TrySetMenuVisibility(IChkVisibleItem item, bool enabled)
        {
            var current = item.ItemVisible;
            SetDisplayState(current);
            if (current != enabled) IsOn = enabled;
            current = item.ItemVisible;
            SetDisplayState(current);
            return current == enabled;
        }

        private void SetDisplayState(bool enabled)
        {
            _loading = true;
            try
            {
                IsOn = enabled;
            }
            finally
            {
                _loading = false;
            }
        }

        protected override void OnToggled()
        {
            // We are loading the initial state, just set the toggle without invoking CheckChanged
            if (_loading)
            {
                base.OnToggled();
                return;
            }

            // We are reverting the toggle state
            if (_reverted)
            {
                _reverted = false;
                return;
            }

            if (PreCheckChanging == null || PreCheckChanging())
            {
                base.OnToggled();
            }
            // Revert the toggle state and do not invoke OnToggled again
            else if (!_reverted)
            {
                _reverted = true;
                IsOn = !IsOn;
            }
        }
    }
}
