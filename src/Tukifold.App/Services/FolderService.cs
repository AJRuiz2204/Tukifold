using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Tukifold.App.Icons;
using Tukifold.App.Panel;
using Tukifold.Core.Ipc;
using Tukifold.Core.Layout;
using Tukifold.Core.Models;
using Tukifold.Core.Packaging;
using Tukifold.Core.Persistence;
using Tukifold.Shell.Desktop;
using Tukifold.Shell.Icons;
using Tukifold.Shell.Launch;
using Tukifold.Shell.Packaging;
using Tukifold.Shell.Shortcuts;
using Tukifold.Shell.Windowing;
using Serilog;

namespace Tukifold.App.Services;

/// <summary>Outcome of a folder change for the user. <see cref="Message"/> is Spanish UI text: an error, or a warning on success.</summary>
internal sealed record FolderOperationResult(bool Succeeded, string? Message)
{
    public static FolderOperationResult Success { get; } = new(true, null);

    /// <summary>A success whose message is a plain report, not a warning.</summary>
    public bool IsInformation { get; init; }

    public static FolderOperationResult SucceededWithReport(string message) => new(true, message) { IsInformation = true };

    public static FolderOperationResult Failed(string message) => new(false, message);

    public static FolderOperationResult SucceededWithWarning(string message) => new(true, message);
}

/// <summary>
/// Owns the loaded <c>folders.json</c>, the folders' desktop shortcuts and the open panel. Everything except
/// <see cref="Contains"/> runs on the UI thread (STA), which the Shell COM calls in <see cref="DesktopView"/> and
/// <see cref="AppLauncher"/> require; icon composition runs on its own STA thread (<see cref="IconComposer"/>).
/// </summary>
internal sealed partial class FolderService : IDisposable
{
    private static readonly ILogger Logger = Log.ForContext<FolderService>();

    private readonly FolderStore _store;
    private readonly IconComposer _icons;
    private readonly ShortcutService _shortcuts = new();
    private readonly AppLauncher _launcher = new();
    private readonly Dispatcher _dispatcher;
    private readonly ThemeService _theme;
    private readonly AppIconCache _appIcons = new();

    /// <remarks>Replaced, never mutated, so the IPC threads can read it without a lock.</remarks>
    private FolderDocument _document = FolderDocument.Empty;
    private bool _canSaveOver;
    private PanelWindow? _panel;

    public FolderService(FolderStore store, IconComposer icons, ThemeService theme, Dispatcher dispatcher)
    {
        _store = store;
        _icons = icons;
        _theme = theme;
        _dispatcher = dispatcher;
    }

    /// <summary>Raised on the UI thread whenever the folder list or a folder's name may have changed.</summary>
    public event EventHandler? FoldersChanged;

    /// <summary>Raised on the UI thread with Spanish text the user should see without having to answer it.</summary>
    public event EventHandler<string>? NoticeRaised;

    public IReadOnlyList<Folder> Folders => Volatile.Read(ref _document).Folders;

    /// <summary>Full path of <c>folders.json</c>, for the Settings window ("Acerca de").</summary>
    public string DataFilePath => _store.FilePath;

    /// <summary>Resolved on each use, not cached: the user can move Documents at any time (R9).</summary>
    private static string StorageRoot => Path.Combine(KnownFolders.Documents, AppPaths.ProductFolderName);

    /// <summary>Thread-safe: called from the pipe threads to reject unknown ids before touching the UI (R14).</summary>
    public bool Contains(Guid folderId) => Volatile.Read(ref _document).FindFolder(folderId) is not null;

    /// <summary>Loads <c>folders.json</c>. A file that cannot be used is reported and left untouched on disk.</summary>
    /// <remarks>
    /// <para>A reload is also how the user asks for fresh icons after an app changed its own (AppIconCache).</para>
    /// <para>Not saved over: it may be the user's only list of moved shortcuts (ADR 0008).</para>
    /// </remarks>
    public void Reload()
    {
        _appIcons.Clear();

        FolderStoreLoadResult result;
        try
        {
            result = _store.Load();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logger.Error(ex, "Could not read {Path}; keeping the folders already loaded", _store.FilePath);
            _canSaveOver = false;
            return;
        }

        switch (result.Status)
        {
            case FolderStoreStatus.Loaded:
                Logger.Information("Loaded {Count} folder(s) from {Path}", result.Document.Folders.Count, _store.FilePath);
                break;
            case FolderStoreStatus.Missing:
                Logger.Information("No folders file at {Path}; starting empty", _store.FilePath);
                break;
            default:
                Logger.Warning(
                    "{Path} is {Status}; starting empty and leaving the file untouched. Problems: {Problems}",
                    _store.FilePath,
                    result.Status,
                    result.Problems);
                break;
        }

        _canSaveOver = result.CanSaveOver;
        SetDocument(result.Document);
    }

    /// <summary>
    /// Creates a folder (RF-01, RF-02): its storage directory, its composite icon, its <c>.lnk</c> on the desktop and
    /// its entry in <c>folders.json</c>. Either all of it exists afterwards or none of what this call created does.
    /// </summary>
    /// <remarks>
    /// A new folder has no items, so the icon needs no storage directory; composing first keeps the part below,
    /// which picks free names and creates files, free of awaits and therefore of interleaving with other requests.
    /// </remarks>
    public async Task<FolderOperationResult> CreateFolderAsync(string name)
    {
        string trimmed = name.Trim();
        if (trimmed.Length == 0)
        {
            return FolderOperationResult.Failed("El nombre de la carpeta no puede estar vacío.");
        }

        if (RefuseUnsafeSave() is { } refused)
        {
            return refused;
        }

        LauncherTarget? launcher = ResolveLauncher();
        if (launcher is null)
        {
            Logger.Error(
                "No launcher found: no execution alias {Alias}, no {Launcher} next to the App and no valid {Variable}",
                LauncherLocator.ExecutionAliasFileName,
                LauncherLocator.LauncherFileName,
                LauncherLocator.OverrideVariable);
            return FolderOperationResult.Failed(
                "No se encontró el lanzador de Tukifold, así que la carpeta no tendría a dónde apuntar.\n\n" +
                $"En desarrollo, define la variable de entorno {LauncherLocator.OverrideVariable} con la ruta completa de Launcher.exe.");
        }

        Folder folder = new() { Id = Guid.NewGuid(), Name = trimmed, ShortcutFile = DesktopShortcutName.Extension };

        string? iconPath = await _icons.ComposeAsync(folder, storageDirectory: null);

        if (RefuseUnsafeSave() is { } refusedLater)
        {
            return refusedLater;
        }

        return CreateFolderOnDisk(folder, launcher, iconPath);
    }

    /// <summary>
    /// Renames a folder (RF-10): its desktop <c>.lnk</c>, its storage directory and <c>folders.json</c>. Never deletes
    /// or overwrites a file; if a step fails, the document is left describing what is actually on disk.
    /// </summary>
    /// <remarks>
    /// <para>1. The desktop shortcut, found by name or else by the GUID in its arguments (R12).</para>
    /// <para>Not overwriting: the name was just checked, and a file appearing since then must survive.</para>
    /// <para>2. The storage directory, when the sanitized name changes (ADR 0008: moved, never deleted or merged).</para>
    /// <para>3. The document. StorageDirectory is always written: the name no longer derives it once it may have a suffix.</para>
    /// <para>The disk keeps the new names; at least the running process must agree with it.</para>
    /// </remarks>
    public FolderOperationResult RenameFolder(Guid folderId, string newName)
    {
        string trimmed = newName.Trim();
        if (trimmed.Length == 0)
        {
            return FolderOperationResult.Failed("El nombre de la carpeta no puede estar vacío.");
        }

        if (RefuseUnsafeSave() is { } refused)
        {
            return refused;
        }

        FolderDocument document = Volatile.Read(ref _document);
        Folder? folder = document.FindFolder(folderId);
        if (folder is null)
        {
            return FolderOperationResult.Failed("La carpeta ya no existe. Usa \"Recargar carpetas\" si editaste folders.json.");
        }

        if (string.Equals(folder.Name, trimmed, StringComparison.Ordinal))
        {
            return FolderOperationResult.Success;
        }

        string desktop;
        string storageRoot;
        try
        {
            desktop = KnownFolders.Desktop;
            storageRoot = StorageRoot;
        }
        catch (ExternalException ex)
        {
            Logger.Error(ex, "Could not resolve the Desktop or Documents folder");
            return FolderOperationResult.Failed("No se pudo encontrar el escritorio o la carpeta Documentos.");
        }

        string? warning = null;

        string? oldLnk = LocateShortcut(folder, desktop, () => ScanDesktop(desktop));
        string? newLnk = oldLnk;
        string shortcutFile = folder.ShortcutFile;
        if (oldLnk is null)
        {
            Logger.Warning("Renaming folder {FolderId}: its shortcut is not on the desktop; renaming in Tukifold only", folderId);
            warning = "No se encontró el acceso directo de la carpeta en el escritorio; se renombró solo dentro de Tukifold.";
        }
        else
        {
            string currentFile = Path.GetFileName(oldLnk);
            shortcutFile = DesktopShortcutName.Choose(
                trimmed,
                folderId,
                candidate => !string.Equals(candidate, currentFile, StringComparison.OrdinalIgnoreCase) &&
                             Path.Exists(Path.Combine(desktop, candidate)));
            newLnk = Path.Combine(desktop, shortcutFile);

            if (!string.Equals(shortcutFile, currentFile, StringComparison.Ordinal))
            {
                try
                {
                    File.Move(oldLnk, newLnk, overwrite: false);
                    Logger.Information("Renamed shortcut {Old} to {New}", currentFile, shortcutFile);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Logger.Error(ex, "Could not rename {Old} to {New}", oldLnk, newLnk);
                    return FolderOperationResult.Failed($"No se pudo renombrar el acceso directo del escritorio:\n{ex.Message}");
                }
            }
        }

        string oldStorage = StorageFolderName.Of(folder);
        string storage = MoveStorageDirectory(storageRoot, oldStorage, StorageFolderName.For(trimmed, folderId), ref warning);

        Folder renamed = folder with { Name = DistinctName(document, folderId, trimmed, shortcutFile), ShortcutFile = shortcutFile, StorageDirectory = storage };
        FolderDocument updated = Replace(document, renamed);
        try
        {
            _store.Save(updated);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Logger.Error(ex, "Could not save {Path} after renaming folder {FolderId}; undoing the moves", _store.FilePath, folderId);
            bool undone = TryMove(newLnk, oldLnk, isDirectory: false) &&
                         TryMove(Path.Combine(storageRoot, storage), Path.Combine(storageRoot, oldStorage), isDirectory: true);
            if (!undone)
            {
                Logger.Warning("Undo incomplete; folder {FolderId} is renamed in memory only until the next save", folderId);
                SetDocument(updated);
            }

            return FolderOperationResult.Failed($"No se pudo guardar el cambio de nombre:\n{ex.Message}");
        }

        SetDocument(updated);
        Logger.Information("Folder {FolderId} renamed to {Name}", folderId, trimmed);
        return warning is null ? FolderOperationResult.Success : FolderOperationResult.SucceededWithWarning(warning);
    }

    /// <summary>
    /// Startup and reload pass: finds each folder's <c>.lnk</c> by name or else by GUID and fixes the mapping (R12),
    /// and recomposes icons whose file is missing (e.g. after the icon cache was deleted). A folder whose shortcut is
    /// gone stays in <c>folders.json</c>: the user may have deleted it, and its moved shortcuts must not be lost
    /// ("Eliminar carpeta" and "Restaurar escritorio" give them back).
    /// </summary>
    /// <remarks>
    /// <para>One scan of the desktop for all folders, and only if some shortcut is not where the document says.</para>
    /// <para>An existing .ico still needs the .lnk pointing at it: a crash between composing and applying, or a
    /// shortcut restored from the Recycle Bin, leaves the desktop on an old or deleted icon.</para>
    /// <para>The await let other requests run: work with the folder as it is now.</para>
    /// </remarks>
    public async Task ReconcileAsync()
    {
        IReadOnlyList<Folder> folders = Folders;
        if (folders.Count == 0)
        {
            return;
        }

        string desktop;
        try
        {
            desktop = KnownFolders.Desktop;
        }
        catch (ExternalException ex)
        {
            Logger.Error(ex, "Could not resolve the Desktop folder; skipping reconciliation");
            return;
        }

        IReadOnlyList<(string Path, Guid FolderId)>? scanned = null;
        IReadOnlyList<(string Path, Guid FolderId)> Scan() => scanned ??= ScanDesktop(desktop);

        foreach (Folder folder in folders)
        {
            if (LocateShortcut(folder, desktop, Scan) is null)
            {
                Logger.Warning(
                    "Shortcut of folder {Folder} ({FolderId}) is not on the desktop; keeping the folder",
                    folder.Name,
                    folder.Id);
            }
        }

        foreach (Folder folder in Folders)
        {
            string? iconPath = _icons.IconPathFor(folder);
            if (!File.Exists(iconPath))
            {
                iconPath = await _icons.ComposeAsync(folder, StorageDirectoryPathOf(folder));
                if (iconPath is null)
                {
                    continue;
                }
            }

            Folder? current = Volatile.Read(ref _document).FindFolder(folder.Id);
            string? lnk = current is null ? null : LocateShortcut(current, desktop, Scan);
            if (lnk is not null && !PointsAt(lnk, iconPath))
            {
                ApplyIcon(lnk, iconPath, folder.Id);
            }
        }
    }

    /// <summary>Shows the panel of a folder, closing any other. Returns <see langword="false"/> if the folder is unknown.</summary>
    /// <param name="requestedAt"><see cref="System.Diagnostics.Stopwatch.GetTimestamp"/> when the request arrived (RNF-01).</param>
    /// <remarks>Possible if a reload removed it between the pipe check and now.</remarks>
    public bool Open(Guid folderId, long requestedAt)
    {
        FolderDocument document = Volatile.Read(ref _document);
        Folder? folder = document.FindFolder(folderId);
        if (folder is null)
        {
            Logger.Warning("Open for unknown folder {FolderId}", folderId);
            return false;
        }

        ClosePanel();

        (PanelViewModel viewModel, GridRect bounds) = BuildPanel(folder, "Opening");
        PanelWindow panel = new(viewModel, bounds, _theme, requestedAt);
        panel.Closed += (_, _) =>
        {
            if (ReferenceEquals(_panel, panel))
            {
                _panel = null;
            }
        };

        _panel = panel;
        panel.ShowPanel();
        return true;
    }

    /// <summary>Lays out a folder's panel against the live desktop and builds its content.</summary>
    /// <remarks>
    /// <para>All in physical pixels of the folder's monitor; converted to DIP only for the content (R1).</para>
    /// <para>Icons seen before are there on the first frame; a dictionary lookup per app is far below the RNF-01 budget.</para>
    /// </remarks>
    private (PanelViewModel ViewModel, GridRect Bounds) BuildPanel(Folder folder, string reason)
    {
        long started = System.Diagnostics.Stopwatch.GetTimestamp();
        string desktop = KnownFolders.Desktop;
        string? shortcut = LocateShortcut(folder, desktop, () => ScanDesktop(desktop));
        TimeSpan located = System.Diagnostics.Stopwatch.GetElapsedTime(started);
        DesktopSnapshot? snapshot = DesktopView.TryCapture(shortcut);
        Logger.Information(
            "Folder shortcut found in {LocateMs:F1} ms, desktop read in {CaptureMs:F1} ms ({Items} icons)",
            located.TotalMilliseconds,
            (System.Diagnostics.Stopwatch.GetElapsedTime(started) - located).TotalMilliseconds,
            snapshot?.Items.Count ?? 0);
        GridRect cell = LocateFolderCell(snapshot, shortcut, folder);
        (int centerX, int centerY) = AnchorCell.Center(cell);
        MonitorInfo monitor = MonitorInfo.FromPoint(centerX, centerY);

        PanelLayout layout = PanelLayoutCalculator.Calculate(cell, monitor.WorkArea, folder.Items.Count, folder.Layout);
        PanelGeometry geometry = PanelGeometry.FromPhysical(layout, monitor.Scale);

        Logger.Information(
            "{Reason} {Folder}: cell {Cell}, {Columns}x{Rows} (content {ContentRows}) growing {Direction}, monitor dpi {Dpi}",
            reason,
            folder.Name,
            cell,
            layout.Columns,
            layout.VisibleRows,
            layout.ContentRows,
            layout.Direction,
            monitor.Dpi);

        Guid folderId = folder.Id;
        int iconPixels = PanelIconLoader.PixelSizeFor(monitor.Scale);
        PanelActions actions = new(
            Launch: item => Launch(folderId, item),
            AddFiles: paths => AddDroppedFiles(folderId, paths),
            MoveItem: (item, index) => MoveItem(folderId, item.Id, index),
            DragOutPath: item => StoredFileOf(folderId, item),
            DraggedOut: (item, path, effect) => CompleteDragOut(folderId, item.Id, path, effect),
            LoadIcons: (cells, cancellation) => LoadPanelIcons(folderId, cells, iconPixels, cancellation));

        PanelViewModel viewModel = new(folder, layout, geometry, actions);

        foreach (PanelAppCell app in viewModel.Apps)
        {
            app.Icon = _appIcons.TryGet(AppIconCache.KeyFor(folderId, app.Item, iconPixels));
        }

        return (viewModel, layout.Bounds);
    }

    /// <summary>Starts the background load of the icons the cache did not have (pending since F2).</summary>
    /// <remarks>The same answer the launcher uses, so the icon never shows something a click would not open.</remarks>
    private void LoadPanelIcons(Guid folderId, IReadOnlyList<PanelAppCell> cells, int pixels, CancellationToken cancellation)
    {
        if (Volatile.Read(ref _document).FindFolder(folderId) is not { } folder || StorageDirectoryPathOf(folder) is not { } storage)
        {
            return;
        }

        List<PanelIconRequest> requests = new(cells.Count);
        foreach (PanelAppCell cell in cells)
        {
            if (AppLauncher.TryResolveParsingName(cell.Item, storage) is not { } parsingName)
            {
                continue;
            }

            string key = AppIconCache.KeyFor(folderId, cell.Item, pixels);
            requests.Add(new PanelIconRequest(parsingName, image =>
            {
                _appIcons.Add(key, image);
                cell.Icon = image;
            }));
        }

        PanelIconLoader.Start(requests, pixels, _dispatcher, cancellation);
    }

    public void Dispose()
    {
        _dropNoticeTimer?.Stop();
        ClosePanel();
    }

    /// <remarks>
    /// <para>Free names right before creating: never overwrite the user's files (ADR 0008), and never share a storage
    /// directory with another folder or with leftovers of a deleted one.</para>
    /// <para>These files were created a moment ago by this call; removing them is not deleting anything of the user's.</para>
    /// </remarks>
    private FolderOperationResult CreateFolderOnDisk(Folder folder, LauncherTarget launcher, string? iconPath)
    {
        string desktop;
        string storageRoot;
        try
        {
            desktop = KnownFolders.Desktop;
            storageRoot = StorageRoot;
        }
        catch (ExternalException ex)
        {
            Logger.Error(ex, "Could not resolve the Desktop or Documents folder");
            DeleteIcon(iconPath);
            return FolderOperationResult.Failed("No se pudo encontrar el escritorio o la carpeta Documentos.");
        }

        string shortcutFile = DesktopShortcutName.Choose(folder.Name, folder.Id, candidate => Path.Exists(Path.Combine(desktop, candidate)));
        string storage = UniqueFileName.Choose(
            StorageFolderName.For(folder.Name, folder.Id),
            string.Empty,
            candidate => Path.Exists(Path.Combine(storageRoot, candidate)));
        FolderDocument document = Volatile.Read(ref _document);
        folder = folder with
        {
            Name = DistinctName(document, folder.Id, folder.Name, shortcutFile),
            ShortcutFile = shortcutFile,
            StorageDirectory = storage,
        };

        FolderDocument updated = document with { Folders = [.. document.Folders, folder] };
        IReadOnlyList<string> problems = FolderDocumentValidator.Validate(updated);
        if (problems.Count > 0)
        {
            Logger.Error("New folder {Name} would make the document invalid: {Problems}", folder.Name, problems);
            DeleteIcon(iconPath);
            return FolderOperationResult.Failed("No se pudo crear la carpeta con ese nombre.");
        }

        string storagePath = Path.Combine(storageRoot, storage);
        string lnkPath = Path.Combine(desktop, shortcutFile);
        try
        {
            Directory.CreateDirectory(storagePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logger.Error(ex, "Could not create the storage directory {Path}", storagePath);
            DeleteIcon(iconPath);
            return FolderOperationResult.Failed($"No se pudo crear la carpeta de accesos en Documentos:\n{ex.Message}");
        }

        try
        {
            _shortcuts.CreateFolderShortcut(
                lnkPath,
                launcher.Path,
                LaunchArguments.ForShortcut(folder.Id),
                iconPath,
                $"Carpeta de Tukifold: {folder.Name}");
            Logger.Information(
                "Created folder {Folder} ({FolderId}): {Shortcut} -> {Launcher} ({Source}), storage {Storage}",
                folder.Name,
                folder.Id,
                lnkPath,
                launcher.Path,
                launcher.Source,
                storagePath);
        }
        catch (Exception ex) when (ex is ExternalException or IOException or UnauthorizedAccessException or InvalidCastException)
        {
            Logger.Error(ex, "Could not create the folder shortcut {Path}", lnkPath);
            TryDeleteEmptyDirectory(storagePath);
            DeleteIcon(iconPath);
            return FolderOperationResult.Failed($"No se pudo crear el acceso directo en el escritorio:\n{ex.Message}");
        }

        try
        {
            _store.Save(updated);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Logger.Error(ex, "Could not save {Path}; removing the new folder's files", _store.FilePath);
            TryDeleteFile(lnkPath);
            TryDeleteEmptyDirectory(storagePath);
            DeleteIcon(iconPath);
            return FolderOperationResult.Failed($"No se pudo guardar la carpeta:\n{ex.Message}");
        }

        SetDocument(updated);
        return iconPath is null
            ? FolderOperationResult.SucceededWithWarning("La carpeta se creó, pero sin ícono compuesto. Revisa el log de Tukifold.")
            : FolderOperationResult.Success;
    }

    /// <summary>Returns the storage directory name the folder ends up with, which is the old one if nothing moved.</summary>
    /// <remarks>
    /// <para>Case-only changes are left alone: the directory works the same, and a case-only move is not worth the risk.</para>
    /// <para>Typically an Explorer window or an app holding a file open in it. The folder keeps working from there.</para>
    /// </remarks>
    private static string MoveStorageDirectory(string storageRoot, string oldName, string desiredName, ref string? warning)
    {
        if (string.Equals(oldName, desiredName, StringComparison.OrdinalIgnoreCase))
        {
            return oldName;
        }

        string oldPath = Path.Combine(storageRoot, oldName);
        string chosen = UniqueFileName.Choose(desiredName, string.Empty, candidate => Path.Exists(Path.Combine(storageRoot, candidate)));
        if (!string.Equals(chosen, desiredName, StringComparison.Ordinal))
        {
            Logger.Warning("Storage directory {Desired} already exists; using {Chosen}", desiredName, chosen);
        }

        string newPath = Path.Combine(storageRoot, chosen);
        try
        {
            if (Directory.Exists(oldPath))
            {
                Directory.Move(oldPath, newPath);
                Logger.Information("Moved storage directory {Old} to {New}", oldPath, newPath);
            }
            else
            {
                Directory.CreateDirectory(newPath);
            }

            return chosen;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logger.Warning(ex, "Could not move storage directory {Old} to {New}; keeping the old one", oldPath, newPath);
            warning ??= $"La carpeta se renombró, pero sus accesos siguen en \"{oldPath}\" porque no se pudo mover (¿está abierta?).";
            return oldName;
        }
    }

    private static bool TryMove(string? from, string? to, bool isDirectory)
    {
        if (from is null || to is null || string.Equals(from, to, StringComparison.Ordinal))
        {
            return true;
        }

        try
        {
            if (isDirectory)
            {
                if (Directory.Exists(from))
                {
                    Directory.Move(from, to);
                }
            }
            else if (File.Exists(from))
            {
                File.Move(from, to, overwrite: false);
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logger.Warning(ex, "Could not move {From} back to {To}", from, to);
            return false;
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logger.Warning(ex, "Could not delete {Path}", path);
        }
    }

    /// <summary>
    /// <paramref name="wanted"/>, or the label of the folder's <c>.lnk</c> ("Juegos (2)") when another folder already
    /// has that name, so Settings, the tray and the panel can tell them apart (#17).
    /// </summary>
    private static string DistinctName(FolderDocument document, Guid folderId, string wanted, string shortcutFile) =>
        document.Folders.Any(f => f.Id != folderId && string.Equals(f.Name, wanted, StringComparison.OrdinalIgnoreCase))
            ? Path.GetFileNameWithoutExtension(shortcutFile)
            : wanted;

    /// <remarks>
    /// Non-recursive on purpose: if anything is inside, it is not ours to delete (ADR 0008). OneDrive marks the folders
    /// it syncs <see cref="FileAttributes.ReadOnly"/>, which makes <c>RemoveDirectory</c> fail with access denied; the
    /// flag is cleared first, only on a directory already known to be empty (#17).
    /// </remarks>
    private static void TryDeleteEmptyDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path) && !Directory.EnumerateFileSystemEntries(path).Any())
            {
                DirectoryInfo directory = new(path);
                directory.Attributes &= ~FileAttributes.ReadOnly;
                directory.Delete(recursive: false);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logger.Warning(ex, "Could not delete {Path}", path);
        }
    }

    private static void DeleteIcon(string? iconPath)
    {
        if (iconPath is not null)
        {
            TryDeleteFile(iconPath);
        }
    }

    private static FolderDocument Replace(FolderDocument document, Folder folder) =>
        document with { Folders = document.Folders.Select(f => f.Id == folder.Id ? folder : f).ToArray() };

    /// <remarks>
    /// AppContext.BaseDirectory, not the process path: under the alias the process path is the alias itself.
    /// Never inside the package: that path is WindowsApps\&lt;version&gt;, which the next update deletes (R2, ADR 0005).
    /// </remarks>
    private static LauncherTarget? ResolveLauncher()
    {
        string? alias = null;
        try
        {
            alias = KnownFolders.ExecutionAliasPath(LauncherLocator.ExecutionAliasFileName);
        }
        catch (ExternalException ex)
        {
            Logger.Warning(ex, "Could not resolve LocalAppData for the execution alias");
        }

        string? besideApp = PackageIdentity.HasIdentity() ? null : Path.Combine(AppContext.BaseDirectory, LauncherLocator.LauncherFileName);
        string? fromEnvironment = Environment.GetEnvironmentVariable(LauncherLocator.OverrideVariable);
        return LauncherLocator.Resolve(alias, besideApp, fromEnvironment, File.Exists);
    }

    private FolderOperationResult? RefuseUnsafeSave()
    {
        if (_canSaveOver)
        {
            return null;
        }

        Logger.Warning("Refusing to change folders: {Path} was not loaded cleanly and must not be overwritten", _store.FilePath);
        return FolderOperationResult.Failed(
            $"folders.json no se pudo leer correctamente y no se va a sobrescribir.\nRevisa el archivo y el log en:\n{_store.FilePath}");
    }

    private void SetDocument(FolderDocument document)
    {
        Volatile.Write(ref _document, document);
        FoldersChanged?.Invoke(this, EventArgs.Empty);
    }

    private static string? StorageDirectoryPathOf(Folder folder)
    {
        try
        {
            return Path.Combine(StorageRoot, StorageFolderName.Of(folder));
        }
        catch (ExternalException ex)
        {
            Logger.Warning(ex, "Could not resolve Documents for folder {FolderId}", folder.Id);
            return null;
        }
    }

    /// <summary>Points the <c>.lnk</c> at the new icon, tells Explorer (R8), and only then drops the old icon files.</summary>
    private bool PointsAt(string lnkPath, string iconPath)
    {
        try
        {
            return string.Equals(_shortcuts.Read(lnkPath).IconLocation, iconPath, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ExternalException or IOException or UnauthorizedAccessException or InvalidCastException)
        {
            return false;
        }
    }

    private void ApplyIcon(string lnkPath, string iconPath, Guid folderId)
    {
        try
        {
            _shortcuts.SetIcon(lnkPath, iconPath);
            ShellNotify.ItemUpdated(lnkPath);
        }
        catch (Exception ex) when (ex is ExternalException or IOException or UnauthorizedAccessException or InvalidCastException)
        {
            Logger.Warning(ex, "Could not set the icon of {Shortcut}", lnkPath);
            return;
        }

        _icons.DeleteStale(folderId, iconPath);
    }

    /// <summary>
    /// Full path of the folder's desktop <c>.lnk</c>: the remembered file name, or else the <c>.lnk</c> whose arguments
    /// carry the folder's GUID (R12), in which case the new name is remembered. <see langword="null"/> if neither exists.
    /// </summary>
    /// <remarks>
    /// The name is only a hint: another folder's .lnk may have been renamed to it, so the GUID decides (R12).
    /// </remarks>
    private string? LocateShortcut(Folder folder, string desktop, Func<IReadOnlyList<(string Path, Guid FolderId)>> scan)
    {
        string byName = Path.Combine(desktop, folder.ShortcutFile);
        if (File.Exists(byName) && _shortcuts.TryReadFolderId(byName) == folder.Id)
        {
            return byName;
        }

        foreach ((string? path, Guid id) in scan())
        {
            if (id == folder.Id)
            {
                RememberShortcutFile(folder.Id, Path.GetFileName(path));
                return path;
            }
        }

        return null;
    }

    private IReadOnlyList<(string Path, Guid FolderId)> ScanDesktop(string desktop)
    {
        try
        {
            return _shortcuts.FindFolderShortcuts(desktop);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logger.Warning(ex, "Could not list folder shortcuts in {Desktop}", desktop);
            return [];
        }
    }

    private void ClosePanel()
    {
        PanelWindow? panel = _panel;
        _panel = null;
        panel?.ClosePanel();
    }

    /// <summary>
    /// Grid cell of the folder's desktop icon at <paramref name="shortcut"/>, found by <see cref="LocateShortcut"/> (GUID,
    /// not name: R12). Falls back to the cell under the cursor when Explorer is unavailable or the icon is not on the grid.
    /// </summary>
    private static GridRect LocateFolderCell(DesktopSnapshot? snapshot, string? shortcut, Folder folder)
    {
        if (snapshot is null)
        {
            Logger.Warning("Desktop view unavailable (Explorer restarting?); anchoring to the cursor");
            return CellUnderCursor(snapshot);
        }

        if (shortcut is not null && DesktopView.FindByPath(snapshot, shortcut) is { } icon)
        {
            return snapshot.CellOf(icon);
        }

        Logger.Warning("Shortcut of folder {FolderId} not found on the desktop; anchoring to the cursor", folder.Id);
        return CellUnderCursor(snapshot);
    }

    private void RememberShortcutFile(Guid folderId, string shortcutFile)
    {
        FolderDocument document = Volatile.Read(ref _document);
        if (document.FindFolder(folderId) is not { } folder || string.Equals(folder.ShortcutFile, shortcutFile, StringComparison.Ordinal))
        {
            return;
        }

        FolderDocument updated = Replace(document, folder with { ShortcutFile = shortcutFile });
        SetDocument(updated);
        Logger.Information("Folder {FolderId} shortcut is now {ShortcutFile}", folderId, shortcutFile);

        if (!_canSaveOver)
        {
            Logger.Warning("Not saving the new shortcut name: {Path} was not loaded cleanly", _store.FilePath);
            return;
        }

        try
        {
            _store.Save(updated);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Logger.Warning(ex, "Could not save {Path}; the new shortcut name is kept in memory only", _store.FilePath);
        }
    }

    private static GridRect CellUnderCursor(DesktopSnapshot? snapshot)
    {
        (int X, int Y)? cursor = CursorPosition.TryGet();
        if (cursor is null)
        {
            Logger.Warning("GetCursorPos failed; anchoring to the primary monitor origin");
        }

        (int x, int y) = cursor ?? (0, 0);
        if (snapshot is not null)
        {
            return AnchorCell.AroundPoint(x, y, snapshot.CellSize.Width, snapshot.CellSize.Height);
        }

        double size = AnchorCell.FallbackSize(MonitorInfo.FromPoint(x, y).Scale);
        return AnchorCell.AroundPoint(x, y, size, size);
    }

    /// <remarks>
    /// <para>The folder as it is now: it may have been renamed (new storage directory) since the panel opened.</para>
    /// <para>Resolved on each launch, not cached: the user can move Documents at any time (R9).</para>
    /// <para>The user said no to UAC: nothing to report.</para>
    /// </remarks>
    private bool Launch(Guid folderId, FolderItem item)
    {
        if (Volatile.Read(ref _document).FindFolder(folderId) is not { } folder)
        {
            return false;
        }

        string storage;
        AppLaunchResult outcome;
        int error;
        try
        {
            storage = Path.Combine(StorageRoot, StorageFolderName.Of(folder));
            outcome = _launcher.TryLaunch(item, storage, out error);
        }
        catch (Exception ex) when (ex is ExternalException or IOException or UnauthorizedAccessException)
        {
            Logger.Error(ex, "Launching {Item} from {Folder} failed", item.DisplayName, folder.Name);
            RaiseNotice($"No se pudo abrir \"{item.DisplayName}\". Revisa el log de Tukifold.");
            return false;
        }

        switch (outcome)
        {
            case AppLaunchResult.Started:
                return true;
            case AppLaunchResult.Cancelled:
                Logger.Information("Launch of {Item} from {Folder} cancelled by the user", item.DisplayName, folder.Name);
                return false;
            case AppLaunchResult.NotFound:
                Logger.Warning("Could not launch {Item} ({Kind}) from {Folder}: target not found, error {Error}", item.DisplayName, item.Kind, folder.Name, error);
                RaiseNotice(item.Kind == FolderItemKind.Packaged
                    ? $"No se pudo abrir \"{item.DisplayName}\": la app ya no está instalada."
                    : $"No se pudo abrir \"{item.DisplayName}\": su acceso directo ya no está en {storage} o apunta a algo que no existe.");
                return false;
            default:
                Logger.Warning("Could not launch {Item} ({Kind}) from {Folder}: Win32 error {Error}", item.DisplayName, item.Kind, folder.Name, error);
                RaiseNotice($"Windows no pudo abrir \"{item.DisplayName}\" (error {error}). Prueba a abrir el acceso directo desde {storage}.");
                return false;
        }
    }
}
