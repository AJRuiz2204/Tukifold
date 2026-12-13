using Tukifold.Core.Ipc;
using Tukifold.Shell.Windowing;

namespace Tukifold.App;

internal static class Program
{
    /// <remarks>
    /// Session-local: each signed-in user gets their own resident process, matching the CurrentUserOnly pipe (R14).
    /// </remarks>
    private const string SingleInstanceMutexName = @"Local\Tukifold.App";

    /// <summary>Set by a second instance started without <see cref="LaunchArguments.BackgroundSwitch"/>: the resident one shows Settings.</summary>
    internal const string ShowSettingsEventName = @"Local\Tukifold.App.ShowSettings";

    /// <remarks>
    /// Another instance already serves the pipe; the launcher connects to it on its own. A user who opened
    /// Tukifold from Start expects a window, so ask that instance for Settings instead of doing nothing.
    /// </remarks>
    [STAThread]
    private static int Main(string[] args)
    {
        using Mutex mutex = new(initiallyOwned: true, SingleInstanceMutexName, out bool createdNew);
        bool background = args.Contains(LaunchArguments.BackgroundSwitch, StringComparer.OrdinalIgnoreCase);
        if (!createdNew)
        {
            if (!background)
            {
                AskResidentForSettings();
            }

            return 0;
        }

        try
        {
            App app = new(background, args);
            app.InitializeComponent();
            return app.Run();
        }
        finally
        {
            mutex.ReleaseMutex();
        }
    }

    /// <remarks>
    /// This process got the foreground from the user's click; hand it on so Settings can come to the front (R4).
    /// </remarks>
    private static void AskResidentForSettings()
    {
        if (!EventWaitHandle.TryOpenExisting(ShowSettingsEventName, out EventWaitHandle? signal))
        {
            return;
        }

        using (signal)
        {
            _ = Foreground.AllowAny();
            signal.Set();
        }
    }
}
