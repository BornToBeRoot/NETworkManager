using Dragablz;
using NETworkManager.Controls;
using NETworkManager.Localization.Resources;
using NETworkManager.Models;
using NETworkManager.Models.Network;
using NETworkManager.Profiles;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;
using NETworkManager.Views;
using System;
using System.Collections.ObjectModel;
using System.Windows.Input;
using TracerouteProfile = NETworkManager.Profiles.Application.Traceroute;

namespace NETworkManager.ViewModels;

public class TracerouteHostViewModel : ProfileHostViewModelBase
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

    public TracerouteHostViewModel()
    {
        InterTabClient = new DragablzInterTabClient(ApplicationName.Traceroute);
        InterTabPartition = nameof(ApplicationName.Traceroute);

        var tabId = Guid.NewGuid();

        TabItems =
        [
            new DragablzTabItem(Strings.NewTab, new TracerouteView(tabId), tabId)
        ];

        InitializeProfileHost();
    }

    #endregion

    #region Profile host

    protected override ApplicationName ApplicationName => ApplicationName.Traceroute;

    #endregion

    #region ICommand & Actions

    public ICommand AddTabCommand => new RelayCommand(_ => AddTabAction());

    private void AddTabAction()
    {
        AddTab();
    }

    public ICommand TraceProfileCommand => new RelayCommand(_ => TraceProfileAction(), TraceProfile_CanExecute);

    private bool TraceProfile_CanExecute(object obj)
    {
        return !IsProfileSearching && SelectedProfile != null;
    }

    private void TraceProfileAction()
    {
        AddTab(SelectedProfile, StartProfile);
    }

    public ItemActionCallback CloseItemCommand => CloseItemAction;

    private void CloseItemAction(ItemActionCallbackArgs<TabablzControl> args)
    {
        ((args.DragablzItem.Content as DragablzTabItem)?.View as IDragablzTabItem)?.CloseTab();
    }

    #endregion

    #region Methods

    /// <summary>
    ///     Adds a tab.
    /// </summary>
    /// <param name="host">Host to trace, null for an empty tab.</param>
    /// <param name="start">Starts it. If false, the input is only filled in.</param>
    /// <param name="mode">Mode of the tab, null for the last used mode.</param>
    public void AddTab(string host = null, bool start = true, TracerouteMode? mode = null)
    {
        var tabId = Guid.NewGuid();

        TabItems.Add(new DragablzTabItem(string.IsNullOrEmpty(host) ? Strings.NewTab : host,
            new TracerouteView(tabId, host, start, mode), tabId));

        SelectedTabIndex = TabItems.Count - 1;
    }

    public void AddTab(ProfileInfo profile, bool start = true)
    {
        // The mode of the profile or its group, otherwise the last used one
        AddTab(profile.Traceroute_Host, start, TracerouteProfile.GetMode(profile));
    }

    #endregion
}
