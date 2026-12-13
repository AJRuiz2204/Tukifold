using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Resources;
using Tukifold.Core.Models;
using H.NotifyIcon;
using H.NotifyIcon.Core;
using Serilog;

namespace Tukifold.App.Tray;

/// <summary>Tray icon and its menu. Recreated by H.NotifyIcon itself when Explorer restarts (TaskbarCreated, R5).</summary>
internal sealed class TrayIconHost : IDisposable
{
    private readonly TaskbarIcon _icon;
    private readonly MenuItem _foldersMenu;
    private readonly Action<Guid> _onRename;
    private readonly Action<Guid> _onDelete;

    /// <remarks>
    /// <para>Bold like every tray menu's default entry: double-clicking the icon does the same (F4).</para>
    /// <para>The tooltip is also the name Narrator reads for the notification area icon (RNF-08).</para>
    /// <para>Falls back to a generated letter icon if the resource cannot be read, so the tray never ends up without one.</para>
    /// <para>false: H.NotifyIcon would otherwise put the process in Efficiency Mode (EcoQoS), which slows the panel
    /// down on the next double click (RNF-01).</para>
    /// </remarks>
    public TrayIconHost(Action onSettings, Action onNewFolder, Action<Guid> onRename, Action<Guid> onDelete, Action onRestoreDesktop, Action onReload, Action onExit)
    {
        _onRename = onRename;
        _onDelete = onDelete;
        _foldersMenu = new MenuItem { Header = "_Carpetas" };

        MenuItem settings = CreateItem("_Ajustes…", onSettings);

        settings.FontWeight = FontWeights.SemiBold;

        ContextMenu menu = new();
        AutomationProperties.SetName(menu, "Menú de Tukifold");
        menu.Items.Add(settings);
        menu.Items.Add(new Separator());
        menu.Items.Add(CreateItem("_Nueva carpeta…", onNewFolder));
        menu.Items.Add(_foldersMenu);
        menu.Items.Add(new Separator());
        menu.Items.Add(CreateItem("_Recargar carpetas", onReload));
        menu.Items.Add(CreateItem("Restaurar _escritorio…", onRestoreDesktop));
        menu.Items.Add(new Separator());
        menu.Items.Add(CreateItem("_Salir", onExit));
        SetFolders([]);

        _icon = new TaskbarIcon
        {
            ToolTipText = "Tukifold: carpetas de escritorio",
            ContextMenu = menu,

        };

        if (!TrySetBrandIcon(_icon))
        {
            _icon.IconSource = new GeneratedIconSource
            {
                Text = "D",
                Foreground = Brushes.White,
                Background = new SolidColorBrush(Color.FromRgb(0x44, 0x54, 0x6A)),
            };
        }

        _icon.ForceCreate(false);
        _icon.TrayLeftMouseDoubleClick += (_, _) => onSettings();
    }

    /// <remarks>The .ico holds 16–256 px frames; asking for the small-icon size avoids scaling a 256 px frame down.</remarks>
    private static bool TrySetBrandIcon(TaskbarIcon icon)
    {
        try
        {
            StreamResourceInfo? resource = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/Tukifold.ico"));
            if (resource is null)
            {
                return false;
            }

            using Stream stream = resource.Stream;

            icon.Icon = new System.Drawing.Icon(stream, (int)SystemParameters.SmallIconWidth, (int)SystemParameters.SmallIconHeight);
            return true;
        }
        catch (Exception ex) when (ex is System.IO.IOException or ArgumentException or UriFormatException)
        {
            Log.ForContext<TrayIconHost>().Warning(ex, "Could not load the tray icon resource");
            return false;
        }
    }

    /// <summary>
    /// Rebuilds the "Carpetas" submenu. Pushed by the folder service on every change instead of rebuilt when the menu
    /// opens, so opening the menu does no work and the list is never stale.
    /// </summary>
    public void SetFolders(IReadOnlyList<Folder> folders)
    {
        _foldersMenu.Items.Clear();
        if (folders.Count == 0)
        {
            _foldersMenu.Items.Add(new MenuItem { Header = "(sin carpetas)", IsEnabled = false });
            return;
        }

        foreach (Folder folder in folders)
        {
            Guid id = folder.Id;
            MenuItem entry = new() { Header = EscapeAccessKeys(folder.Name) };
            entry.Items.Add(CreateItem("Re_nombrar…", () => _onRename(id)));
            entry.Items.Add(CreateItem("_Eliminar carpeta…", () => _onDelete(id)));
            _foldersMenu.Items.Add(entry);
        }
    }

    /// <summary>
    /// Non-modal notice from the tray (Windows shows it as a notification and keeps it in the notification center).
    /// Used for things the user should know but need not answer, such as a copy from the public desktop (R10): adds
    /// often arrive from the launcher with no Tukifold window on screen, and a dialog per dropped file would pile up
    /// behind other windows.
    /// </summary>
    /// <remarks>The notice only repeats what the log already says; losing it must not break the operation.</remarks>
    public void ShowNotice(string message)
    {
        try
        {
            _icon.ShowNotification("Tukifold", message, NotificationIcon.Info);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not show tray notification: {Message}", message);
        }
    }

    public void Dispose() => _icon.Dispose();

    /// <remarks>A string header turns "_" into an access key; folder names are user text and must show as typed.</remarks>
    private static string EscapeAccessKeys(string text) => text.Replace("_", "__", StringComparison.Ordinal);

    private static MenuItem CreateItem(string header, Action action)
    {
        MenuItem item = new() { Header = header };
        item.Click += (_, _) => action();
        return item;
    }
}
