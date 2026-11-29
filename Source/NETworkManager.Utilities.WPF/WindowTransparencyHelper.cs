using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace NETworkManager.Utilities.WPF;

/// <summary>
/// Makes a whole window transparent (uniform alpha of a system layered window, applied by Windows / DWM). Unlike
/// <see cref="Window.AllowsTransparency" /> (per-pixel transparency, rendered by WPF) it can be changed while the window
/// is shown and keeps the embedded windows (Remote Desktop, PuTTY, PowerShell, TigerVNC, WebView2) visible - they become
/// transparent too.
/// </summary>
/// <remarks>
/// WPF removes <c>WS_EX_LAYERED</c> from a top-level window without <see cref="Window.AllowsTransparency" /> in
/// <c>WM_STYLECHANGING</c> (<c>HwndTarget</c>: "prevents an external program from making us system-layered"), also when
/// it updates its render settings later. A hook of the window (called before the one of WPF) keeps the style while the
/// window should be transparent.
/// </remarks>
public static class WindowTransparencyHelper
{
    // https://learn.microsoft.com/windows/win32/winmsg/extended-window-styles
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_LAYERED = 0x00080000;

    // https://learn.microsoft.com/windows/win32/winmsg/wm-stylechanging
    private const int WM_STYLECHANGING = 0x007C;

    // https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-setlayeredwindowattributes
    private const int LWA_ALPHA = 0x00000002;

    // https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-redrawwindow
    private const int RDW_INVALIDATE = 0x0001;
    private const int RDW_ERASE = 0x0004;
    private const int RDW_ALLCHILDREN = 0x0080;
    private const int RDW_FRAME = 0x0400;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RedrawWindow(IntPtr hWnd, IntPtr lprcUpdate, IntPtr hrgnUpdate, uint flags);

    /// <summary>
    /// Transparency of the window in percent that the hook keeps (0 = WPF may remove the layered style again).
    /// </summary>
    private static readonly DependencyProperty TransparencyProperty =
        DependencyProperty.RegisterAttached("Transparency", typeof(int), typeof(WindowTransparencyHelper),
            new PropertyMetadata(0));

    /// <summary>
    /// Hook of the window, added once.
    /// </summary>
    private static readonly DependencyProperty HookProperty =
        DependencyProperty.RegisterAttached("Hook", typeof(HwndSourceHook), typeof(WindowTransparencyHelper),
            new PropertyMetadata(null));

    /// <summary>
    /// Converts the transparency in percent (0 = opaque) to the alpha of the layered window (255 = opaque).
    /// </summary>
    /// <param name="transparency">Transparency in percent, clamped to 0 - 100.</param>
    /// <returns>Alpha value (0 - 255).</returns>
    public static byte GetAlpha(int transparency)
    {
        var value = Math.Clamp(transparency, 0, 100);

        // Rounded half up (integer math, Math.Round would round 178.5 to 178)
        return (byte)((255 * (100 - value) + 50) / 100);
    }

    /// <summary>
    /// Makes the window transparent (<paramref name="transparency" /> in percent) or opaque again (0). Does nothing
    /// before the window has a handle (call it in / after SourceInitialized).
    /// </summary>
    /// <param name="window">Window to change.</param>
    /// <param name="transparency">Transparency in percent (0 = opaque, removes the layered style again).</param>
    public static void Apply(Window window, int transparency)
    {
        var handle = new WindowInteropHelper(window).Handle;

        if (handle == IntPtr.Zero)
            return;

        transparency = Math.Clamp(transparency, 0, 100);

        // The hook keeps the layered style as long as this value is > 0, so set it before the style is changed
        window.SetValue(TransparencyProperty, transparency);

        if (transparency > 0 && window.GetValue(HookProperty) == null)
        {
            var source = HwndSource.FromHwnd(handle);

            if (source == null)
                return;

            HwndSourceHook hook = (IntPtr _, int msg, IntPtr wParam, IntPtr lParam, ref bool handled) =>
                WndProc(window, msg, wParam, lParam, ref handled);

            source.AddHook(hook);
            window.SetValue(HookProperty, hook);
        }

        var exStyle = GetWindowLongPtr(handle, GWL_EXSTYLE).ToInt64();
        var isLayered = (exStyle & WS_EX_LAYERED) != 0;

        if (transparency == 0)
        {
            // Opaque: remove the layered style again, so a disabled option has no side effects (WPF only allows it
            // with the hook, so it was set here)
            if (!isLayered)
                return;

            SetWindowLongPtr(handle, GWL_EXSTYLE, new IntPtr(exStyle & ~WS_EX_LAYERED));

            // Windows doesn't repaint the window after the layered style is removed
            RedrawWindow(handle, IntPtr.Zero, IntPtr.Zero, RDW_ERASE | RDW_INVALIDATE | RDW_FRAME | RDW_ALLCHILDREN);

            return;
        }

        if (!isLayered)
            SetWindowLongPtr(handle, GWL_EXSTYLE, new IntPtr(exStyle | WS_EX_LAYERED));

        SetLayeredWindowAttributes(handle, 0, GetAlpha(transparency), LWA_ALPHA);
    }

    private static IntPtr WndProc(Window window, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        // Keep the layered style while the window should be transparent. Handled, so WPF (HwndTarget) doesn't remove
        // it again. STYLESTRUCT: styleOld (offset 0), styleNew (offset 4).
        // wParam unchecked like WPF: ToInt32() throws on 64-bit if the value doesn't fit
        if (msg != WM_STYLECHANGING || unchecked((int)wParam.ToInt64()) != GWL_EXSTYLE ||
            (int)window.GetValue(TransparencyProperty) == 0)
            return IntPtr.Zero;

        var styleNew = Marshal.ReadInt32(lParam, 4);
        Marshal.WriteInt32(lParam, 4, styleNew | WS_EX_LAYERED);

        handled = true;

        return IntPtr.Zero;
    }
}
