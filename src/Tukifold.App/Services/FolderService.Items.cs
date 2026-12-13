using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using Tukifold.App.Panel;
using Tukifold.Core.Layout;
using Tukifold.Core.Models;
using Tukifold.Core.Persistence;
using Tukifold.Shell.Icons;
using Tukifold.Shell.Launch;
using Tukifold.Shell.Shortcuts;

namespace Tukifold.App.Services;

/// <summary>Outcome of adding one dropped shortcut. Every value except <see cref="Added"/> is also the IPC error string.</summary>
internal enum AddShortcutStatus
{
    Added,

    /// <summary>No folder with that id (R14).</summary>
    UnknownFolder,

    /// <summary>Not a real, regular <c>.lnk</c>/<c>.url</c> file: missing, a directory, a link, too big or unreadable (R14).</summary>
    NotAShortcut,

    /// <summary>The <c>.lnk</c> of a Tukifold folder: folders inside folders are out of scope for v1.0.</summary>
    NestedFolder,

    /// <summary>Already under <c>Documents\Tukifold</c>, i.e. already an item of some folder.</summary>
    AlreadyInFolder,

    /// <summary><c>folders.json</c> was not loaded cleanly and must not be overwritten (ADR 0008).</summary>
    DocumentReadOnly,

    /// <summary>The desktop, Documents or the storage directory could not be resolved or created.</summary>
    StorageUnavailable,

    /// <summary>Moving or copying the file failed; nothing changed.</summary>
    MoveFailed,

    /// <summary>Saving <c>folders.json</c> failed; the move or copy was undone.</summary>
    SaveFailed,
}

internal sealed partial class FolderService
{
    /// <remarks>
    /// A move reported by Explorer may complete after DoDragDrop returns; one late look is enough to notice it.
    /// </remarks>
    private static readonly TimeSpan DragOutRecheckDelay = TimeSpan.FromSeconds(2);

    /// <summary>Longer than the gap between two requests of one launcher drop, short enough to feel immediate.</summary>
    private static readonly TimeSpan DropNoticeDelay = TimeSpan.FromMilliseconds(500);

    private readonly HashSet<Guid> _iconRefreshQueued = [];
    private readonly List<string> _publicCopies = [];
    private readonly List<AddShortcutStatus> _launcherDropResults = [];
    private DispatcherTimer? _dropNoticeTimer;
    private bool _panelRefreshQueued;

    /// <summary>
    /// Adds a dropped shortcut to a folder (RF-08). The one path for both the launcher (IPC <c>add</c>) and a drop on
    /// the open panel. <paramref name="rawPath"/> is untrusted (R14). From the user's desktop the file is moved; from
    /// the public desktop (R10) or anywhere else it is copied, so nothing of the user's is ever deleted (ADR 0008).
    /// </summary>
    /// <remarks>
    /// <para>.url files are not shell links and cannot be folder shortcuts.</para>
    /// <para>Names of items whose file is missing stay reserved: two items must never point at one file.</para>
    /// </remarks>
    public AddShortcutStatus AddShortcut(Guid folderId, string rawPath)
    {
        if (!_canSaveOver)
        {
            Logger.Warning("Refusing to add {Path}: {Store} was not loaded cleanly", rawPath, _store.FilePath);
            return AddShortcutStatus.DocumentReadOnly;
        }

        FolderDocument document = Volatile.Read(ref _document);
        if (document.FindFolder(folderId) is not { } folder)
        {
            Logger.Warning("Add to unknown folder {FolderId}", folderId);
            return AddShortcutStatus.UnknownFolder;
        }

        if (NormalizeDroppedPath(rawPath) is not { } fullPath || !IsRegularShortcutFile(fullPath))
        {
            Logger.Warning("Add to {Folder}: {Path} is not a regular .lnk/.url file", folder.Name, rawPath);
            return AddShortcutStatus.NotAShortcut;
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
            return AddShortcutStatus.StorageUnavailable;
        }

        if (ShortcutDrop.IsInsideStorage(fullPath, storageRoot))
        {
            Logger.Warning("Add to {Folder}: {Path} is already in a Tukifold folder", folder.Name, fullPath);
            return AddShortcutStatus.AlreadyInFolder;
        }

        if (fullPath.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
        {
            switch (ReadFolderId(fullPath))
            {
                case null:
                    Logger.Warning("Add to {Folder}: {Path} is not a readable shell link", folder.Name, fullPath);
                    return AddShortcutStatus.NotAShortcut;
                case { } id when id != Guid.Empty:
                    Logger.Warning("Add to {Folder}: {Path} is the shortcut of folder {Nested}", folder.Name, fullPath, id);
                    return AddShortcutStatus.NestedFolder;
            }
        }

        ShortcutOrigin origin = ShortcutDrop.ClassifyOrigin(fullPath, desktop, TryResolvePublicDesktop());
        string storagePath = Path.Combine(storageRoot, StorageFolderName.Of(folder));
        try
        {
            Directory.CreateDirectory(storagePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logger.Error(ex, "Could not create the storage directory {Path}", storagePath);
            return AddShortcutStatus.StorageUnavailable;
        }

        HashSet<string> used = new(
            folder.Items.Where(static i => i.StoredPath is not null).Select(static i => i.StoredPath!),
            StringComparer.OrdinalIgnoreCase);

        string storedName;
        try
        {
            storedName = ShortcutDrop.ChooseStoredFileName(
                Path.GetFileName(fullPath),
                candidate => used.Contains(candidate) || Path.Exists(Path.Combine(storagePath, candidate)));
        }
        catch (InvalidOperationException ex)
        {
            Logger.Error(ex, "No free name in {Storage} for {Path}", storagePath, fullPath);
            return AddShortcutStatus.MoveFailed;
        }

        string destination = Path.Combine(storagePath, storedName);
        bool move = ShortcutDrop.ShouldMove(origin);
        FolderItem item = new()
        {
            Id = FolderItemIds.Create(folder.Items.Select(static i => i.Id), Guid.NewGuid),
            Kind = FolderItemKind.Win32,
            DisplayName = ShortcutDrop.DisplayNameOf(fullPath),
            StoredPath = storedName,
        };
        Folder updatedFolder = folder with { Items = [.. folder.Items, item] };
        FolderDocument updated = Replace(document, updatedFolder);

        StoredFileTransferResult transfer = StoredFileTransfer.Run(
            fullPath,
            destination,
            move,
            () => TrySave(updated, $"adding {fullPath} to folder {folder.Id}"),
            out Exception? failure);
        switch (transfer)
        {
            case StoredFileTransferResult.TransferFailed:
                Logger.Error(failure, "Could not {Operation} {Path} to {Destination}", move ? "move" : "copy", fullPath, destination);
                return AddShortcutStatus.MoveFailed;
            case StoredFileTransferResult.SaveFailedUndone:
                return AddShortcutStatus.SaveFailed;
            case StoredFileTransferResult.SaveFailedKept:
                Logger.Error(failure, "Undo failed; {Destination} is listed in folder {FolderId} in memory only", destination, folderId);
                SetDocument(updated);
                AfterItemsChanged(folder, updatedFolder);
                return AddShortcutStatus.SaveFailed;
        }

        SetDocument(updated);
        Logger.Information(
            "{Operation} {Path} into folder {Folder} as {Stored} (origin {Origin})",
            move ? "Moved" : "Copied",
            fullPath,
            folder.Name,
            storedName,
            origin);
        AfterItemsChanged(folder, updatedFolder);

        if (move)
        {
            ShellNotify.ItemRemoved(fullPath);
        }

        if (origin == ShortcutOrigin.PublicDesktop)
        {
            QueuePublicCopyNotice(item.DisplayName);
        }

        return AddShortcutStatus.Added;
    }

    /// <summary>Files dropped on the open panel. Same validation as the IPC path; one notice for whatever was refused.</summary>
    private void AddDroppedFiles(Guid folderId, IReadOnlyList<string> paths)
    {
        List<AddShortcutStatus> refused = new();
        foreach (string path in paths)
        {
            AddShortcutStatus status = AddShortcut(folderId, path);
            if (status != AddShortcutStatus.Added)
            {
                refused.Add(status);
            }
        }

        if (refused.Count > 0)
        {
            RaiseNotice(DescribeRefusedDrop(refused, paths.Count));
        }
    }

    /// <summary>Moves an item to another position of its folder (RF-10).</summary>
    private void MoveItem(Guid folderId, string itemId, int newIndex)
    {
        FolderDocument document = Volatile.Read(ref _document);
        if (document.FindFolder(folderId) is not { } folder)
        {
            return;
        }

        int from = folder.Items.ToList().FindIndex(i => string.Equals(i.Id, itemId, StringComparison.Ordinal));
        int to = Math.Clamp(newIndex, 0, folder.Items.Count - 1);
        if (from < 0 || from == to)
        {
            return;
        }

        if (!_canSaveOver)
        {
            RaiseNotice("folders.json no se pudo leer correctamente y no se va a sobrescribir; el orden no cambió.");
            return;
        }

        Folder reordered = folder with { Items = PanelReorder.Move(folder.Items, from, to) };
        FolderDocument updated = Replace(document, reordered);
        if (!TrySave(updated, $"reordering folder {folderId}"))
        {
            RaiseNotice("No se pudo guardar el nuevo orden de la carpeta. Revisa el log de Tukifold.");
            return;
        }

        SetDocument(updated);
        Logger.Information("Folder {Folder}: moved item {Item} from {From} to {To}", folder.Name, itemId, from, to);
        AfterItemsChanged(folder, reordered);
    }

    /// <summary>The stored file a Win32 item may be dragged out as, or <see langword="null"/> (Store app, or file missing).</summary>
    private string? StoredFileOf(Guid folderId, FolderItem item)
    {
        if (item.Kind != FolderItemKind.Win32 || Volatile.Read(ref _document).FindFolder(folderId) is not { } folder)
        {
            return null;
        }

        try
        {
            return AppLauncher.TryResolveParsingName(item, Path.Combine(StorageRoot, StorageFolderName.Of(folder)));
        }
        catch (ExternalException ex)
        {
            Logger.Warning(ex, "Could not resolve Documents for folder {FolderId}", folderId);
            return null;
        }
    }

    /// <summary>
    /// After an item was dragged out (RF-09). The drop target decides what happened, so the file system is the judge:
    /// only when the stored file is really gone is the item removed. If it is still there the item stays, whatever
    /// effect was reported, so a drag can never lose a shortcut (ADR 0008).
    /// </summary>
    /// <remarks>
    /// <para>The target may finish the move on its own thread; look once more instead of polling.</para>
    /// <para>The file now lives wherever the user dropped it; the document has to say so even if it cannot be saved now.</para>
    /// </remarks>
    private void CompleteDragOut(Guid folderId, string itemId, string storedPath, DragDropEffects effect, bool isRecheck = false)
    {
        if (File.Exists(storedPath))
        {
            if (effect.HasFlag(DragDropEffects.Move) && !isRecheck)
            {
                Logger.Information("Drag out of {Item} reported Move but the file is still stored; checking again shortly", itemId);
                DispatcherTimer timer = new(DispatcherPriority.Background, _dispatcher) { Interval = DragOutRecheckDelay };
                timer.Tick += (_, _) =>
                {
                    timer.Stop();
                    CompleteDragOut(folderId, itemId, storedPath, effect, isRecheck: true);
                };
                timer.Start();
            }
            else
            {
                Logger.Information("Drag out of {Item} ended with {Effect}; the file is still stored, keeping the item", itemId, effect);
            }

            return;
        }

        FolderDocument document = Volatile.Read(ref _document);
        if (document.FindFolder(folderId) is not { } folder ||
            !folder.Items.Any(i => string.Equals(i.Id, itemId, StringComparison.Ordinal)))
        {
            return;
        }

        Folder remaining = folder with { Items = folder.Items.Where(i => !string.Equals(i.Id, itemId, StringComparison.Ordinal)).ToArray() };
        FolderDocument updated = Replace(document, remaining);

        if (!_canSaveOver)
        {
            Logger.Warning("Item {Item} left folder {Folder}; not saving because {Store} was not loaded cleanly", itemId, folder.Name, _store.FilePath);
        }
        else
        {
            TrySave(updated, $"removing dragged-out item {itemId}");
        }

        SetDocument(updated);
        Logger.Information("Item {Item} was dragged out of folder {Folder} ({Effect})", itemId, folder.Name, effect);
        AfterItemsChanged(folder, remaining);
    }

    /// <summary>Recomposes the icon if its first four items changed (RF-02) and refreshes the open panel.</summary>
    private void AfterItemsChanged(Folder before, Folder after)
    {
        if (!string.Equals(_icons.IconPathFor(before), _icons.IconPathFor(after), StringComparison.OrdinalIgnoreCase))
        {
            QueueIconRefresh(after.Id);
        }

        QueuePanelRefresh(after.Id);
    }

    /// <summary>
    /// Coalesced per folder: a drop of 30 shortcuts changes the first four items several times, but the icon is only
    /// composed once the burst is over (Background priority runs after the pending requests).
    /// </summary>
    private void QueueIconRefresh(Guid folderId)
    {
        if (_iconRefreshQueued.Add(folderId))
        {
            _dispatcher.InvokeAsync(() => RefreshIconAsync(folderId), DispatcherPriority.Background);
        }
    }

    /// <remarks>
    /// <para>Removed first: a change during the await below queues another run instead of being lost.</para>
    /// <para>Deleted while composing; nothing points at the new file.</para>
    /// <para>Changed again while composing; that change queued its own refresh, which also cleans this file up.</para>
    /// <para>async void-like: nothing awaits this, so every failure ends here. The icon is only cosmetic.</para>
    /// </remarks>
    private async Task RefreshIconAsync(Guid folderId)
    {
        _iconRefreshQueued.Remove(folderId);
        try
        {
            if (Volatile.Read(ref _document).FindFolder(folderId) is not { } folder)
            {
                return;
            }

            string expected = _icons.IconPathFor(folder);
            string? iconPath = File.Exists(expected) ? expected : await _icons.ComposeAsync(folder, StorageDirectoryPathOf(folder));
            if (iconPath is null)
            {
                return;
            }

            Folder? current = Volatile.Read(ref _document).FindFolder(folderId);
            if (current is null)
            {
                TryDeleteFile(iconPath);
                return;
            }

            if (!string.Equals(_icons.IconPathFor(current), iconPath, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            string desktop = KnownFolders.Desktop;
            if (LocateShortcut(current, desktop, () => ScanDesktop(desktop)) is { } lnk)
            {
                ApplyIcon(lnk, iconPath, folderId);
            }
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Refreshing the icon of folder {FolderId} failed", folderId);
        }
    }

    private void QueuePanelRefresh(Guid folderId)
    {
        if (_panel?.FolderId != folderId || _panelRefreshQueued)
        {
            return;
        }

        _panelRefreshQueued = true;
        _dispatcher.BeginInvoke(
            () =>
            {
                _panelRefreshQueued = false;
                RefreshPanel();
            },
            DispatcherPriority.Background);
    }

    /// <remarks>The content is rebuilt; PanelWindow.Update keeps the keyboard focus on the same app (or position).</remarks>
    private void RefreshPanel()
    {
        PanelWindow? panel = _panel;
        if (panel is null)
        {
            return;
        }

        if (Volatile.Read(ref _document).FindFolder(panel.FolderId) is not { } folder)
        {
            ClosePanel();
            return;
        }

        (PanelViewModel viewModel, GridRect bounds) = BuildPanel(folder, "Refreshing");
        panel.Update(viewModel, bounds);
    }

    private void QueuePublicCopyNotice(string displayName)
    {
        _publicCopies.Add(displayName);
        RestartDropNoticeTimer();
    }

    /// <summary>
    /// A shortcut dropped on the folder's <c>.lnk</c>, through the launcher. Same as <see cref="AddShortcut"/>, but a
    /// refusal is also told to the user: nobody is looking at the launcher, so a log line alone would be silent (#15).
    /// </summary>
    /// <remarks>A multi-file drop arrives as several requests; their results are summed into one notice.</remarks>
    public AddShortcutStatus AddShortcutFromLauncher(Guid folderId, string rawPath)
    {
        AddShortcutStatus status = AddShortcut(folderId, rawPath);
        _launcherDropResults.Add(status);
        RestartDropNoticeTimer();
        return status;
    }

    /// <summary>
    /// One notice per drop, not per file. The launcher sends a multi-file drop one request at a time and waits for each
    /// reply, so the UI thread goes idle between files: a flush at <see cref="DispatcherPriority.ApplicationIdle"/> fired
    /// after every file. The notices go out once no result has arrived for <see cref="DropNoticeDelay"/>.
    /// </summary>
    /// <remarks>A one-shot timer restarted per result, stopped when it fires: no polling at rest (RNF-03).</remarks>
    private void RestartDropNoticeTimer()
    {
        if (_dropNoticeTimer is null)
        {
            _dropNoticeTimer = new DispatcherTimer(DispatcherPriority.Background, _dispatcher) { Interval = DropNoticeDelay };
            _dropNoticeTimer.Tick += (_, _) => FlushDropNotices();
        }

        _dropNoticeTimer.Stop();
        _dropNoticeTimer.Start();
    }

    private void FlushDropNotices()
    {
        _dropNoticeTimer?.Stop();

        if (_publicCopies.Count > 0)
        {
            string[] names = _publicCopies.ToArray();
            _publicCopies.Clear();
            RaiseNotice(names.Length == 1
                ? $"\"{names[0]}\" está en el escritorio público, que comparten todos los usuarios: se copió a la carpeta y el original sigue en el escritorio. Quitarlo de ahí requiere permisos de administrador."
                : $"{names.Length} accesos estaban en el escritorio público, que comparten todos los usuarios: se copiaron a la carpeta y los originales siguen en el escritorio. Quitarlos de ahí requiere permisos de administrador.");
        }

        List<AddShortcutStatus> refused = _launcherDropResults.Where(s => s != AddShortcutStatus.Added).ToList();
        int total = _launcherDropResults.Count;
        _launcherDropResults.Clear();
        if (refused.Count > 0)
        {
            RaiseNotice(DescribeRefusedDrop(refused, total));
        }
    }

    /// <summary>The folder <c>.lnk</c> was opened but its id is not in <c>folders.json</c> (#15).</summary>
    public void NotifyUnknownFolder()
    {
        RaiseNotice(_canSaveOver
            ? "Esta carpeta ya no existe en Tukifold. Importa tu configuración en Ajustes > Datos o borra el acceso del escritorio."
            : "folders.json no se pudo leer, así que las carpetas no se pueden abrir. Abre Ajustes de Tukifold para recuperarlo.");
    }

    private void RaiseNotice(string message) => NoticeRaised?.Invoke(this, message);

    private static string DescribeRefusedDrop(IReadOnlyList<AddShortcutStatus> refused, int total)
    {
        string reason = refused.Distinct().Count() == 1
            ? refused[0] switch
            {
                AddShortcutStatus.NestedFolder => "no se puede meter una carpeta de Tukifold dentro de otra.",
                AddShortcutStatus.AlreadyInFolder => "ya están dentro de una carpeta de Tukifold.",
                AddShortcutStatus.NotAShortcut => "solo se aceptan accesos directos (.lnk o .url).",
                AddShortcutStatus.DocumentReadOnly => "folders.json no se pudo leer correctamente y no se va a sobrescribir.",
                _ => "no se pudieron mover o guardar. Revisa el log de Tukifold.",
            }
            : "revisa el log de Tukifold para ver el motivo de cada uno.";

        return refused.Count == 1 && total == 1
            ? $"No se agregó el elemento: {reason}"
            : $"No se agregaron {refused.Count} de {total} elementos: {reason}";
    }

    /// <summary>Full, normalized path, or <see langword="null"/> if it is not shaped like a shortcut path (R14).</summary>
    private static string? NormalizeDroppedPath(string? rawPath)
    {
        if (string.IsNullOrWhiteSpace(rawPath))
        {
            return null;
        }

        try
        {
            string full = Path.GetFullPath(rawPath);
            return ShortcutDrop.IsAcceptablePath(full) ? full : null;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    /// <summary>
    /// A real file on disk: not a directory or device, not a symbolic link or junction, and small like a shortcut.
    /// </summary>
    /// <remarks>
    /// Symbolic links and junctions could point anywhere, so they are refused. Other reparse points are allowed:
    /// with OneDrive Files On-Demand every file of a desktop in OneDrive is one (R9).
    /// shortcut: other non-link reparse tags (dedup, WIM) are treated as regular files; filter them by tag if a
    /// user ever hits one that misbehaves.
    /// </remarks>
    private static bool IsRegularShortcutFile(string fullPath)
    {
        try
        {
            FileAttributes attributes = File.GetAttributes(fullPath);
            if ((attributes & (FileAttributes.Directory | FileAttributes.Device)) != 0)
            {
                return false;
            }

            FileInfo info = new(fullPath);

            if ((attributes & FileAttributes.ReparsePoint) != 0 && info.LinkTarget is not null)
            {
                return false;
            }

            return info.Length <= ShortcutDrop.MaxShortcutBytes;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>
    /// <see cref="Guid.Empty"/> for an ordinary shell link, the folder id for a Tukifold folder <c>.lnk</c>, and
    /// <see langword="null"/> if the file is not a readable shell link.
    /// </summary>
    private Guid? ReadFolderId(string lnkPath)
    {
        try
        {
            return ShortcutService.TryGetFolderId(_shortcuts.Read(lnkPath)) ?? Guid.Empty;
        }
        catch (Exception ex) when (ex is ExternalException or IOException or UnauthorizedAccessException or InvalidCastException)
        {
            Logger.Warning(ex, "Could not read {Path} as a shell link", lnkPath);
            return null;
        }
    }

    /// <remarks>Unknown public desktop: everything that is not the user's desktop is copied, which is the safe side.</remarks>
    private static string? TryResolvePublicDesktop()
    {
        try
        {
            return KnownFolders.PublicDesktop;
        }
        catch (ExternalException ex)
        {
            Logger.Warning(ex, "Could not resolve the public desktop");
            return null;
        }
    }

    private bool TrySave(FolderDocument document, string what)
    {
        try
        {
            _store.Save(document);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Logger.Error(ex, "Could not save {Path} after {What}", _store.FilePath, what);
            return false;
        }
    }
}
