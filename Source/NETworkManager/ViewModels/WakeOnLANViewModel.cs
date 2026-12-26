using NETworkManager.Controls;
using NETworkManager.Dialogs;
using NETworkManager.Localization.Resources;
using NETworkManager.Models;
using NETworkManager.Models.Network;
using NETworkManager.Profiles;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;
using System;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows.Data;
using System.Windows.Input;

namespace NETworkManager.ViewModels;

/// <summary>
/// ViewModel for the Wake on LAN feature.
/// </summary>
public class WakeOnLANViewModel : ProfileHostViewModelBase
{
    #region Variables

    /// <summary>
    /// Number of the last wake-up, see <see cref="WakeUp()"/>.
    /// </summary>
    private int _wakeUpId;

    /// <summary>
    /// Gets or sets a value indicating whether the Wake on LAN operation is running.
    /// </summary>
    public bool IsRunning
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

    /// <summary>
    /// Gets the collection view for the MAC address history.
    /// </summary>
    public ICollectionView MACAddressHistoryView { get; }

    /// <summary>
    /// Gets or sets the MAC address to wake up.
    /// </summary>
    public string MACAddress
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

    /// <summary>
    /// Gets the collection view for the broadcast address history.
    /// </summary>
    public ICollectionView BroadcastHistoryView { get; }

    /// <summary>
    /// Gets or sets the broadcast address.
    /// </summary>
    public string Broadcast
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

    /// <summary>
    /// Gets or sets a value indicating whether the status message is displayed.
    /// </summary>
    public bool IsStatusMessageDisplayed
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

    /// <summary>
    /// Gets the status message to display.
    /// </summary>
    public string StatusMessage
    {
        get;
        private set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    ///     Level of the status message (icon and color, see <see cref="StatusMessageText" />).
    /// </summary>
    public StatusLevel StatusMessageLevel
    {
        get;
        private set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the currently selected profile. Pre-fills <see cref="MACAddress"/>/<see cref="Broadcast"/>
    /// from the profile if it was selected by the user (not when the profile list is rebuilt, e.g. by a search or when
    /// the view is shown again - this would overwrite the input).
    /// </summary>
    public override ProfileInfo SelectedProfile
    {
        get => base.SelectedProfile;
        set
        {
            if (value == base.SelectedProfile)
                return;

            base.SelectedProfile = value;

            if (value != null && !IsProfileSelectedByCode)
                WakeUp(value, false);
        }
    }

    #endregion

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="WakeOnLANViewModel"/> class.
    /// </summary>
    public WakeOnLANViewModel()
    {
        MACAddressHistoryView =
            CollectionViewSource.GetDefaultView(SettingsManager.Current.WakeOnLan_MACAddressHistory);
        BroadcastHistoryView = CollectionViewSource.GetDefaultView(SettingsManager.Current.WakeOnLan_BroadcastHistory);

        InitializeProfileHost();
    }

    #endregion

    #region Profile host

    protected override ApplicationName ApplicationName => ApplicationName.WakeOnLAN;

    #endregion

    #region ICommands & Actions

    /// <summary>
    /// Gets the command to wake up the target.
    /// </summary>
    public ICommand WakeUpCommand => new RelayCommand(_ => WakeUpAction(), WakeUpAction_CanExecute);

    private bool WakeUpAction_CanExecute(object parameter)
    {
        return !DialogHelper.IsAnyDialogOpen() && !IsRunning;
    }

    private void WakeUpAction()
    {
        _ = WakeUp();
    }

    /// <summary>
    /// Gets the command to wake up the selected profile.
    /// </summary>
    public ICommand WakeUpProfileCommand => new RelayCommand(_ => WakeUpProfileAction(), WakeUpProfile_CanExecute);

    private bool WakeUpProfile_CanExecute(object obj)
    {
        // Not while a magic packet is sent: the inputs are read-only then (like the selection of a profile)
        return !IsRunning && !IsProfileSearching && SelectedProfile != null;
    }

    private void WakeUpProfileAction()
    {
        WakeUp(SelectedProfile, StartProfile);
    }

    #endregion

    #region Methods

    /// <summary>
    ///     Fills in the MAC address and broadcast address of the profile (or its group) and sends the magic packet.
    /// </summary>
    /// <param name="profile">Profile to wake up.</param>
    /// <param name="start">Sends the magic packet. If false, the values are only filled in.</param>
    public void WakeUp(ProfileInfo profile, bool start = true)
    {
        WakeUp(profile.WakeOnLAN_MACAddress,
            NETworkManager.Profiles.Application.WakeOnLAN.GetBroadcast(profile), start);
    }

    /// <summary>
    ///     Fills in the MAC address and broadcast address and sends the magic packet.
    /// </summary>
    /// <param name="macAddress">MAC address of the computer.</param>
    /// <param name="broadcast">
    ///     Broadcast address. If null, the current broadcast address is used. If empty (the network of the computer is not
    ///     known), a message is shown instead of sending the magic packet.
    /// </param>
    /// <param name="start">Sends the magic packet. If false, the values are only filled in.</param>
    public void WakeUp(string macAddress, string broadcast, bool start = true)
    {
        FillIn(macAddress, broadcast ?? Broadcast);

        if (start)
            _ = WakeUp();
    }

    /// <summary>
    ///     Sets the inputs and hides the message of the previous computer. A magic packet that is currently sent isn't
    ///     affected.
    /// </summary>
    private void FillIn(string macAddress, string broadcast)
    {
        MACAddress = macAddress;
        Broadcast = broadcast;

        IsStatusMessageDisplayed = false;
    }

    /// <summary>
    ///     Sets the broadcast address a MAC address of the history was last used with (the MAC address was selected from
    ///     the history). A MAC address without a saved one keeps the current broadcast address.
    /// </summary>
    /// <param name="macAddress">MAC address as in the history.</param>
    public void ApplyMACAddressHistory(string macAddress)
    {
        if (!IsRunning && HostHistoryOptions.Find(SettingsManager.Current.WakeOnLAN_MACAddressHistoryOptions,
                macAddress) is { } options)
            Broadcast = options.Broadcast;
    }

    /// <summary>
    ///     Sends the magic packet to the computer of the inputs.
    /// </summary>
    private async Task WakeUp()
    {
        // Another request (e.g. run command) can start while this one is running: only the last one shows its status
        var wakeUpId = ++_wakeUpId;

        IsStatusMessageDisplayed = false;
        IsRunning = true;

        var (message, level) = SendMagicPacket();

        // Make the user happy, let him see a reload animation (and he cannot spam the reload command)
        if (level == StatusLevel.Success)
            await Task.Delay(GlobalStaticConfiguration.ApplicationUIRefreshInterval);

        if (wakeUpId != _wakeUpId)
            return;

        StatusMessage = message;
        StatusMessageLevel = level;
        IsStatusMessageDisplayed = true;

        IsRunning = false;
    }

    /// <summary>
    ///     Checks the inputs (the ones of a profile or another tool are not validated by the view), sends the magic packet
    ///     and adds the inputs to the history.
    /// </summary>
    /// <returns>Status message and its level.</returns>
    private (string Message, StatusLevel Level) SendMagicPacket()
    {
        if (!MACAddressHelper.IsMACAddress(MACAddress))
            return (Strings.EnterValidMACAddress, StatusLevel.Error);

        if (string.IsNullOrWhiteSpace(Broadcast))
            return (Strings.BroadcastAddressMissingMessage, StatusLevel.Warning);

        if (!IPAddressHelper.TryParseIPv4Address(Broadcast, out var broadcastAddress))
            return (Strings.EnterValidIPv4Address, StatusLevel.Error);

        var macAddress = MACAddress.Trim();
        var broadcast = broadcastAddress.ToString();
        var port = SettingsManager.Current.WakeOnLAN_Port;

        ListHelper.Modify(SettingsManager.Current.WakeOnLan_MACAddressHistory, macAddress,
            SettingsManager.Current.General_HistoryListEntries);
        HostHistoryOptions.Set(SettingsManager.Current.WakeOnLAN_MACAddressHistoryOptions,
            SettingsManager.Current.WakeOnLan_MACAddressHistory, new WakeOnLANHistoryInfo(macAddress, broadcast));
        ListHelper.Modify(SettingsManager.Current.WakeOnLan_BroadcastHistory, broadcast,
            SettingsManager.Current.General_HistoryListEntries);

        try
        {
            WakeOnLAN.Send(new WakeOnLANInfo(WakeOnLAN.CreateMagicPacket(macAddress), broadcastAddress, port));
        }
        catch (Exception ex)
        {
            return (ex.Message, StatusLevel.Error);
        }

        return (string.Format(Strings.MagicPacketSentToXMessage, macAddress, $"{broadcast}:{port}"),
            StatusLevel.Success);
    }

    #endregion
}