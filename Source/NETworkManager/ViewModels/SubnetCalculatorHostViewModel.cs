using System;
using System.Collections.ObjectModel;
using System.Windows.Input;
using Dragablz;
using NETworkManager.Controls;
using NETworkManager.Localization.Resources;
using NETworkManager.Models;
using NETworkManager.Navigation;
using NETworkManager.Utilities.WPF;
using NETworkManager.Views;

namespace NETworkManager.ViewModels;

public class SubnetCalculatorHostViewModel : ViewModelBase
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

    public SubnetCalculatorHostViewModel()
    {
        InterTabClient = new DragablzInterTabClient(ApplicationName.SubnetCalculator);
        InterTabPartition = nameof(ApplicationName.SubnetCalculator);

        var tabId = Guid.NewGuid();

        TabItems =
        [
            new DragablzTabItem(Strings.NewTab, new SubnetCalculatorView(tabId), tabId)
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
    /// <param name="request">Subnet to calculate (e.g. from the run command), null for an empty tab.</param>
    public void AddTab(ApplicationRequest request = null)
    {
        var tabId = Guid.NewGuid();

        TabItems.Add(new DragablzTabItem(string.IsNullOrEmpty(request?.Target) ? Strings.NewTab : request.Target,
            new SubnetCalculatorView(tabId, request), tabId));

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