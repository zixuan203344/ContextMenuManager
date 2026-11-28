using ContextMenuManager.Methods;
using FluentIcons.Common;
using FluentIcons.Wpf;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using WpfImage = System.Windows.Controls.Image;

namespace ContextMenuManager.Controls
{
    public class MyList : UserControl
    {
        protected readonly StackPanel stackPanel = new();
        protected readonly ScrollViewer scrollViewer = new();

        public MyList()
        {
            Resources["MenuRowHeight"] = 50d;
            scrollViewer.Content = stackPanel;
            scrollViewer.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scrollViewer.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            Content = scrollViewer;
        }

        internal bool IsOrderFiltered { get; set; }
        internal bool IsSearchResults { get; private set; }

        internal void UseCompactRows(bool compact) => Resources["MenuRowHeight"] = compact ? 40d : 50d;

        internal void PrepareSearchResults()
        {
            IsSearchResults = true;
            IsOrderFiltered = true;
            scrollViewer.Content = null;
            Content = stackPanel;
        }

        public List<MyUserControl> Controls
        {
            get
            {
                List<MyUserControl> controls = [];
                foreach (var item in stackPanel.Children)
                {
                    if (item is MyUserControl control) controls.Add(control);
                    else throw new InvalidOperationException();
                }
                return controls;
            }
        }

        public bool Visible
        {
            get => Visibility == Visibility.Visible;
            set => Visibility = value ? Visibility.Visible : Visibility.Collapsed;
        }

        private MyListItem hoveredItem;
        public MyListItem HoveredItem
        {
            get => hoveredItem;
            set
            {
                if (hoveredItem == value) return;
                hoveredItem = value;
                HoveredItemChanged?.Invoke(this, null);
            }
        }

        public event EventHandler HoveredItemChanged;

        public void AddItem(MyUserControl control)
        {
            stackPanel.Children.Add(control);
        }

        public void AddItem(MyListItem item)
        {
            stackPanel.Children.Add(item.Control);
        }

        public void AddItems(MyListItem[] items)
        {
            Array.ForEach(items, AddItem);
        }

        public void AddItems(List<MyListItem> items)
        {
            items.ForEach(AddItem);
        }

        public void SetItemIndex(MyListItem item, int newIndex)
        {
            stackPanel.Children.Remove(item.Control);
            stackPanel.Children.Insert(newIndex, item.Control);
        }

        public int GetItemIndex(MyListItem item)
        {
            return stackPanel.Children.IndexOf(item.Control);
        }

        public void InsertItem(MyListItem item, int index)
        {
            if (item == null) return;
            stackPanel.Children.Insert(index, item.Control);
        }

        public void RemoveItem(MyListItem item)
        {
            if (item != null) stackPanel.Children.Remove(item.Control);
        }

        public virtual void ClearItems()
        {
            stackPanel.Children.Clear();
        }

        public void SortItemByText()
        {
            var items = stackPanel.Children.OfType<MyUserControl>().ToList();
            stackPanel.Children.Clear();
            items.Sort(new TextComparer());
            items.ForEach(AddItem);
        }

        public class TextComparer : IComparer<MyUserControl>
        {
            public int Compare(MyUserControl x, MyUserControl y)
            {
                return string.Compare(x.Item.Text, y.Item.Text, StringComparison.OrdinalIgnoreCase);
            }
        }

        public void Dispose()
        {
            Content = null;
        }
    }

    public class MyListItem
    {
        public MyUserControl Control { get; protected set; }

        protected readonly Grid grid;
        protected readonly Border iconHost;
        protected readonly TextBlock txtTitle;
        protected readonly StackPanel flpControls;

        public MyList List { get; protected set; }

        internal Action SearchNavigation { get; private set; }
        private FrameworkElement reorderHandle;

        internal bool IsRowAction(DependencyObject element) => element == flpControls || element == reorderHandle;

        internal void SetReorderAvailability(bool available, string reason)
        {
            if (reorderHandle == null) return;
            var text = available ? ReorderLabel : reason ?? UnavailableReorderLabel;
            reorderHandle.Cursor = available ? Cursors.SizeNS : Cursors.Arrow;
            reorderHandle.Opacity = available ? 1 : 0.45;
            reorderHandle.ToolTip = text;
            System.Windows.Automation.AutomationProperties.SetName(reorderHandle, text);
        }

        private static string ReorderLabel =>
            System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh"
                ? "拖动调整菜单顺序" : "Drag to reorder";

        private static string UnavailableReorderLabel =>
            System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh"
                ? "此菜单项当前无法调整顺序" : "This menu entry cannot be reordered";

        private Border CreateReorderHandle()
        {
            var icon = new FluentIcon
            {
                Icon = AppGlyphs.Sort,
                IconSize = IconSize.Size24,
                FontSize = 16,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            icon.SetBinding(System.Windows.Controls.Control.ForegroundProperty,
                new Binding(nameof(TextBlock.Foreground)) { Source = txtTitle });
            var handle = new Border
            {
                Background = Brushes.Transparent,
                Margin = new Thickness(6, 0, 0, 0),
                Width = 24,
                Height = 28,
                VerticalAlignment = VerticalAlignment.Center,
                Child = icon,
            };
            reorderHandle = handle;
            grid.ColumnDefinitions.Insert(0, new ColumnDefinition { Width = GridLength.Auto });
            foreach (UIElement child in grid.Children) Grid.SetColumn(child, Grid.GetColumn(child) + 1);
            grid.Children.Add(handle);
            return handle;
        }

        internal void AddUnavailableReorderHandle(string reason = null)
        {
            if (List.IsSearchResults || reorderHandle != null) return;
            CreateReorderHandle();
            SetReorderAvailability(false, reason);
        }

        internal void SetSearchNavigation(Action navigate)
        {
            txtTitle.Cursor = iconHost.Cursor = Cursors.Hand;
            txtTitle.TextTrimming = TextTrimming.CharacterEllipsis;
            SearchNavigation = navigate;
        }

        internal void AddReorderHandle(Func<MyListItem, bool> canMove, Action<MyListItem> move,
            Func<bool> canStart = null)
        {
            if (List.IsSearchResults) return;
            const string dataFormat = "ContextMenuManager.ReorderItem";
            var handle = CreateReorderHandle();
            SetReorderAvailability(true, null);

            Point? start = null;
            handle.PreviewMouseLeftButtonDown += (_, e) =>
            {
                if (List.IsOrderFiltered || !(canStart?.Invoke() ?? canMove(this))) return;
                start = e.GetPosition(handle);
                handle.CaptureMouse();
                e.Handled = true;
            };
            handle.PreviewMouseLeftButtonUp += (_, _) =>
            {
                start = null;
                handle.ReleaseMouseCapture();
            };
            handle.LostMouseCapture += (_, _) => start = null;
            handle.PreviewMouseMove += (_, e) =>
            {
                if (start is not Point origin || e.LeftButton != MouseButtonState.Pressed) return;
                var position = e.GetPosition(handle);
                if (Math.Abs(position.Y - origin.Y) < SystemParameters.MinimumVerticalDragDistance) return;
                start = null;
                handle.ReleaseMouseCapture();
                DragDrop.DoDragDrop(handle, new DataObject(dataFormat, this), DragDropEffects.Move);
            };

            MyListItem Source(DragEventArgs e) => e.Data.GetDataPresent(dataFormat, false)
                ? e.Data.GetData(dataFormat, false) as MyListItem : null;
            bool Accepts(MyListItem source) => source != null && !List.IsOrderFiltered &&
                source.List == List && source != this && canMove(source);
            Control.AllowDrop = true;
            Control.DragOver += (_, e) =>
            {
                e.Effects = Accepts(Source(e)) ? DragDropEffects.Move : DragDropEffects.None;
                e.Handled = true;
            };
            Control.Drop += (_, e) =>
            {
                var source = Source(e);
                if (!Accepts(source)) return;
                e.Handled = true;
                move(source);
            };
        }

        public MyListItem(MyList list)
        {
            if (list != null)
            {
                List = list;
                Control = new MyUserControl()
                {
                    Item = this
                };

                grid = new();
                iconHost = new() { Width = 32, Height = 32, Margin = new Thickness(20, 0, 10, 0) };
                txtTitle = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
                flpControls = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 20, 0) };

                Control.SetResourceReference(FrameworkElement.HeightProperty, "MenuRowHeight");
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                Grid.SetColumn(iconHost, 0);
                Grid.SetColumn(txtTitle, 1);
                Grid.SetColumn(flpControls, 2);

                grid.Children.Add(iconHost);
                grid.Children.Add(txtTitle);
                grid.Children.Add(flpControls);

                Control.Content = grid;

            }
        }

        private System.Drawing.Image _image;
        public System.Drawing.Image Image
        {
            get => _image;
            set
            {
                _image = value;
                _glyph = null;
                if (value != null) iconHost.Child = new WpfImage { Source = value.ToBitmapSource(), Stretch = Stretch.Uniform };
                else iconHost.Child = null;
            }
        }

        private Icon? _glyph;
        public Icon? Glyph
        {
            get => _glyph;
            set
            {
                _glyph = value;
                _image = null;
                if (value.HasValue)
                {
                    var icon = new FluentIcon
                    {
                        Icon = value.Value,
                        IconSize = IconSize.Size24,
                        FontSize = 28,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                    };
                    icon.SetBinding(System.Windows.Controls.Control.ForegroundProperty, new Binding(nameof(TextBlock.Foreground)) { Source = txtTitle });
                    iconHost.Child = icon;
                }
                else
                    iconHost.Child = null;
            }
        }

        private string _text;
        public string Text
        {
            get => _text;
            set
            {
                _text = value;
                if (List != null) txtTitle.Text = value;
            }
        }

        private bool _visible;
        public bool Visible
        {
            get => _visible;
            set
            {
                _visible = value;
                if (List != null) Control.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        public System.Drawing.Font Font { get; set; }

        public string SubText { get; set; }

        public bool HasImage
        {
            get => iconHost.Visibility == Visibility.Visible;
            set => iconHost.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
        }

        public void Dispose()
        {
            if (List != null) Control.Content = null;
        }

        public virtual void Indent()
        {

        }

        public void AddCtr(UIElement ctr)
        {
            AddCtr(ctr, 10);
        }

        public void AddCtr(UIElement ctr, int space)
        {
            if (ctr is FrameworkElement fe)
            {
                fe.VerticalAlignment = VerticalAlignment.Center;
                fe.Margin = new Thickness(0, 0, space, 0);
            }
            flpControls.Children.Insert(0, ctr);
        }

        public void AddCtrs(UIElement[] ctrs)
        {
            Array.ForEach(ctrs, AddCtr);
        }

        public void SetCtrIndex(UIElement ctr, int newIndex)
        {
            if (flpControls.Children.Contains(ctr))
            {
                flpControls.Children.Remove(ctr);
                flpControls.Children.Insert(newIndex, ctr);
            }
        }
    }

    public class MyUserControl : UserControl
    {
        public MyListItem Item { get; set; }
        private bool menuSelected;

        public MyUserControl()
        {
            Background = Brushes.Transparent;
            MouseEnter += (_, _) => UpdateBackground();
            MouseLeave += (_, _) => UpdateBackground();
        }

        internal void SetMenuSelected(bool selected)
        {
            menuSelected = selected;
            UpdateBackground();
        }

        private void UpdateBackground()
        {
            if (menuSelected) SetResourceReference(BackgroundProperty, "MenuRowSelectedBrush");
            else if (IsMouseOver) SetResourceReference(BackgroundProperty, "ListViewItemBackgroundPointerOver");
            else Background = Brushes.Transparent;
        }
    }
}
