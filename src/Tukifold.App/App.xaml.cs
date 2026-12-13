using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;
using Tukifold.App.Dialogs;
using Tukifold.App.Icons;
using Tukifold.App.Ipc;
using Tukifold.App.Services;
using Tukifold.App.Settings;
using Tukifold.App.Tray;
using Tukifold.Core.Ipc;
using Tukifold.Core.Persistence;
using Serilog;

namespace Tukifold.App;

/// <summary>
/// Resident process: tray icon, IPC server and folder panels. Stays alive with no windows open
/// (<c>ShutdownMode=OnExplicitShutdown</c>) so a double click only pays for showing the panel (RNF-01, ADR 0004).
/// </summary>
public partial class App : Application
{
    private static readonly TimeSpan ListenerStopTimeout = TimeSpan.FromSeconds(2);

    private readonly bool _background;
    private readonly IReadOnlyList<string> _args;
    private readonly CancellationTokenSource _shutdown = new();
    private FolderService? _folders;
    private ThemeService? _theme;
    private FolderCommands? _commands;
    private SettingsWindow? _settings;
    private EventWaitHandle? _showSettingsSignal;
    private RegisteredWaitHandle? _showSettingsWait;
    private TrayIconHost? _tray;
    private Task? _listener;

    internal App(bool background, IReadOnlyList<string> args)
    {
        _background = background;
        _args = args;
    }

    /// <remarks>
    /// <para>GPU rendering loads Direct3D and the graphics driver into the resident process (~50 MB that never comes back,
    /// RNF-02) and re-initializes it on every panel; the panel is small and its Acrylic is drawn by DWM, not WPF.</para>
    /// <para>Without the pipe or the tray icon the process would linger invisible and useless; exit so the launcher
    /// can start a fresh one on the next double click (R13).</para>
    /// </remarks>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;

        AppPaths paths = AppPaths.Resolve();
        ConfigureLogging(paths.LogsDirectory);
        HookUnhandledExceptions();

        Log.Information(
            "Tukifold {Version} starting, pid {ProcessId}, background {Background}, args {Args}",
            AppVersion.Current,
            Environment.ProcessId,
            _background,
            _args);

        try
        {
            StartServices(paths);
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Startup failed");
            Shutdown(1);
        }
    }

    /// <remarks>Already logged by the continuation in StartServices.</remarks>
    protected override void OnExit(ExitEventArgs e)
    {
        _shutdown.Cancel();
        try
        {
            _listener?.Wait(ListenerStopTimeout);
        }
        catch (AggregateException)
        {
        }

        _showSettingsWait?.Unregister(null);
        _showSettingsSignal?.Dispose();
        _folders?.Dispose();
        _tray?.Dispose();
        _theme?.Dispose();
        _shutdown.Dispose();

        Log.Information("Tukifold exiting with code {ExitCode}", e.ApplicationExitCode);
        Log.CloseAndFlush();
        base.OnExit(e);
    }

    /// <remarks>
    /// <para>Same reasoning as a failed startup: a resident process without its pipe only blocks the next one.</para>
    /// <para>After the tray and the pipe are up: fixing renamed shortcuts and missing icons must not delay either (R12, R8).</para>
    /// <para>Started by the user (Start menu, or the app's tile in the Store) rather than by the launcher or at sign-in:
    /// they expect a window, not only a tray icon. The launcher passes --background; the startup task cannot pass
    /// arguments, so its activation kind is checked instead.</para>
    /// </remarks>
    private void StartServices(AppPaths paths)
    {
        _theme = new ThemeService(Dispatcher);
        _folders = new FolderService(new FolderStore(paths.FoldersFile), new IconComposer(paths.IconsDirectory), _theme, Dispatcher);
        _folders.Reload();
        _theme.Preference = _folders.Document.Settings.Theme;
        _commands = new FolderCommands(_folders);

        IpcServer server = new(_folders, Dispatcher);
        _listener = Task.Run(() => IpcListener.RunAsync(IpcProtocol.PipeName, Environment.ProcessId, server.HandleAsync, _shutdown.Token));
        _ = _listener.ContinueWith(
            task =>
            {
                Log.Fatal(task.Exception, "IPC listener stopped; exiting so the launcher can start a new instance");
                Dispatcher.InvokeAsync(() => Shutdown(2));
            },
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted,
            TaskScheduler.Default);

        FolderCommands commands = _commands;
        _tray = new TrayIconHost(
            onSettings: OpenSettings,
            onNewFolder: () => commands.CreateFolder(_settings),
            onRename: id => commands.RenameFolder(id, _settings),
            onDelete: id => commands.DeleteFolder(id, _settings),
            onRestoreDesktop: () => commands.RestoreDesktop(_settings),
            onReload: ReloadFromTray,
            onExit: Shutdown);
        _tray.SetFolders(_folders.Folders);
        _folders.FoldersChanged += OnFoldersChanged;
        _folders.NoticeRaised += (_, message) => _tray?.ShowNotice(message);

        Dispatcher.InvokeAsync(ReconcileAsync, DispatcherPriority.ApplicationIdle);

        ListenForShowSettings();
        if (!_background && !StartupService.WasLaunchedAtSignIn())
        {
            Dispatcher.InvokeAsync(OpenSettings, DispatcherPriority.ApplicationIdle);
        }
    }

    /// <summary>
    /// A second instance started from Start signals this event (Program.AskResidentForSettings). The wait is a kernel
    /// wait on the thread pool's wait thread: no polling and no CPU at rest (RNF-03).
    /// </summary>
    /// <remarks>Only costs the "open from Start while running" shortcut; the tray still opens Settings.</remarks>
    private void ListenForShowSettings()
    {
        try
        {
            _showSettingsSignal = new EventWaitHandle(false, EventResetMode.AutoReset, Program.ShowSettingsEventName);
            _showSettingsWait = ThreadPool.RegisterWaitForSingleObject(
                _showSettingsSignal,
                (_, _) => Dispatcher.InvokeAsync(OpenSettings),
                state: null,
                Timeout.Infinite,
                executeOnlyOnce: false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or WaitHandleCannotBeOpenedException)
        {
            Log.Warning(ex, "Could not create the show-settings signal");
        }
    }

    private void OnFoldersChanged(object? sender, EventArgs e)
    {
        if (_folders is null)
        {
            return;
        }

        _tray?.SetFolders(_folders.Folders);
        if (_theme is not null)
        {
            _theme.Preference = _folders.Document.Settings.Theme;
        }

        _settings?.SyncFromService();
    }

    /// <summary>Opens the Settings window, or brings the open one to the front (F4).</summary>
    /// <remarks>
    /// <para>Dropped on close: WPF-UI's resources go with the window instead of staying resident (RNF-02).</para>
    /// <para>A broken Settings window must not take the resident process (and every folder) down with it.</para>
    /// </remarks>
    private void OpenSettings()
    {
        if (_folders is null || _theme is null || _commands is null)
        {
            return;
        }

        if (_settings is { } open)
        {
            if (open.WindowState == WindowState.Minimized)
            {
                open.WindowState = WindowState.Normal;
            }

            open.Activate();
            return;
        }

        try
        {
            SettingsViewModel viewModel = new(_folders, _commands);
            SettingsWindow window = new(viewModel, _theme);

            window.Closed += (_, _) => _settings = null;
            _settings = window;
            window.Show();
            window.Activate();
            _ = RefreshStartupAsync(viewModel);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Opening the Settings window failed");
            _settings = null;
            MessageDialogs.ShowResult(FolderOperationResult.Failed($"No se pudo abrir Ajustes:\n{ex.Message}"));
        }
    }

    private static async Task RefreshStartupAsync(SettingsViewModel viewModel)
    {
        try
        {
            await viewModel.RefreshStartupAsync();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Reading the startup task state failed");
        }
    }

    private void ReloadFromTray()
    {
        _folders?.Reload();
        _ = ReconcileAsync();
    }

    /// <remarks>Best effort: a folder that could not be reconciled still opens (anchored to the cursor if need be).</remarks>
    private async Task ReconcileAsync()
    {
        if (_folders is null)
        {
            return;
        }

        try
        {
            await _folders.ReconcileAsync();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Reconciling folders with the desktop failed");
        }
    }

    /// <remarks>
    /// <para>Unbuffered and without flushToDiskInterval: that option starts a timer, and RNF-03 wants no periodic work at rest.</para>
    /// <para>A UI exception that repeats every layout pass once wrote 190 MB in 90 s; the first lines are the useful ones.</para>
    /// </remarks>
    private static void ConfigureLogging(string logsDirectory)
    {
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(
                Path.Combine(logsDirectory, "tukifold-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                fileSizeLimitBytes: 10 * 1024 * 1024,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {Message:lj}{NewLine}{Exception}")
            .CreateLogger();
    }

    private void HookUnhandledExceptions()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    /// <remarks>Keep the resident process alive: losing it means every later double click pays a cold start (R13).</remarks>
    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error(e.Exception, "Unhandled exception on the UI thread");
        e.Handled = true;
    }

    private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        Log.Fatal(e.ExceptionObject as Exception, "Unhandled exception, terminating: {IsTerminating}", e.IsTerminating);
        Log.CloseAndFlush();
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        Log.Error(e.Exception, "Unobserved task exception");
        e.SetObserved();
    }
}
