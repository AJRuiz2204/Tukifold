namespace Tukifold.Core.Settings;

/// <summary>State of "start with Windows" (RF-13), mirroring <c>Windows.ApplicationModel.StartupTaskState</c>.</summary>
public enum StartupStatus
{
    /// <summary>Not running from the MSIX package (development): there is no startup task to read or change.</summary>
    NotPackaged,

    /// <summary>Packaged, but the task could not be read (missing from the manifest, or the call failed).</summary>
    Unavailable,

    Disabled,
    Enabled,

    /// <summary>Turned off in Windows Settings → Apps → Startup; only the user can turn it back on there.</summary>
    DisabledByUser,

    /// <summary>Turned off by an administrator policy.</summary>
    DisabledByPolicy,

    /// <summary>Turned on by an administrator policy.</summary>
    EnabledByPolicy,
}

/// <summary>How the "Iniciar con Windows" switch looks for a <see cref="StartupStatus"/>.</summary>
/// <param name="IsOn">Whether the switch shows as on.</param>
/// <param name="CanChange">Whether the user can flip it from Tukifold.</param>
public readonly record struct StartupOption(bool IsOn, bool CanChange)
{
    public static StartupOption For(StartupStatus status) => status switch
    {
        StartupStatus.Enabled => new(IsOn: true, CanChange: true),
        StartupStatus.Disabled => new(IsOn: false, CanChange: true),
        StartupStatus.EnabledByPolicy => new(IsOn: true, CanChange: false),
        _ => new(IsOn: false, CanChange: false),
    };
}
