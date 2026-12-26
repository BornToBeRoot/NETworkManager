using Dragablz;
using NETworkManager.Appearance;
using NETworkManager.Localization;
using NETworkManager.Models;
using NETworkManager.Settings;
using NETworkManager.Utilities.WPF;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Input;

namespace NETworkManager.Controls;

public sealed partial class DragablzTabHostWindow : INotifyPropertyChanged
{
    #region Constructor

    public DragablzTabHostWindow(ApplicationName applicationName)
    {
        InitializeComponent();
        DataContext = this;

        ApplicationName = applicationName;

        InterTabClient = new DragablzInterTabClient(applicationName);
        InterTabPartition = applicationName.ToString();

        Title =
            $"NETworkManager {AssemblyManager.Current.Version} - {ResourceTranslator.Translate(ResourceIdentifier.ApplicationName, applicationName)}";
    }

    #endregion

    #region Methods

    private async void FocusEmbeddedWindow()
    {
        // Delay the focus to prevent blocking the ui
        // Detect if window is resizing
        do
        {
            await Task.Delay(250);
        } while (Control.MouseButtons == MouseButtons.Left);

        /* Don't continue if
           - Header ContextMenu is opened
        */
        if (HeaderContextMenuIsOpen)
            return;

        // Return if the application is not an embedded window
        if (!_embeddedWindowApplicationNames.Contains(ApplicationName))
            return;

        DragablzTabItem.FocusSelectedEmbeddedWindow(this);
    }

    #endregion

    #region PropertyChangedEventHandler

    public event PropertyChangedEventHandler PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    #endregion

    #region Variables

    public IInterTabClient InterTabClient { get; }

    private readonly HashSet<ApplicationName> _embeddedWindowApplicationNames =
    [
        ApplicationName.PowerShell,
        ApplicationName.PuTTY
    ];

    public ApplicationName ApplicationName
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

    public bool HeaderContextMenuIsOpen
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

    #region ICommand & Actions

    public ItemActionCallback CloseItemCommand => CloseItemAction;

    private void CloseItemAction(ItemActionCallbackArgs<TabablzControl> args)
    {
        ((IDragablzTabItem)((DragablzTabItem)args.DragablzItem.Content).View).CloseTab();
    }

    #region PowerShell commands

    private bool PowerShell_IsConnected_CanExecute(object view)
    {
        if (view is PowerShellControl control)
            return control.IsConnected;

        return false;
    }

    public ICommand PowerShell_ReconnectCommand => new RelayCommand(PowerShell_ReconnectAction);

    private void PowerShell_ReconnectAction(object view)
    {
        if (view is PowerShellControl control)
            if (control.ReconnectCommand.CanExecute(null))
                control.ReconnectCommand.Execute(null);
    }

    public ICommand PowerShell_ResizeWindowCommand =>
        new RelayCommand(PowerShell_ResizeWindowAction, PowerShell_IsConnected_CanExecute);

    private void PowerShell_ResizeWindowAction(object view)
    {
        if (view is PowerShellControl control)
            control.ResizeEmbeddedWindow();
    }

    #endregion

    #region PuTTY commands

    private bool PuTTY_IsConnected_CanExecute(object view)
    {
        if (view is PuTTYControl control)
            return control.IsConnected;

        return false;
    }

    public ICommand PuTTY_ReconnectCommand => new RelayCommand(PuTTY_ReconnectAction);

    private void PuTTY_ReconnectAction(object view)
    {
        if (view is PuTTYControl control)
            if (control.ReconnectCommand.CanExecute(null))
                control.ReconnectCommand.Execute(null);
    }

    public ICommand PuTTY_ResizeWindowCommand =>
        new RelayCommand(PuTTY_ResizeWindowAction, PuTTY_IsConnected_CanExecute);

    private void PuTTY_ResizeWindowAction(object view)
    {
        if (view is PuTTYControl control)
            control.ResizeEmbeddedWindow();
    }

    public ICommand PuTTY_RestartSessionCommand =>
        new RelayCommand(PuTTY_RestartSessionAction, PuTTY_IsConnected_CanExecute);

    private void PuTTY_RestartSessionAction(object view)
    {
        if (view is PuTTYControl control)
            control.RestartSession();
    }

    #endregion

    #region TigerVNC commands

    public ICommand TigerVNC_ReconnectCommand => new RelayCommand(TigerVNC_ReconnectAction);

    private void TigerVNC_ReconnectAction(object view)
    {
        if (view is TigerVNCControl control)
            if (control.ReconnectCommand.CanExecute(null))
                control.ReconnectCommand.Execute(null);
    }

    #endregion

    #region WebConsole commands

    public ICommand WebConsole_ReloadCommand => new RelayCommand(WebConsole_RefreshAction);

    private void WebConsole_RefreshAction(object view)
    {
        if (view is WebConsoleControl control)
            if (control.ReloadCommand.CanExecute(null))
                control.ReloadCommand.Execute(null);
    }

    #endregion

    #endregion

    #region Events

    private void MetroWindow_Activated(object sender, EventArgs e)
    {
        FocusEmbeddedWindow();
    }

    private void DragablzTabHostWindow_OnClosing(object sender, CancelEventArgs e)
    {
        foreach (var tabItem in DragablzTabItem.GetTabItems(this).ToList())
            ((IDragablzTabItem)tabItem.View).CloseTab();

        // Reset the dragging state - only if this window is dragged (e.g. closed while merged into another window,
        // IsDraggingWindowChanged doesn't change back then). Another window of the application can be dragged while
        // this one closes (e.g. its last session ended): its placeholders must stay.
        if (!VisualTreeHelper.FindVisualChildren<TabablzControl>(this).Any(x => x.IsDraggingWindow))
            return;

        switch (ApplicationName)
        {
            case ApplicationName.RemoteDesktop:
                ConfigurationManager.Current.IsRemoteDesktopWindowDragging = false;
                break;
            case ApplicationName.PowerShell:
                ConfigurationManager.Current.IsPowerShellWindowDragging = false;
                break;
            case ApplicationName.PuTTY:
                ConfigurationManager.Current.IsPuTTYWindowDragging = false;
                break;
            case ApplicationName.TigerVNC:
                ConfigurationManager.Current.IsTigerVNCWindowDragging = false;
                break;
            case ApplicationName.WebConsole:
                ConfigurationManager.Current.IsWebConsoleWindowDragging = false;
                break;
        }
    }

    private void TabablzControl_OnIsDraggingWindowChanged(object sender, RoutedPropertyChangedEventArgs<bool> e)
    {
        // Set the dragging state
        switch (ApplicationName)
        {
            case ApplicationName.RemoteDesktop:
                ConfigurationManager.Current.IsRemoteDesktopWindowDragging = e.NewValue;
                break;
            case ApplicationName.PowerShell:
                ConfigurationManager.Current.IsPowerShellWindowDragging = e.NewValue;
                break;
            case ApplicationName.PuTTY:
                ConfigurationManager.Current.IsPuTTYWindowDragging = e.NewValue;
                break;
            case ApplicationName.TigerVNC:
                ConfigurationManager.Current.IsTigerVNCWindowDragging = e.NewValue;
                break;
            case ApplicationName.WebConsole:
                ConfigurationManager.Current.IsWebConsoleWindowDragging = e.NewValue;
                break;
        }
    }

    #endregion

    #region Window transparency

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        WindowTransparencyHelper.Apply(this, AppearanceManager.WindowTransparency);
    }

    #endregion
}
