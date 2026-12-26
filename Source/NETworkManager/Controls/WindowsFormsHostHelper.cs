using log4net;
using System;
using System.Windows.Forms.Integration;
using System.Windows.Interop;

namespace NETworkManager.Controls;

/// <summary>
///     Helper for the <see cref="WindowsFormsHost" /> of the tabs with an embedded window.
/// </summary>
public static class WindowsFormsHostHelper
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(WindowsFormsHostHelper));

    /// <summary>
    ///     Release the host and its child when the tab is closed. Must not be called when the tab is only unloaded (e.g.
    ///     dragged to another window).
    /// </summary>
    /// <param name="host">Host to release.</param>
    public static void Release(WindowsFormsHost host)
    {
        try
        {
            // The tab is removed from the window after it is closed: unregister first, Dispose() drops the handler that
            // would do it.
            ((IKeyboardInputSink)host).KeyboardInputSite?.Unregister();

            // Without Dispose() the InputManager of WPF keeps the host, the control of the tab and the child alive.
            host.Dispose();
        }
        catch (Exception ex)
        {
            Log.Error("Could not release the embedded window!", ex);
        }
    }
}
