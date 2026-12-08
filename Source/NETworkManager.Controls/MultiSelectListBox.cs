using System.Collections;
using System.Collections.Specialized;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace NETworkManager.Controls;

/// <summary>
///     List box with a bindable list of the selected items (like <see cref="MultiSelectDataGrid" />), e.g. for the
///     context menu, copy and the export of the selected items. With <see cref="SelectionMode.Extended" />, items can be
///     selected by dragging with the left mouse button like the rows of a data grid (scrolls at the top / bottom edge).
/// </summary>
public class MultiSelectListBox : ListBox
{
    private bool _isUpdatingSelection;

    // Drag selection: the item where the left mouse button was pressed, the item under the mouse
    private object _dragAnchor;
    private object _dragCurrent;

    public static readonly DependencyProperty SelectedItemsListProperty =
        DependencyProperty.Register(nameof(SelectedItemsList), typeof(IList), typeof(MultiSelectListBox),
            new PropertyMetadata(null, OnSelectedItemsListChanged));

    public MultiSelectListBox()
    {
        SelectionChanged += MultiSelectListBox_SelectionChanged;
    }

    /// <summary>
    ///     Selected items (two-way: changes of the list select the items).
    /// </summary>
    public IList SelectedItemsList
    {
        get => (IList)GetValue(SelectedItemsListProperty);
        set => SetValue(SelectedItemsListProperty, value);
    }

    private static void OnSelectedItemsListChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not MultiSelectListBox listBox)
            return;

        if (e.OldValue is INotifyCollectionChanged oldCollection)
            oldCollection.CollectionChanged -= listBox.SelectedItemsList_CollectionChanged;

        if (e.NewValue is INotifyCollectionChanged newCollection)
            newCollection.CollectionChanged += listBox.SelectedItemsList_CollectionChanged;

        listBox.UpdateSelectedItems();
    }

    private void SelectedItemsList_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
    {
        UpdateSelectedItems();
    }

    private void UpdateSelectedItems()
    {
        if (_isUpdatingSelection || SelectionMode == SelectionMode.Single)
            return;

        _isUpdatingSelection = true;

        try
        {
            SelectedItems.Clear();

            if (SelectedItemsList == null)
                return;

            foreach (var item in SelectedItemsList)
                SelectedItems.Add(item);
        }
        finally
        {
            _isUpdatingSelection = false;
        }
    }

    private void MultiSelectListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingSelection || SelectedItemsList == null)
            return;

        _isUpdatingSelection = true;

        try
        {
            SelectedItemsList.Clear();

            foreach (var item in SelectedItems)
                SelectedItemsList.Add(item);
        }
        finally
        {
            _isUpdatingSelection = false;
        }
    }

    #region Drag selection

    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseLeftButtonDown(e);

        _dragAnchor = null;
        _dragCurrent = null;

        // Not with Ctrl / Shift (handled by the list box), on a button in the item (e.g. expand) or in a text box (select
        // text of the details)
        if (SelectionMode != SelectionMode.Extended || Keyboard.Modifiers != ModifierKeys.None ||
            FindAncestor<ButtonBase>(e.OriginalSource as DependencyObject) != null ||
            FindAncestor<TextBoxBase>(e.OriginalSource as DependencyObject) != null)
            return;

        _dragAnchor = GetItemAt(e.GetPosition(this));
        _dragCurrent = _dragAnchor;
    }

    protected override void OnPreviewMouseMove(MouseEventArgs e)
    {
        base.OnPreviewMouseMove(e);

        if (_dragAnchor == null)
            return;

        if (e.LeftButton != MouseButtonState.Pressed)
        {
            EndDragSelection();
            return;
        }

        var position = e.GetPosition(this);

        // Outside of the list (mouse captured): scroll one line and take the first / last visible item
        if (position.Y < 0 || position.Y > ActualHeight)
        {
            var scrollViewer = FindDescendant<ScrollViewer>(this);

            if (position.Y < 0)
                scrollViewer?.LineUp();
            else
                scrollViewer?.LineDown();

            position.Y = position.Y < 0 ? 1 : ActualHeight - 1;
        }

        var item = GetItemAt(position);

        if (item == null || Equals(item, _dragCurrent))
            return;

        _dragCurrent = item;

        // Keep the events while the mouse leaves the list (scroll)
        if (!IsMouseCaptured)
            CaptureMouse();

        var start = Items.IndexOf(_dragAnchor);
        var end = Items.IndexOf(item);

        if (start < 0 || end < 0)
            return;

        var items = Items.Cast<object>().Skip(System.Math.Min(start, end)).Take(System.Math.Abs(end - start) + 1)
            .ToList();

        SetSelectedItems(items);
    }

    protected override void OnPreviewMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseLeftButtonUp(e);

        EndDragSelection();
    }

    private void EndDragSelection()
    {
        _dragAnchor = null;
        _dragCurrent = null;

        if (IsMouseCaptured)
            ReleaseMouseCapture();
    }

    /// <summary>
    ///     Gets the item at a position of the list box, <see langword="null" /> if there is none.
    /// </summary>
    private object GetItemAt(Point position)
    {
        var element = InputHitTest(position) as DependencyObject;
        var container = element != null ? ContainerFromElement(element) : null;

        return container != null ? ItemContainerGenerator.ItemFromContainer(container) : null;
    }

    private static T FindAncestor<T>(DependencyObject element) where T : DependencyObject
    {
        while (element != null)
        {
            if (element is T match)
                return match;

            element = element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);
        }

        return null;
    }

    private static T FindDescendant<T>(DependencyObject element) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
        {
            var child = VisualTreeHelper.GetChild(element, i);

            if (child is T match)
                return match;

            if (FindDescendant<T>(child) is { } descendant)
                return descendant;
        }

        return null;
    }

    #endregion
}
