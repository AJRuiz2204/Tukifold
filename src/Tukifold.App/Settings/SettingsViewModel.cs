using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Tukifold.App.Dialogs;
using Tukifold.App.Services;
using Tukifold.Core.Models;
using Tukifold.Core.Persistence;
using Tukifold.Core.Settings;
using Tukifold.Shell.Shortcuts;
using Microsoft.Win32;
using Serilog;

namespace Tukifold.App.Settings;

/// <summary>A choice of the "Tema" combo box.</summary>
public sealed record ThemeChoice(ThemePreference Value, string Label);

/// <summary>
/// The Settings window (F4): General (start with Windows, theme), Carpetas (rename, delete, panel size), Datos
/// (export, import, restore desktop) and Acerca de. Every change is saved to <c>folders.json</c> right away.
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private static readonly ILogger Logger = Log.ForContext<SettingsViewModel>();

    private readonly FolderService _folders;
    private readonly FolderCommands _commands;
    private bool _syncing;

    internal SettingsViewModel(FolderService folders, FolderCommands commands)
    {
        _folders = folders;
        _commands = commands;

        Version = AppVersion.Current.ToString(3);
        DataFilePath = folders.DataFilePath;
        DataDirectory = Path.GetDirectoryName(folders.DataFilePath) ?? folders.DataFilePath;
        ShortcutsDirectory = ResolveShortcutsDirectory();

        Sync();
    }

    /// <summary>The window, so dialogs opened from here are owned by it.</summary>
    internal Window? Owner { get; set; }

    public IReadOnlyList<ThemeChoice> ThemeChoices { get; } =
    [
        new(ThemePreference.System, "Usar el de Windows"),
        new(ThemePreference.Light, "Claro"),
        new(ThemePreference.Dark, "Oscuro"),
    ];

    [ObservableProperty]
    public partial ThemeChoice? SelectedTheme { get; set; }

    public ObservableCollection<FolderSettingsRow> Folders { get; } = [];

    [ObservableProperty]
    public partial bool HasNoFolders { get; set; }

    /// <summary>Shown when <c>folders.json</c> is damaged and protected: changes are refused until it is fixed or imported.</summary>
    [ObservableProperty]
    public partial bool IsReadOnly { get; set; }

    [ObservableProperty]
    public partial bool StartupIsOn { get; set; }

    [ObservableProperty]
    public partial bool StartupCanChange { get; set; }

    [ObservableProperty]
    public partial string StartupDescription { get; set; } = "Comprobando…";

    /// <summary>Only when the user turned it off in Windows: a link to the page where it can be turned back on.</summary>
    [ObservableProperty]
    public partial bool ShowStartupSettingsLink { get; set; }

    public string Version { get; }

    public string DataFilePath { get; }

    public string DataDirectory { get; }

    public string? ShortcutsDirectory { get; }

    /// <summary>Re-reads folders and settings after <c>folders.json</c> changed; keeps rows (and their focus) by id.</summary>
    internal void Sync()
    {
        _syncing = true;
        try
        {
            FolderDocument document = _folders.Document;
            IsReadOnly = !_folders.CanSave;
            SelectedTheme = ThemeChoices.First(c => c.Value == document.Settings.Theme);

            HashSet<Guid> ids = document.Folders.Select(f => f.Id).ToHashSet();
            for (int i = Folders.Count - 1; i >= 0; i--)
            {
                if (!ids.Contains(Folders[i].Id))
                {
                    Folders.RemoveAt(i);
                }
            }

            for (int i = 0; i < document.Folders.Count; i++)
            {
                Folder folder = document.Folders[i];
                FolderSettingsRow? existing = Folders.FirstOrDefault(r => r.Id == folder.Id);
                if (existing is null)
                {
                    Folders.Insert(i, new FolderSettingsRow(folder, SaveLayout, id => _commands.RenameFolder(id, Owner), id => _commands.DeleteFolder(id, Owner)));
                }
                else
                {
                    existing.Update(folder);
                    int at = Folders.IndexOf(existing);
                    if (at != i)
                    {
                        Folders.Move(at, i);
                    }
                }
            }

            HasNoFolders = Folders.Count == 0;
        }
        finally
        {
            _syncing = false;
        }
    }

    internal async Task RefreshStartupAsync() => ApplyStartup(await StartupService.GetStatusAsync());

    partial void OnSelectedThemeChanged(ThemeChoice? value)
    {
        if (_syncing || value is null)
        {
            return;
        }

        FolderOperationResult result = _folders.UpdateSettings(settings => settings with { Theme = value.Value });
        if (!result.Succeeded)
        {
            MessageDialogs.ShowResult(result, Owner);
            Sync();
        }
    }

    partial void OnStartupIsOnChanged(bool value)
    {
        if (_syncing)
        {
            return;
        }

        _ = ChangeStartupAsync(value);
    }

    /// <remarks>Mirrors the user's choice for an export or a later reinstall; Windows' task state stays the truth.</remarks>
    private async Task ChangeStartupAsync(bool enabled)
    {
        StartupCanChange = false;
        try
        {
            StartupStatus status = await StartupService.SetEnabledAsync(enabled);
            ApplyStartup(status);

            StartupOption option = StartupOption.For(status);
            _ = _folders.UpdateSettings(settings => settings with { StartWithWindows = option.IsOn });
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Changing start with Windows failed");
            ApplyStartup(StartupStatus.Unavailable);
        }
    }

    private void ApplyStartup(StartupStatus status)
    {
        StartupOption option = StartupOption.For(status);
        _syncing = true;
        try
        {
            StartupIsOn = option.IsOn;
            StartupCanChange = option.CanChange;
            ShowStartupSettingsLink = status == StartupStatus.DisabledByUser;
            StartupDescription = status switch
            {
                StartupStatus.Enabled => "Tukifold se abre en segundo plano al iniciar sesión, así las carpetas se abren al instante.",
                StartupStatus.Disabled => "Tukifold no se abre al iniciar sesión; la primera carpeta que abras tardará un poco más.",
                StartupStatus.DisabledByUser => "Lo desactivaste en Configuración de Windows › Aplicaciones › Inicio; solo se puede volver a activar allí.",
                StartupStatus.DisabledByPolicy => "Una directiva de tu organización lo tiene desactivado.",
                StartupStatus.EnabledByPolicy => "Una directiva de tu organización lo tiene activado.",
                StartupStatus.NotPackaged => "Disponible al instalar Tukifold desde Microsoft Store. Esta compilación de desarrollo no tiene tarea de inicio, y Tukifold no escribe en el registro de Windows.",
                _ => "No se pudo leer el estado del inicio automático. Revisa el log de Tukifold.",
            };
        }
        finally
        {
            _syncing = false;
        }
    }

    private void SaveLayout(Guid folderId, LayoutSpec layout)
    {
        if (_syncing)
        {
            return;
        }

        FolderOperationResult result = _folders.UpdateLayout(folderId, layout);
        if (!result.Succeeded)
        {
            MessageDialogs.ShowResult(result, Owner);
            Sync();
        }
    }

    [RelayCommand]
    private void NewFolder() => _commands.CreateFolder(Owner);

    [RelayCommand]
    private void RestoreDesktop() => _commands.RestoreDesktop(Owner);

    /// <summary>
    /// Documents. Without it the dialogs open in the packaged process's working directory, <c>C:\Windows\System32</c> (#17).
    /// </summary>
    private static string DialogStartDirectory => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    [RelayCommand]
    private void Export()
    {
        SaveFileDialog dialog = new()
        {
            Title = "Exportar la configuración de Tukifold",
            InitialDirectory = DialogStartDirectory,
            FileName = $"tukifold-{DateTime.Now:yyyy-MM-dd}.json",
            DefaultExt = ".json",
            Filter = "Configuración de Tukifold (*.json)|*.json",
            AddExtension = true,
            OverwritePrompt = true,
        };

        if (dialog.ShowDialog(Owner) == true)
        {
            MessageDialogs.ShowResult(_folders.ExportTo(dialog.FileName), Owner);
        }
    }

    [RelayCommand]
    private async Task ImportAsync()
    {
        OpenFileDialog dialog = new()
        {
            Title = "Importar una configuración de Tukifold",
            InitialDirectory = DialogStartDirectory,
            Filter = "Configuración de Tukifold (*.json)|*.json|Todos los archivos (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false,
        };

        if (dialog.ShowDialog(Owner) != true)
        {
            return;
        }

        ImportPlan plan = _folders.PlanImport(dialog.FileName);
        if (!plan.CanImport)
        {
            Logger.Warning("Import of {Path} refused: {Status} {Problems}", dialog.FileName, plan.Status, plan.Problems);
            string why = plan.Status == FolderStoreStatus.NewerSchema
                ? "Es de una versión más nueva de Tukifold; actualiza Tukifold e inténtalo de nuevo."
                : "No es una configuración válida de Tukifold. Detalles en el log.";
            MessageDialogs.ShowResult(FolderOperationResult.Failed($"No se importó nada.\n\n{why}"), Owner);
            return;
        }

        string question = $"¿Reemplazar la configuración actual por la de \"{Path.GetFileName(dialog.FileName)}\"?\n\n" +
                       $"Trae {Plural.Of(plan.FolderCount, "carpeta", "carpetas")} con {Plural.Of(plan.ItemCount, "app", "apps")}. La configuración actual se guarda antes en una copia de seguridad junto a folders.json.";
        if (plan.DroppedFolders.Count > 0)
        {
            question += $"\n\nEstas carpetas no están en el archivo y Tukifold dejará de mostrarlas: {string.Join(", ", plan.DroppedFolders)}. " +
                        "Sus accesos directos siguen en Documentos\\Tukifold, y sus íconos en el escritorio se pueden borrar a mano.";
        }

        if (!MessageDialogs.Confirm(question, Owner))
        {
            return;
        }

        try
        {
            MessageDialogs.ShowResult(await _folders.ImportAsync(plan), Owner);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Importing {Path} failed", dialog.FileName);
            MessageDialogs.ShowResult(FolderOperationResult.Failed($"No se pudo importar la configuración:\n{ex.Message}"), Owner);
        }
    }

    [RelayCommand]
    private void OpenShortcutsDirectory()
    {
        if (ShortcutsDirectory is not null)
        {
            try
            {
                Directory.CreateDirectory(ShortcutsDirectory);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Logger.Warning(ex, "Could not create {Path}", ShortcutsDirectory);
            }

            OpenInShell(ShortcutsDirectory);
        }
    }

    [RelayCommand]
    private void OpenDataDirectory() => OpenInShell(DataDirectory);

    [RelayCommand]
    private void OpenStartupSettings() => OpenInShell("ms-settings:startupapps");

    /// <remarks>
    /// A folder opens in Explorer, ms-settings: in Windows Settings; nothing here reaches the network (RNF-07).
    /// </remarks>
    private void OpenInShell(string target)
    {
        try
        {
            using Process? _ = Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or FileNotFoundException)
        {
            Logger.Warning(ex, "Could not open {Target}", target);
            MessageDialogs.ShowResult(FolderOperationResult.Failed($"No se pudo abrir:\n{target}"), Owner);
        }
    }

    private static string? ResolveShortcutsDirectory()
    {
        try
        {
            return Path.Combine(KnownFolders.Documents, AppPaths.ProductFolderName);
        }
        catch (System.Runtime.InteropServices.ExternalException ex)
        {
            Logger.Warning(ex, "Could not resolve Documents");
            return null;
        }
    }
}
