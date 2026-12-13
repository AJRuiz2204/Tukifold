using System.Diagnostics;
using Tukifold.Core.Ipc;
using Windows.Win32;

namespace Tukifold.Launcher;

internal sealed class WindowsLaunchEnvironment : ILaunchEnvironment
{
    private const string AppExecutable = "App.exe";

    /// <remarks>Best effort: if Windows refuses, the panel still opens, only without keyboard focus (R4).</remarks>
    public void AllowSetForeground(int processId)
    {
        _ = PInvoke.AllowSetForegroundWindow((uint)processId);
    }

    /// <remarks>
    /// Through the execution alias the process still runs from the package folder, so App.exe sits next to us.
    /// </remarks>
    public bool TryStartServer()
    {
        string appPath = Path.Combine(AppContext.BaseDirectory, AppExecutable);
        if (!File.Exists(appPath))
        {
            return false;
        }

        ProcessStartInfo startInfo = new(appPath) { UseShellExecute = false };
        startInfo.ArgumentList.Add(LaunchArguments.BackgroundSwitch);
        using Process? process = Process.Start(startInfo);
        return process is not null;
    }
}
