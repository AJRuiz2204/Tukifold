using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using Tukifold.App.Services;
using Tukifold.Shell.Windowing;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;
using Wpf.Ui.Markup;

namespace Tukifold.App.Settings;

/// <summary>
/// Settings window with WPF-UI and Mica (F4). WPF-UI's dictionaries live in this window's resources rather than the
/// application's: its implicit styles would otherwise restyle the panel and the name dialog, and the resident process
/// would keep them loaded while no Settings window is open (RNF-02). The theme follows <see cref="ThemeService"/>
/// live, including Tukifold's own light/dark setting (RF-12).
/// </summary>
public partial class SettingsWindow : FluentWindow
{
    /// <summary>The accent resources WPF-UI derives from the accent color (its ApplicationAccentColorManager writes them to UiApplication).</summary>
    private static readonly string[] AccentKeys =
    [
        "SystemAccentColor", "SystemAccentColorPrimary", "SystemAccentColorSecondary", "SystemAccentColorTertiary",
        "SystemAccentBrush", "SystemFillColorAttentionBrush", "AccentTextFillColorPrimaryBrush",
        "AccentTextFillColorSecondaryBrush", "AccentTextFillColorTertiaryBrush", "AccentFillColorSelectedTextBackgroundBrush",
        "AccentFillColorDefault", "AccentFillColorDefaultBrush", "AccentFillColorSecondary", "AccentFillColorSecondaryBrush",
        "AccentFillColorTertiary", "AccentFillColorTertiaryBrush", "TextOnAccentFillColorPrimary", "TextOnAccentFillColorSecondary",
        "TextOnAccentFillColorDisabled", "TextOnAccentFillColorSelectedText", "AccentTextFillColorDisabled",
    ];

    private readonly ThemeService _theme;
    private ResourceDictionary _themeDictionary;
    private bool _dark;

    /// <remarks>
    /// <para>Before InitializeComponent, so the XAML's StaticResource lookups find WPF-UI's resources on this window.</para>
    /// <para>FluentWindow looks its style up as a resource; set it from this window's dictionaries explicitly, since an
    /// element's own resources are not searched for the element's implicit style.</para>
    /// </remarks>
    internal SettingsWindow(SettingsViewModel viewModel, ThemeService theme)
    {
        _theme = theme;
        _dark = theme.Current.Dark;

        _themeDictionary = CreateThemeDictionary(_dark);
        Resources.MergedDictionaries.Add(_themeDictionary);
        Resources.MergedDictionaries.Add(new ControlsDictionary());
        Resources["BooleanToVisibilityConverter"] = new BooleanToVisibilityConverter();
        ApplyAccent(theme.Current);

        if (TryFindResource(typeof(FluentWindow)) is Style style)
        {
            Style = style;
        }

        InitializeComponent();

        viewModel.Owner = this;
        DataContext = viewModel;
        theme.Changed += OnThemeChanged;
    }

    /// <summary>Called by the App whenever the folders or settings changed, from here or from anywhere else.</summary>
    internal void SyncFromService() => (DataContext as SettingsViewModel)?.Sync();

    /// <remarks>
    /// FluentWindow applies Mica here with WPF-UI's global theme; the frame must follow Tukifold's own setting.
    /// </remarks>
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Backdrop.SetDarkMode(new WindowInteropHelper(this).Handle, _dark);
    }

    protected override void OnClosed(EventArgs e)
    {
        _theme.Changed -= OnThemeChanged;
        base.OnClosed(e);
    }

    private static ResourceDictionary CreateThemeDictionary(bool dark) =>
        new ThemesDictionary { Theme = dark ? ApplicationTheme.Dark : ApplicationTheme.Light };

    /// <remarks>Swapped, not edited: replacing the merged dictionary makes every DynamicResource re-resolve.</remarks>
    private void OnThemeChanged(object? sender, EventArgs e)
    {
        ThemeSnapshot current = _theme.Current;
        if (current.Dark != _dark)
        {
            _dark = current.Dark;

            int index = Resources.MergedDictionaries.IndexOf(_themeDictionary);
            ResourceDictionary replacement = CreateThemeDictionary(_dark);
            Resources.MergedDictionaries[index < 0 ? 0 : index] = replacement;
            _themeDictionary = replacement;

            nint hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != 0)
            {
                Backdrop.SetDarkMode(hwnd, _dark);
            }
        }

        ApplyAccent(current);
    }

    /// <remarks>
    /// <para>shortcut: in a Windows contrast theme the window keeps WPF-UI's light or dark palette (only the panel switches
    /// to system colors); WPF-UI's own high-contrast dictionaries can be wired in if users of contrast themes ask.
    /// systemAccentColor: true takes the lighter/darker shades from Windows itself (UISettings) when it can.</para>
    /// <para>WPF-UI keeps its own dictionary, separate from Application.Current.Resources.</para>
    /// </remarks>
    private void ApplyAccent(ThemeSnapshot theme)
    {
        ApplicationAccentColorManager.Apply(
            ThemeSnapshot.ToColor(theme.Accent),
            theme.Dark ? ApplicationTheme.Dark : ApplicationTheme.Light,
            systemGlassColor: false,
            systemAccentColor: true);
        ResourceDictionary application = Wpf.Ui.UiApplication.Current.Resources;
        foreach (string key in AccentKeys)
        {
            if (application.Contains(key))
            {
                Resources[key] = application[key];
            }
        }
    }
}
