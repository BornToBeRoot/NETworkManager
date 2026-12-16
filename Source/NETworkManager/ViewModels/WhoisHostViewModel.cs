using Dragablz;
using NETworkManager.Controls;
using NETworkManager.Localization.Resources;
using NETworkManager.Models;
using NETworkManager.Profiles;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;
using NETworkManager.Views;
using System;
using System.Collections.ObjectModel;
using System.Windows.Input;

namespace NETworkManager.ViewModels;

public class WhoisHostViewModel : ProfileHostViewModelBase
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

    #region Constructor

    public WhoisHostViewModel()
    {
        InterTabClient = new DragablzInterTabClient(ApplicationName.Whois);
        InterTabPartition = nameof(ApplicationName.Whois);

        var tabId = Guid.NewGuid();

        TabItems =
        [
            new DragablzTabItem(Strings.NewTab, new WhoisView(tabId), tabId)
        ];

        InitializeProfileHost();
    }

    #endregion

    #region Profile host

    protected override ApplicationName ApplicationName => ApplicationName.Whois;

    #endregion

    #region ICommand & Actions

    public ICommand AddTabCommand => new RelayCommand(_ => AddTabAction());

    private void AddTabAction()
    {
        AddTab();
    }

    public ICommand QueryProfileCommand => new RelayCommand(_ => QueryProfileAction(), QueryProfile_CanExecute);

    private bool QueryProfile_CanExecute(object obj)
    {
        return !IsProfileSearching && SelectedProfile != null;
    }

    private void QueryProfileAction()
    {
        AddTab(SelectedProfile, StartProfile);
    }

    public ItemActionCallback CloseItemCommand => CloseItemAction;

    private static void CloseItemAction(ItemActionCallbackArgs<TabablzControl> args)
    {
        ((args.DragablzItem.Content as DragablzTabItem)?.View as IDragablzTabItem)?.CloseTab();
    }

    #endregion

    #region Methods

    public void AddTab(string domain = null, bool start = true)
    {
        var tabId = Guid.NewGuid();

        TabItems.Add(new DragablzTabItem(string.IsNullOrEmpty(domain) ? Strings.NewTab : domain, new WhoisView(tabId, domain, start),
            tabId));

        SelectedTabIndex = TabItems.Count - 1;
    }

    public void AddTab(ProfileInfo profile, bool start = true)
    {
        AddTab(profile.Whois_Domain, start: start);
    }

    #endregion
}
