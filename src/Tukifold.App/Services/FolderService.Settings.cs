using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Tukifold.Core.Ipc;
using Tukifold.Core.Models;
using Tukifold.Core.Packaging;
using Tukifold.Core.Persistence;
using Tukifold.Shell.Shortcuts;

namespace Tukifold.App.Services;

/// <summary>Changes made from the Settings window (F4): app settings, per-folder layout, export and import (RF-14).</summary>
internal sealed partial class FolderService
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>The document as loaded; empty if <c>folders.json</c> could not be read (see <see cref="CanSave"/>).</summary>
    public FolderDocument Document => Volatile.Read(ref _document);

    /// <summary>Whether changes can be saved; <see langword="false"/> while a damaged <c>folders.json</c> is protected.</summary>
    public bool CanSave => _canSaveOver;

    /// <summary>Saves a change to <c>settings</c> (theme, start with Windows).</summary>
    public FolderOperationResult UpdateSettings(Func<AppSettings, AppSettings> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (RefuseUnsafeSave() is { } refused)
        {
            return refused;
        }

        FolderDocument document = Volatile.Read(ref _document);
        AppSettings settings = change(document.Settings);
        if (settings == document.Settings)
        {
            return FolderOperationResult.Success;
        }

        return SaveChange(document with { Settings = settings }, "settings");
    }

    /// <summary>Saves a folder's panel size: automatic, or fixed columns × rows. An open panel of it is redrawn.</summary>
    public FolderOperationResult UpdateLayout(Guid folderId, LayoutSpec layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (RefuseUnsafeSave() is { } refused)
        {
            return refused;
        }

        if (layout.Mode == LayoutMode.Fixed &&
            (layout.Columns is < 1 or > LayoutSpec.MaxFixedColumns || layout.Rows is < 1 or > LayoutSpec.MaxFixedRows))
        {
            return FolderOperationResult.Failed(
                $"El tamaño fijo debe estar entre 1×1 y {LayoutSpec.MaxFixedColumns}×{LayoutSpec.MaxFixedRows}.");
        }

        FolderDocument document = Volatile.Read(ref _document);
        if (document.FindFolder(folderId) is not { } folder)
        {
            return FolderOperationResult.Failed("La carpeta ya no existe.");
        }

        if (folder.Layout == layout)
        {
            return FolderOperationResult.Success;
        }

        FolderOperationResult result = SaveChange(Replace(document, folder with { Layout = layout }), $"layout of folder {folderId}");
        if (result.Succeeded)
        {
            QueuePanelRefresh(folderId);
        }

        return result;
    }

    /// <summary>Writes the current configuration to <paramref name="path"/> (RF-14).</summary>
    /// <remarks>
    /// In memory there is only an empty document; the real one is the damaged file the user should copy as is.
    /// </remarks>
    public FolderOperationResult ExportTo(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!_canSaveOver)
        {
            return FolderOperationResult.Failed(
                $"folders.json no se pudo leer, así que no hay configuración que exportar. Copia el archivo directamente:\n{_store.FilePath}");
        }

        try
        {
            File.WriteAllText(path, ConfigurationTransfer.Export(Volatile.Read(ref _document)), Utf8NoBom);
            Logger.Information("Exported the configuration to {Path}", path);
            return FolderOperationResult.SucceededWithReport($"Configuración exportada a:\n{path}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        {
            Logger.Error(ex, "Could not export the configuration to {Path}", path);
            return FolderOperationResult.Failed($"No se pudo exportar la configuración:\n{ex.Message}");
        }
    }

    /// <summary>Reads and validates a file to import, without changing anything (RF-14).</summary>
    public ImportPlan PlanImport(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        try
        {
            FileInfo info = new(path);
            if (!info.Exists || info.Length > ConfigurationTransfer.MaxImportBytes)
            {
                return new ImportPlan(FolderStoreStatus.Invalid, FolderDocument.Empty, ["the file does not exist or is too big"], []);
            }

            return ConfigurationTransfer.PlanImport(File.ReadAllText(path, Encoding.UTF8), Volatile.Read(ref _document));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            Logger.Warning(ex, "Could not read {Path} to import it", path);
            return new ImportPlan(FolderStoreStatus.Corrupt, FolderDocument.Empty, [ex.Message], []);
        }
    }

    /// <summary>
    /// Replaces <c>folders.json</c> with an imported configuration (RF-14). The current file is copied aside first and
    /// nothing is written if that copy fails; the moved shortcuts in Documents are never touched (ADR 0008). Folders
    /// whose desktop <c>.lnk</c> is missing (an import from another PC) get a new one.
    /// </summary>
    /// <remarks>Save swaps a temp file in, so a failure here leaves the current folders.json as it was.</remarks>
    public async Task<FolderOperationResult> ImportAsync(ImportPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (!plan.CanImport)
        {
            return FolderOperationResult.Failed("El archivo no es una configuración válida de Tukifold.");
        }

        string? backup = null;
        try
        {
            if (File.Exists(_store.FilePath))
            {
                backup = ConfigurationTransfer.BackupPath(_store.FilePath, DateTimeOffset.Now);
                File.Copy(_store.FilePath, backup, overwrite: false);
                Logger.Information("Backed up {Path} to {Backup} before importing", _store.FilePath, backup);
            }

            _store.Save(plan.Document);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Logger.Error(ex, "Importing the configuration failed; {Path} is unchanged", _store.FilePath);
            return FolderOperationResult.Failed($"No se pudo importar la configuración; la actual no cambió:\n{ex.Message}");
        }

        Logger.Information("Imported {Folders} folder(s) with {Items} item(s)", plan.FolderCount, plan.ItemCount);
        ClosePanel();
        Reload();
        int recreated = RecreateMissingFolderShortcuts();
        await ReconcileAsync();

        StringBuilder report = new StringBuilder()
            .Append($"Importación completa: {Plural.Of(plan.FolderCount, "carpeta", "carpetas")} con {Plural.Of(plan.ItemCount, "app", "apps")}.");
        if (recreated > 0)
        {
            report.Append($"\n\nAccesos de carpeta que faltaban y se crearon en el escritorio: {recreated}.");
        }

        if (backup is not null)
        {
            report.Append($"\n\nLa configuración anterior quedó guardada en:\n{backup}");
        }

        return FolderOperationResult.SucceededWithReport(report.ToString());
    }

    private FolderOperationResult SaveChange(FolderDocument updated, string what)
    {
        try
        {
            _store.Save(updated);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Logger.Error(ex, "Could not save {Path} after changing {What}", _store.FilePath, what);
            return FolderOperationResult.Failed($"No se pudo guardar el cambio:\n{ex.Message}");
        }

        SetDocument(updated);
        Logger.Information("Saved {What}", what);
        return FolderOperationResult.Success;
    }

    /// <summary>Creates the desktop <c>.lnk</c> of every folder that has none; returns how many were created.</summary>
    /// <remarks>No icon yet: ReconcileAsync composes the missing ones right after and points the .lnk at them (R8).</remarks>
    private int RecreateMissingFolderShortcuts()
    {
        LauncherTarget? launcher = ResolveLauncher();
        string desktop;
        try
        {
            desktop = KnownFolders.Desktop;
        }
        catch (ExternalException ex)
        {
            Logger.Error(ex, "Could not resolve the Desktop folder; imported folders keep no shortcut");
            return 0;
        }

        IReadOnlyList<(string Path, Guid FolderId)>? scanned = null;
        IReadOnlyList<(string Path, Guid FolderId)> Scan() => scanned ??= ScanDesktop(desktop);

        int created = 0;
        foreach (Folder folder in Folders)
        {
            if (LocateShortcut(folder, desktop, Scan) is not null)
            {
                continue;
            }

            if (launcher is null)
            {
                Logger.Warning("No launcher found; cannot recreate the shortcut of imported folder {Folder}", folder.Name);
                continue;
            }

            string shortcutFile = DesktopShortcutName.Choose(folder.Name, folder.Id, candidate => Path.Exists(Path.Combine(desktop, candidate)));
            string lnkPath = Path.Combine(desktop, shortcutFile);
            try
            {
                _shortcuts.CreateFolderShortcut(lnkPath, launcher.Path, LaunchArguments.ForShortcut(folder.Id), null, $"Carpeta de Tukifold: {folder.Name}");
                RememberShortcutFile(folder.Id, shortcutFile);
                created++;
                Logger.Information("Recreated the shortcut of imported folder {Folder} at {Path}", folder.Name, lnkPath);
            }
            catch (Exception ex) when (ex is ExternalException or IOException or UnauthorizedAccessException or InvalidCastException)
            {
                Logger.Error(ex, "Could not recreate the shortcut of imported folder {Folder}", folder.Name);
            }

            if (StorageDirectoryPathOf(folder) is { } storage)
            {
                try
                {
                    Directory.CreateDirectory(storage);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Logger.Warning(ex, "Could not create the storage directory {Path}", storage);
                }
            }
        }

        return created;
    }
}
