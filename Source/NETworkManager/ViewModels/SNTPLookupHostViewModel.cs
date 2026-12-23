using System;
using System.Collections.ObjectModel;
using System.Windows.Input;
using Dragablz;
using NETworkManager.Controls;
using NETworkManager.Localization.Resources;
using NETworkManager.Models;
using NETworkManager.Utilities.WPF;
using NETworkManager.Views;

namespace NETworkManager.ViewModels;

public class SNTPLookupHostViewModel : ViewModelBase
{
    #region Variables

    public IInterTabClient InterTabClient { get; }

    public string InterTabPartition
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ObservableCollection<DragablzTabItem> TabItems { get; }

    public int SelectedTabIndex
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    #endregion

    #region Constructor, load settings

    public SNTPLookupHostViewModel()
    {
        InterTabClient = new DragablzInterTabClient(ApplicationName.SNTPLookup);
        InterTabPartition = nameof(ApplicationName.SNTPLookup);

        var tabId = Guid.NewGuid();

        TabItems =
        [
            new DragablzTabItem(Strings.NewTab, new SNTPLookupView(tabId), tabId)
        ];
    }

    #endregion

    #region ICommand & Actions

    public ICommand AddTabCommand => new RelayCommand(_ => AddTabAction());

    private void AddTabAction()
    {
        AddTab();
    }

    public ItemActionCallback CloseItemCommand => CloseItemAction;

    private static void CloseItemAction(ItemActionCallbackArgs<TabablzControl> args)
    {
        ((args.DragablzItem.Content as DragablzTabItem)?.View as IDragablzTabItem)?.CloseTab();
    }

    #endregion

    #region Methods

    /// <summary>
    /// Adds a new tab.
    /// </summary>
    /// <param name="sntpServer">SNTP server input, null for the last used one.</param>
    /// <param name="start">Queries the server. If false, the input is only filled in.</param>
    public void AddTab(string sntpServer = null, bool start = true)
    {
        var tabId = Guid.NewGuid();

        TabItems.Add(new DragablzTabItem(string.IsNullOrEmpty(sntpServer) ? Strings.NewTab : sntpServer,
            new SNTPLookupView(tabId, sntpServer, start), tabId));

        SelectedTabIndex = TabItems.Count - 1;
    }

    public void OnViewVisible()
    {
    }

    public void OnViewHide()
    {
    }

    #endregion
}