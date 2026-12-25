using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Dragablz;
using log4net;
using NETworkManager.Appearance;
using NETworkManager.Localization;
using NETworkManager.Localization.Resources;
using NETworkManager.Profiles;
using NETworkManager.Settings;
using NETworkManager.Utilities;

namespace NETworkManager;

/*
 * Class: App
 * 1) Get command line args
 * 2) Detect current configuration
 * 3) Get assembly info 
 * 4) Load system-wide policies
 * 5) Load local settings
 * 6) Load settings
 * 7) Load localization / language
 *
 * Class: MainWindow
 * 8) Load appearance
 * 9) Load profiles
 */

public partial class App
{
    // Single instance identifier
    private const string Guid = "6A3F34B2-161F-4F70-A8BC-A19C40F79CFB";
    private static readonly ILog Log = LogManager.GetLogger(typeof(App));
    private DispatcherTimer _dispatcherTimer;
    private Mutex _mutex;

    // The settings are loaded, upgraded and the main window is opened. Before (e.g. while a message is shown), as second
    // instance or with the help window nothing is saved, otherwise the settings of the user can be overwritten.
    private bool _isStartupCompleted;

    public App()
    {
        ShutdownMode = ShutdownMode.OnMainWindowClose;
    }

    private void Application_Startup(object sender, StartupEventArgs e)
    {
        // Tabs (Dragablz) slide to their new location while a tab is dragged - only with animations enabled
        StackOrganiser.AnimationsEnabled = () => AppearanceManager.AnimationsEnabled;

        var startLog = $@"
  _   _ _____ _____                    _    __  __                                   
 | \ | | ____|_   _|_      _____  _ __| | _|  \/  | __ _ _ __   __ _  __ _  ___ _ __ 
 |  \| |  _|   | | \ \ /\ / / _ \| '__| |/ / |\/| |/ _` | '_ \ / _` |/ _` |/ _ \ '__|
 | |\  | |___  | |  \ V  V / (_) | |  |   <| |  | | (_| | | | | (_| | (_| |  __/ |   
 |_| \_|_____| |_|   \_/\_/ \___/|_|  |_|\_\_|  |_|\__,_|_| |_|\__,_|\__, |\___|_|   
                                                                     |___/        
            
                                               by BornToBeRoot
                                               GitHub.com/BornToBeRoot/NETworkManager

                                               Version: {AssemblyManager.Current.Version}
";
        Log.Info(startLog);

        // Catch unhandled exception globally
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            Log.Fatal("Unhandled exception occured!");

            Log.Fatal($"Exception raised by: {args.ExceptionObject}");
        };

        // Wait until the previous instance has been closed (restart from ui)
        if (CommandLineManager.Current.RestartPid != -1)
        {
            Log.Info(
                $"Waiting for another NETworkManager process with Pid {CommandLineManager.Current.RestartPid} to exit...");

            var processList = Process.GetProcesses();
            var process = processList.FirstOrDefault(x => x.Id == CommandLineManager.Current.RestartPid);
            process?.WaitForExit();

            Log.Info($"NETworkManager process with Pid {CommandLineManager.Current.RestartPid} has been exited.");
        }

        // Load system-wide policies
        PolicyManager.Load();

        // Load (or initialize) local settings
        LocalSettingsManager.Load();

        // Load (or initialize) settings. With --reset-settings they are reset after the single instance check: only the
        // location of the profiles is read, the file may be damaged, unreadable or from an old version.
        if (!TryAccessSettings(CommandLineManager.Current.ResetSettings
                ? SettingsManager.LoadForReset
                : SettingsManager.Load))
            return;

        // Initialize localization (before the version check, its dialog is shown in the language of the settings)
        var localizationManager = LocalizationManager.GetInstance(SettingsManager.Current.Localization_CultureCode);

        Strings.Culture = localizationManager.Culture;

        Log.Info(
            $"Application localization culture has been set to {localizationManager.Current.Code} (Settings value is \"{SettingsManager.Current.Localization_CultureCode}\").");

        // Show help window
        if (CommandLineManager.Current.Help)
        {
            // Theme and the brushes computed from it (window background, buttons, borders), otherwise loaded by the
            // main window
            AppearanceManager.Load();

            Log.Info("Set StartupUri to CommandLineWindow.xaml...");
            StartupUri = new Uri("CommandLineWindow.xaml", UriKind.Relative);

            return;
        }

        // Create mutex (to detect single instance): it already exists as long as another instance is running. It isn't
        // acquired, otherwise it is abandoned when its owner is closed and the next instance crashes.
        _mutex = new Mutex(false, "{" + Guid + "}", out var isFirstInstance);

        Log.Info($"Mutex with GUID {Guid} created for single instance detection (first instance: {isFirstInstance}).");

        // If another instance is running, bring it to the foreground
        if (!isFirstInstance && !SettingsManager.Current.Window_MultipleInstances)
        {
            // Bring the already running application into the foreground
            Log.Info(
                "Another NETworkManager process is already running. Trying to bring the window to the foreground...");
            SingleInstance.PostMessage(SingleInstance.HWND_BROADCAST, SingleInstance.WM_SHOWME, IntPtr.Zero,
                IntPtr.Zero);

            // Close the application                
            Shutdown();

            return;
        }

        // Settings older than the last required release can't be upgraded: reset them or close the application. Like the
        // upgrade only in the instance that keeps running, otherwise the running instance writes its settings back.
        if (!SettingsManager.IsUpgradeable(SettingsManager.Current.Version))
        {
            Log.Warn($"Settings version \"{SettingsManager.Current.Version}\" is older than {SettingsManager.MinimumVersion} and can't be upgraded.");

            if (MessageBox.Show(
                    string.Format(Strings.SettingsCannotBeUpgradedMessage, SettingsManager.Current.Version,
                        SettingsManager.MinimumVersion), Strings.SettingsCannotBeUpgraded, MessageBoxButton.YesNo,
                    MessageBoxImage.Warning) != MessageBoxResult.Yes)
            {
                Shutdown();

                return;
            }

            if (!TryAccessSettings(SettingsManager.Reset))
                return;
        }

        // Upgrade settings if necessary
        var settingsVersion = Version.Parse(SettingsManager.Current.Version);

        if (settingsVersion < AssemblyManager.Current.Version)
        {
            if (!TryAccessSettings(() => SettingsManager.Upgrade(settingsVersion, AssemblyManager.Current.Version)))
                return;
        }
        else
        {
            Log.Info($"Application settings are already on version {AssemblyManager.Current.Version}.");
        }

        // Reset settings (only in the instance that keeps running, otherwise the running instance writes its settings
        // back; the location of the profiles is kept)
        if (CommandLineManager.Current.ResetSettings && !TryAccessSettings(SettingsManager.Reset))
            return;


        // Setup background job
        if (SettingsManager.Current.General_BackgroundJobInterval != 0)
        {
            Log.Info(
                $"Setup background job with interval {SettingsManager.Current.General_BackgroundJobInterval} minute(s)...");

            _dispatcherTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMinutes(SettingsManager.Current.General_BackgroundJobInterval)
            };
            _dispatcherTimer.Tick += DispatcherTimer_Tick;
            _dispatcherTimer.Start();
        }
        else
        {
            Log.Info("Background job is disabled.");
        }

        // Show splash screen
        if (SettingsManager.Current.SplashScreen_Enabled)
        {
            Log.Info("Show SplashScreen while application is loading...");
            new SplashScreen(@"SplashScreen.png").Show(true, true);
        }

        // Show main window
        Log.Info("Set StartupUri to MainWindow.xaml...");
        _isStartupCompleted = true;
        StartupUri = new Uri("MainWindow.xaml", UriKind.Relative);
    }

    /// <summary>
    /// Handles the tick event of the dispatcher timer to trigger a background job and save data.
    /// </summary>
    /// <param name="sender">The source of the event, typically the dispatcher timer instance.</param>
    /// <param name="e">The event data associated with the timer tick.</param>
    private void DispatcherTimer_Tick(object sender, EventArgs e)
    {
        Log.Info("Run background job...");

        Save();
    }

    /// <summary>
    /// Handles the session ending event (log off, shutdown or a setup that closes the application to update it) by
    /// saving the settings and profiles.
    /// </summary>
    /// <remarks>The session ending is not canceled: a setup would treat it as a refusal to close and require a restart
    /// of Windows. WPF shuts down the application afterwards, but Windows may end the process before
    /// <see cref="Application_Exit" /> is called, so everything is saved here.</remarks>
    /// <param name="e">The event data for the session ending event.</param>
    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        base.OnSessionEnding(e);

        if (_isStartupCompleted)
            Save();
    }

    /// <summary>
    /// Handles the application exit event to perform cleanup operations such as stopping background tasks and saving
    /// settings.
    /// </summary>
    /// <remarks>This method is intended to be called when the application is shutting down. It ensures that
    /// any running background jobs are stopped and application settings are saved, unless the application is closed due
    /// to a single instance or help command scenario.</remarks>
    /// <param name="sender">The source of the event, typically the application instance.</param>
    /// <param name="e">The event data associated with the application exit event.</param>
    private void Application_Exit(object sender, ExitEventArgs e)
    {
        Log.Info("Exiting NETworkManager...");

        // Save settings, when the application is normally closed (not as second instance, after the help or when the
        // startup was not completed, e.g. the settings can't be loaded / upgraded)
        if (!_isStartupCompleted)
            return;

        Log.Info("Stop background job, if it exists...");

        _dispatcherTimer?.Stop();

        Save();

        Log.Info("Bye!");
    }

    /// <summary>
    /// Saves application settings and profile data if changes have been detected.
    /// </summary>
    /// <remarks>This method saves settings only if they have been modified. Profile data is saved if a
    /// profile file is loaded, its data is available, and changes have been made. If no profile file is loaded or the
    /// file is encrypted and not unlocked, profile data will not be saved and a warning is logged. A file that can't be
    /// saved (e.g. the folder on a network share is not available) is logged and doesn't prevent saving the others.</remarks>
    private void Save()
    {
        // Save local settings if they have changed (not if the file couldn't be read, it contains the custom location of
        // the settings)
        if (LocalSettingsManager.Current.SettingsChanged && !LocalSettingsManager.IsReadOnly)
            TrySave("local settings", LocalSettingsManager.Save);

        // Save settings if they have changed
        if (SettingsManager.Current.SettingsChanged)
            TrySave("application settings", SettingsManager.Save);

        // Save profiles if they have changed
        if (ProfileManager.LoadedProfileFile != null && ProfileManager.LoadedProfileFileData != null)
        {
            if (ProfileManager.LoadedProfileFileData.ProfilesChanged)
                TrySave($"current profile file \"{ProfileManager.LoadedProfileFile.Name}\"", ProfileManager.Save);
        }
        else
        {
            Log.Warn("Cannot save profiles because no profile file is loaded or the profile file is encrypted and not yet unlocked.");
        }
    }

    /// <summary>
    ///     Loads, resets or upgrades the settings at startup. If the file can't be read or written (e.g. locked by
    ///     another program, no access to the folder), a message is shown and the application is closed without changing
    ///     the settings.
    /// </summary>
    /// <param name="action">Method that loads, resets or upgrades the settings.</param>
    /// <returns><c>false</c> if it failed and the application is closed.</returns>
    private bool TryAccessSettings(Action action)
    {
        try
        {
            action();

            return true;
        }
        catch (Exception ex)
        {
            Log.Fatal("Could not load or save the settings.", ex);

            MessageBox.Show(
                string.Format(Strings.SettingsCouldNotBeLoadedOrSavedMessage, SettingsManager.GetSettingsFilePath(),
                    ex.Message), Strings.Error, MessageBoxButton.OK, MessageBoxImage.Error);

            Shutdown();

            return false;
        }
    }

    /// <summary>
    ///     Saves a file and logs an error instead of throwing (e.g. in the background job, where an exception would end
    ///     the application).
    /// </summary>
    /// <param name="name">Name of the file for the log.</param>
    /// <param name="save">Method that saves the file.</param>
    private static void TrySave(string name, Action save)
    {
        try
        {
            Log.Info($"Save {name}...");
            save();
        }
        catch (Exception ex)
        {
            Log.Error($"Could not save {name}.", ex);
        }
    }
}
