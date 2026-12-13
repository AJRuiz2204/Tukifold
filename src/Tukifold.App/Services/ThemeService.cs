using System.IO;
using System.Security;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Tukifold.Core.Models;
using Tukifold.Core.Theming;
using Microsoft.Win32;
using Serilog;

namespace Tukifold.App.Services;

/// <summary>The theme Tukifold draws with right now (RF-12).</summary>
/// <param name="Dark">Dark surfaces, from <c>settings.theme</c> or, for "system", from Windows' app mode.</param>
/// <param name="HighContrast">A Windows contrast theme is on: system colors replace Tukifold's palette.</param>
/// <param name="Accent">The Windows accent color.</param>
internal sealed record ThemeSnapshot(bool Dark, bool HighContrast, Rgba Accent)
{
    public AccentPalette Palette { get; } = AccentPalette.For(Accent, Dark);

    public static Color ToColor(Rgba color) => Color.FromArgb(color.A, color.R, color.G, color.B);
}

/// <summary>
/// Follows the Windows theme live: light/dark app mode, accent color and contrast themes (RF-12). Listens to
/// <see cref="SystemEvents.UserPreferenceChanged"/>, which Windows raises from <c>WM_SETTINGCHANGE</c>
/// ("ImmersiveColorSet") and <c>WM_SYSCOLORCHANGE</c>; nothing is polled (RNF-03), and the panel reads the cached
/// <see cref="Current"/> on open instead of the registry (RNF-01).
/// </summary>
internal sealed class ThemeService : IDisposable
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string AppsUseLightThemeValue = "AppsUseLightTheme";
    private const string DwmKey = @"Software\Microsoft\Windows\DWM";
    private const string AccentColorValue = "AccentColor";

    private static readonly ILogger Logger = Log.ForContext<ThemeService>();

    private readonly Dispatcher _dispatcher;
    private ThemePreference _preference = ThemePreference.System;
    private bool _systemDark;
    private Rgba _accent;
    private bool _refreshQueued;

    /// <remarks>
    /// Subscribed from the UI thread (STA): SystemEvents then shares this thread's message loop instead of starting
    /// a thread of its own, and raises the event here.
    /// </remarks>
    public ThemeService(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        ReadSystem();
        Current = Compose();

        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    /// <summary>Raised on the UI thread after <see cref="Current"/> changed.</summary>
    public event EventHandler? Changed;

    public ThemeSnapshot Current { get; private set; }

    /// <summary><c>settings.theme</c>; the App sets it whenever <c>folders.json</c> is loaded or changed.</summary>
    public ThemePreference Preference
    {
        get => _preference;
        set
        {
            if (_preference == value)
            {
                return;
            }

            _preference = value;
            Publish();
        }
    }

    public void Dispose() => SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;

    /// <remarks>
    /// <para>Light/dark and accent arrive as General ("ImmersiveColorSet"), contrast themes as Accessibility/Color.</para>
    /// <para>Windows sends a burst of these for one theme change; one refresh after the burst is enough. Background
    /// priority also lets WPF's own WM_SETTINGCHANGE handling update SystemParameters first.</para>
    /// </remarks>
    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is not (UserPreferenceCategory.General or UserPreferenceCategory.Color
            or UserPreferenceCategory.Accessibility or UserPreferenceCategory.VisualStyle))
        {
            return;
        }

        if (_refreshQueued)
        {
            return;
        }

        _refreshQueued = true;
        _dispatcher.BeginInvoke(
            () =>
            {
                _refreshQueued = false;
                ReadSystem();
                Publish();
            },
            DispatcherPriority.Background);
    }

    private void Publish()
    {
        ThemeSnapshot next = Compose();
        if (next == Current)
        {
            return;
        }

        Current = next;
        Logger.Information("Theme is now {Theme} (high contrast {HighContrast}, accent #{R:X2}{G:X2}{B:X2})", next.Dark ? "dark" : "light", next.HighContrast, next.Accent.R, next.Accent.G, next.Accent.B);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private ThemeSnapshot Compose() => new(
        _preference switch
        {
            ThemePreference.Dark => true,
            ThemePreference.Light => false,
            _ => _systemDark,
        },
        SystemParameters.HighContrast,
        _accent);

    private void ReadSystem()
    {
        _systemDark = ReadDword(PersonalizeKey, AppsUseLightThemeValue) is 0;
        _accent = ReadDword(DwmKey, AccentColorValue) is { } abgr
            ? Rgba.FromAbgr(unchecked((uint)abgr))
            : FromGlassColor(SystemParameters.WindowGlassColor);
    }

    /// <remarks>
    /// DWM's colorization color is the accent with its own alpha; only a fallback for a missing AccentColor value.
    /// </remarks>
    private static Rgba FromGlassColor(Color color) => Rgba.Opaque(color.R, color.G, color.B);

    /// <remarks>A missing value means Windows' default: light app mode, and the glass color as accent.</remarks>
    private static int? ReadDword(string keyPath, string valueName)
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(keyPath);

            return key?.GetValue(valueName) as int?;
        }
        catch (Exception ex) when (ex is SecurityException or IOException or UnauthorizedAccessException)
        {
            Logger.Warning(ex, "Could not read {Key}\\{Value}", keyPath, valueName);
            return null;
        }
    }
}
