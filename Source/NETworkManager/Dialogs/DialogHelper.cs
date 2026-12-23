using MahApps.Metro.Controls;
using NETworkManager.Localization.Resources;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.ViewModels;
using NETworkManager.Views;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace NETworkManager.Dialogs
{
    /// <summary>
    /// Helper class for showing dialog messages.
    /// </summary>
    public static class DialogHelper
    {
        static DialogHelper()
        {
            // A closing dialog is still visible until it is faded out: ignore input, otherwise e.g. a double click on
            // "Save" adds a profile twice
            EventManager.RegisterClassHandler(typeof(ChildWindow), UIElement.PreviewKeyDownEvent,
                new KeyEventHandler(ChildWindow_PreviewInput));
            EventManager.RegisterClassHandler(typeof(ChildWindow), UIElement.PreviewMouseDownEvent,
                new MouseButtonEventHandler(ChildWindow_PreviewInput));

            // Commands are blocked until the dialog is closed (see IsAnyDialogOpen), enable their buttons again
            EventManager.RegisterClassHandler(typeof(ChildWindow), ChildWindow.ClosingFinishedEvent,
                new RoutedEventHandler((_, _) => CommandManager.InvalidateRequerySuggested()));
        }

        private static void ChildWindow_PreviewInput(object sender, InputEventArgs e)
        {
            if (sender is ChildWindow { IsOpen: false })
                e.Handled = true;
        }

        /// <summary>
        /// Occurs before a message or confirmation dialog is shown, e.g. so a dialog that stays open (the run command
        /// with Ctrl+Enter) can close itself first instead of the dialogs being shown on top of each other.
        /// </summary>
        public static event EventHandler DialogOpening;

        /// <summary>
        /// Displays a modal message dialog with an OK button, allowing the user to acknowledge the message before
        /// continuing.
        /// </summary>
        /// <remarks>The dialog is shown as a child window of the specified parent. The method is
        /// asynchronous and returns when the dialog is dismissed by the user.</remarks>
        /// <param name="parentWindow">The parent window that will host the message dialog. Cannot be null.</param>
        /// <param name="title">The title text displayed in the message dialog window. Cannot be null.</param>
        /// <param name="message">The main message content shown in the dialog. Cannot be null.</param>
        /// <param name="icon">The icon to display in the dialog, indicating the message type. Defaults to Info if not specified.</param>
        /// <param name="confirmButtonText">The text to display on the confirm button. If null, a default value is used.</param>
        /// <returns>A task that completes when the user closes the message dialog.</returns>
        public static Task ShowMessageAsync(Window parentWindow, string title, string message, ChildWindowIcon icon = ChildWindowIcon.Info, string confirmButtonText = null)
        {
            confirmButtonText ??= Strings.OK;

            DialogOpening?.Invoke(null, EventArgs.Empty);

            var childWindow = new MessageChildWindow();

            var childWindowViewModel = new MessageViewModel(_ =>
            {
                childWindow.IsOpen = false;
                ConfigurationManager.Current.IsChildWindowOpen = false;
            }, message, icon, confirmButtonText);

            childWindow.Title = title;

            childWindow.DataContext = childWindowViewModel;

            ConfigurationManager.Current.IsChildWindowOpen = true;

            return parentWindow.ShowChildWindowAsync(childWindow);
        }

        /// <summary>
        /// Displays an asynchronous modal dialog with OK and Cancel buttons, allowing the user to confirm or cancel an
        /// action.
        /// </summary>
        /// <remarks>The dialog is shown as a child window of the specified parent. The method does not
        /// return until the user closes the dialog. Custom button text and icon can be provided to tailor the dialog to
        /// specific scenarios.</remarks>
        /// <param name="parentWindow">The parent window that hosts the child dialog. Cannot be null.</param>
        /// <param name="title">The title text displayed in the dialog window.</param>
        /// <param name="message">The message content shown to the user in the dialog.</param>
        /// <param name="icon">The icon displayed in the dialog to indicate the message type. Defaults to Info.</param>
        /// <param name="confirmButtonText">The text label for the confirm button. If null, a default value is used.</param>
        /// <param name="cancelButtonText">The text label for the cancel button. If null, a default value is used.</param>
        /// <returns>A task that represents the asynchronous operation. The task result is <see langword="true"/> if the user
        /// clicks OK; otherwise, <see langword="false"/>.</returns>
        public static async Task<bool> ShowConfirmationMessageAsync(Window parentWindow, string title, string message, ChildWindowIcon icon = ChildWindowIcon.Info, string confirmButtonText = null, string cancelButtonText = null)
        {
            confirmButtonText ??= Strings.OK;
            cancelButtonText ??= Strings.Cancel;

            var result = false;

            DialogOpening?.Invoke(null, EventArgs.Empty);

            var childWindow = new MessageConfirmationChildWindow();

            var childWindowViewModel = new MessageConfirmationViewModel(_ =>
            {
                childWindow.IsOpen = false;
                ConfigurationManager.Current.IsChildWindowOpen = false;

                result = true;
            },
            _ =>
            {
                childWindow.IsOpen = false;
                ConfigurationManager.Current.IsChildWindowOpen = false;
            },
            message, icon, confirmButtonText, cancelButtonText);

            childWindow.Title = title;
            childWindow.DataContext = childWindowViewModel;

            ConfigurationManager.Current.IsChildWindowOpen = true;

            await parentWindow.ShowChildWindowAsync(childWindow);

            return result;
        }

        /// <summary>
        /// Gets whether a dialog is open in a window of the application (also a dragged-out tab window), or the main
        /// window doesn't exist yet - commands that would open another dialog, or run (e.g. refresh) behind it, can't be
        /// executed.
        /// </summary>
        /// <remarks>
        /// Asks the windows instead of <see cref="ConfigurationInfo.IsChildWindowOpen"/>: that flag is only reset by the
        /// buttons of the dialog, not e.g. when the window is closed with the dialog.
        /// </remarks>
        /// <returns>True if a dialog is open or there is no main window.</returns>
        public static bool IsAnyDialogOpen()
        {
            return Application.Current.MainWindow is not MetroWindow ||
                   Application.Current.Windows.OfType<MetroWindow>().Any(x => x.IsAnyDialogOpen);
        }

        /// <summary>
        /// Gets the window a dialog is shown in: the active one (e.g. a dragged-out tab window), or the main window if no
        /// window of the application is active (e.g. the user switched to another application).
        /// </summary>
        public static Window GetActiveWindow()
        {
            return Application.Current.Windows.OfType<Window>().FirstOrDefault(x => x.IsActive) ??
                   Application.Current.MainWindow;
        }

        /// <summary>
        /// Formats the given items as a bulleted list (one item per line, prefixed with "- ") to show them
        /// in a dialog message, e.g. the entries that will be deleted. Only the first <paramref name="maxItems"/>
        /// items are listed, the remaining items are summarized as "(+X more)".
        /// </summary>
        /// <param name="items">The items to list.</param>
        /// <param name="maxItems">The maximum number of items to list.</param>
        /// <returns>The formatted list.</returns>
        public static string FormatItemList(IEnumerable<string> items, int maxItems = 10)
        {
            var itemList = items.ToList();
            var lines = itemList.Take(maxItems).Select(item => $"- {item}").ToList();

            if (itemList.Count > maxItems)
                lines.Add(string.Format(Strings.PlusXMore, itemList.Count - maxItems));

            return string.Join(Environment.NewLine, lines);
        }
    }
}
