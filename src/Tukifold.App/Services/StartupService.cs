using System.Runtime.InteropServices;
using Tukifold.Core.Packaging;
using Tukifold.Core.Settings;
using Tukifold.Shell.Packaging;
using Serilog;
using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;

namespace Tukifold.App.Services;

/// <summary>
/// "Iniciar con Windows" (RF-13) through the package's <c>StartupTask</c>, which the user can also turn off in Windows
/// Settings → Apps → Startup. Without package identity (development) there is no task, and Tukifold does not fall back
/// to the registry's Run key: the packaged app must have one switch, the one Windows shows.
/// </summary>
internal static class StartupService
{
    /// <summary>
    /// Must match <c>desktop:StartupTask TaskId</c> in Package.appxmanifest; the value lives in Core so that
    /// PackageManifestTests can check it against the manifest.
    /// </summary>
    public const string TaskId = PackageManifestNames.StartupTaskId;

    private static readonly ILogger Logger = Log.ForContext(typeof(StartupService));

    /// <remarks>
    /// Right after a package update the first process can get "Couldn't find a StartupTask… with the input taskId" even
    /// though the manifest has it (#17), so a failed read is retried once after <see cref="UpdateRetryDelay"/>.
    /// shortcut: one retry with a fixed delay, cause not confirmed; replace if Windows documents the update race.
    /// </remarks>
    public static async Task<StartupStatus> GetStatusAsync()
    {
        if (!PackageIdentity.HasIdentity())
        {
            return StartupStatus.NotPackaged;
        }

        StartupStatus? status = await TryGetStatusAsync(logFailure: false);
        if (status is not null)
        {
            return status.Value;
        }

        await Task.Delay(UpdateRetryDelay);
        return await TryGetStatusAsync(logFailure: true) ?? StartupStatus.Unavailable;
    }

    private static readonly TimeSpan UpdateRetryDelay = TimeSpan.FromSeconds(2);

    private static async Task<StartupStatus?> TryGetStatusAsync(bool logFailure)
    {
        try
        {
            StartupTask task = await StartupTask.GetAsync(TaskId);
            return Map(task.State);
        }
        catch (Exception ex) when (ex is COMException or ArgumentException or InvalidOperationException or UnauthorizedAccessException)
        {
            if (logFailure)
            {
                Logger.Warning(ex, "Could not read startup task {TaskId}", TaskId);
            }

            return null;
        }
    }

    /// <summary>Turns the task on or off and returns the state Windows ended up in (the user or a policy may refuse).</summary>
    /// <remarks>
    /// For a full-trust app this shows no prompt; it only fails to enable when the user or a policy
    /// disabled the task, which the returned state reports.
    /// </remarks>
    public static async Task<StartupStatus> SetEnabledAsync(bool enabled)
    {
        if (!PackageIdentity.HasIdentity())
        {
            return StartupStatus.NotPackaged;
        }

        try
        {
            StartupTask task = await StartupTask.GetAsync(TaskId);
            if (enabled)
            {
                StartupTaskState state = await task.RequestEnableAsync();
                Logger.Information("Startup task {TaskId} enable requested: {State}", TaskId, state);
                return Map(state);
            }

            task.Disable();
            Logger.Information("Startup task {TaskId} disabled", TaskId);
            return Map(task.State);
        }
        catch (Exception ex) when (ex is COMException or ArgumentException or InvalidOperationException or UnauthorizedAccessException)
        {
            Logger.Warning(ex, "Could not change startup task {TaskId}", TaskId);
            return StartupStatus.Unavailable;
        }
    }

    /// <summary>
    /// Whether Windows started this process through the startup task at sign-in. A <c>desktop:StartupTask</c> cannot
    /// pass <c>--background</c>, so this is how App tells sign-in (stay in the tray) from the user opening it from
    /// Start (show Settings). Always <see langword="false"/> without package identity.
    /// </summary>
    /// <remarks>Unknown: staying in the tray is the quiet choice for a process that may have started at sign-in.</remarks>
    public static bool WasLaunchedAtSignIn()
    {
        if (!PackageIdentity.HasIdentity())
        {
            return false;
        }

        try
        {
            return AppInstance.GetActivatedEventArgs()?.Kind == ActivationKind.StartupTask;
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or UnauthorizedAccessException)
        {
            Logger.Warning(ex, "Could not read how the app was activated");
            return true;
        }
    }

    private static StartupStatus Map(StartupTaskState state) => state switch
    {
        StartupTaskState.Enabled => StartupStatus.Enabled,
        StartupTaskState.Disabled => StartupStatus.Disabled,
        StartupTaskState.DisabledByUser => StartupStatus.DisabledByUser,
        StartupTaskState.DisabledByPolicy => StartupStatus.DisabledByPolicy,
        StartupTaskState.EnabledByPolicy => StartupStatus.EnabledByPolicy,
        _ => StartupStatus.Unavailable,
    };
}
