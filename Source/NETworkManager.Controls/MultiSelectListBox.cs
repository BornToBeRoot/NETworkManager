using System.Collections;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;

namespace NETworkManager.Controls;

/// <summary>
///     List box with a bindable list of the selected items (like <see cref="MultiSelectDataGrid" />), e.g. for the
///     context menu, copy and the export of the selected items.
/// </summary>
public class MultiSelectListBox : ListBox
{
    private bool _isUpdatingSelection;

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
}
