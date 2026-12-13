using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Tukifold.Core.Models;
using Tukifold.Shell.Icons;
using Tukifold.Shell.Launch;
using Tukifold.Shell.Shortcuts;

namespace Tukifold.App.Services;

internal sealed partial class FolderService
{
    /// <summary>
    /// Deletes a folder: its items go back to the user's desktop, then its <c>.lnk</c>, icon and entry are removed
    /// (R11). If any stored shortcut cannot be moved back, the folder stays with those items and nothing is deleted.
    /// </summary>
    public FolderOperationResult DeleteFolder(Guid folderId)
    {
        if (RefuseUnsafeSave() is { } refused)
        {
            return refused;
        }

        FolderRestoreOutcome outcome = RestoreFolder(folderId);
        return Describe(outcome.Tally, outcome.Removed ? 1 : 0, outcome.Removed ? 0 : 1, outcome.Problem is null ? [] : [outcome.Problem]);
    }

    /// <summary>
    /// "Restaurar escritorio": deletes every folder as <see cref="DeleteFolder"/> does. MSIX has no uninstall hook and
    /// leaves desktop shortcuts behind, so this is how a user undoes Tukifold before uninstalling it (R11).
    /// </summary>
    public FolderOperationResult RestoreDesktop()
    {
        if (RefuseUnsafeSave() is { } refused)
        {
            return refused;
        }

        RestoreTally tally = new();
        int removed = 0, kept = 0;
        List<string> problems = new();
        foreach (Guid folderId in Folders.Select(static f => f.Id).ToArray())
        {
            FolderRestoreOutcome outcome = RestoreFolder(folderId);
            tally += outcome.Tally;
            if (outcome.Removed)
            {
                removed++;
            }
            else
            {
                kept++;
            }

            if (outcome.Problem is not null)
            {
                problems.Add(outcome.Problem);
            }
        }

        Logger.Information("Desktop restored: {Removed} folder(s) removed, {Kept} kept, {Tally}", removed, kept, tally);
        return removed + kept == 0
            ? FolderOperationResult.SucceededWithReport("No hay carpetas de Tukifold que restaurar.")
            : Describe(tally, removed, kept, problems);
    }

    private sealed record FolderRestoreOutcome(RestoreTally Tally, bool Removed, string? Problem);

    /// <remarks>
    /// <para>What reached the desktop leaves the folder; what did not stays in it, so nothing is listed twice or lost.</para>
    /// <para>Everything is back on the desktop already. Keep the (now empty) folder so its .lnk still opens to a
    /// document that agrees with the disk.</para>
    /// <para>Only a .lnk that carries this folder's GUID is Tukifold's; a user's file with the same name is not (R12).</para>
    /// <para>Only if empty: copies kept from the public desktop, or anything the user put there, stay (ADR 0008).</para>
    /// </remarks>
    private FolderRestoreOutcome RestoreFolder(Guid folderId)
    {
        FolderDocument document = Volatile.Read(ref _document);
        if (document.FindFolder(folderId) is not { } folder)
        {
            return new(new RestoreTally(), false, "La carpeta ya no existe. Usa \"Recargar carpetas\" si editaste folders.json.");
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
            return new(new RestoreTally(), false, "No se pudo encontrar el escritorio o la carpeta Documentos.");
        }

        if (_panel?.FolderId == folderId)
        {
            ClosePanel();
        }

        string? publicDesktop = TryResolvePublicDesktop();
        string storagePath = Path.Combine(storageRoot, StorageFolderName.Of(folder));
        IReadOnlyList<RestoreStep> steps = RestorePlanner.Plan(
            folder,
            stored => File.Exists(Path.Combine(storagePath, stored)),
            item => IsUnchangedPublicCopy(item, storagePath, publicDesktop),
            name => Path.Exists(Path.Combine(desktop, name)));

        bool[] succeeded = new bool[steps.Count];
        for (int i = 0; i < steps.Count; i++)
        {
            succeeded[i] = Run(steps[i], storagePath, desktop);
        }

        RestoreResult result = RestorePlanner.Evaluate(steps, succeeded);
        Logger.Information("Folder {Folder} ({FolderId}) restore: {Tally}", folder.Name, folderId, result.Tally);

        if (!result.CanRemoveFolder)
        {
            Folder kept = folder with { Items = result.RemainingItems };
            FolderDocument withKept = Replace(document, kept);
            if (!TrySave(withKept, $"partially restoring folder {folderId}"))
            {
                Logger.Warning("Folder {FolderId} keeps {Count} item(s) in memory only until the next save", folderId, kept.Items.Count);
            }

            SetDocument(withKept);
            AfterItemsChanged(folder, kept);
            return new(result.Tally, false, null);
        }

        FolderDocument withoutFolder = document with { Folders = document.Folders.Where(f => f.Id != folderId).ToArray() };
        if (!TrySave(withoutFolder, $"deleting folder {folderId}"))
        {
            Folder emptied = folder with { Items = result.RemainingItems };
            SetDocument(Replace(document, emptied));
            AfterItemsChanged(folder, emptied);
            return new(result.Tally, false, $"No se pudo guardar folders.json, así que la carpeta \"{folder.Name}\" quedó vacía pero no se eliminó.");
        }

        SetDocument(withoutFolder);
        Logger.Information("Folder {Folder} ({FolderId}) deleted", folder.Name, folderId);

        string? problem = null;
        if (LocateShortcut(folder, desktop, () => ScanDesktop(desktop)) is { } lnk)
        {
            if (ReadFolderId(lnk) == folderId)
            {
                TryDeleteFile(lnk);
                if (File.Exists(lnk))
                {
                    problem = $"No se pudo quitar \"{Path.GetFileName(lnk)}\" del escritorio; puedes borrarlo a mano, ya no abre nada.";
                }
            }
            else
            {
                Logger.Warning("{Shortcut} does not carry folder {FolderId}; leaving it alone", lnk, folderId);
            }
        }

        _icons.DeleteStale(folderId, keepPath: null);

        TryDeleteEmptyDirectory(storagePath);
        return new(result.Tally, true, problem);
    }

    private bool Run(RestoreStep step, string storagePath, string desktop)
    {
        switch (step.Action)
        {
            case RestoreAction.MoveToDesktop:
                string source = Path.Combine(storagePath, step.SourceFileName!);
                string target = Path.Combine(desktop, step.TargetFileName!);
                try
                {
                    File.Move(source, target, overwrite: false);
                    ShellNotify.ItemCreated(target);
                    Logger.Information("Restored {Source} to {Target}", source, target);
                    return true;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Logger.Error(ex, "Could not move {Source} back to {Target}", source, target);
                    return false;
                }

            case RestoreAction.CreateAppLink:
                string link = Path.Combine(desktop, step.TargetFileName!);
                if (AppLauncher.TryResolveParsingName(step.Item, null) is not { } parsingName)
                {
                    Logger.Warning("Store item {Item} has no valid AUMID; no desktop link", step.Item.DisplayName);
                    return false;
                }

                try
                {
                    _shortcuts.CreateAppsFolderShortcut(link, parsingName, step.Item.DisplayName);
                    Logger.Information("Created {Link} for Store app {Aumid}", link, step.Item.Aumid);
                    return true;
                }
                catch (Exception ex) when (ex is ExternalException or IOException or UnauthorizedAccessException
                                               or InvalidCastException or ArgumentException)
                {
                    Logger.Warning(ex, "Could not create a desktop link for Store app {Aumid}", step.Item.Aumid);
                    return false;
                }

            case RestoreAction.KeepInStorage:
                Logger.Information("{Item} is still on the public desktop; its copy stays in {Storage}", step.Item.DisplayName, storagePath);
                return true;

            default:
                Logger.Warning("Stored file {Stored} of {Item} is missing; nothing to restore", step.SourceFileName, step.Item.DisplayName);
                return true;
        }
    }

    /// <summary>
    /// Whether a Win32 item is a copy of a shortcut that is still, unchanged, on the public desktop (R10). Restoring it
    /// would put the same icon on the desktop twice; the copy is kept in storage instead of being deleted.
    /// </summary>
    private static bool IsUnchangedPublicCopy(FolderItem item, string storagePath, string? publicDesktop)
    {
        if (publicDesktop is null || item.StoredPath is not { Length: > 4 } stored)
        {
            return false;
        }

        try
        {
            FileInfo copy = new(Path.Combine(storagePath, stored));
            FileInfo original = new(Path.Combine(publicDesktop, item.DisplayName + stored[^4..]));
            if (!copy.Exists || !original.Exists || copy.Length != original.Length || copy.Length > ShortcutDrop.MaxShortcutBytes)
            {
                return false;
            }

            return File.ReadAllBytes(copy.FullName).AsSpan().SequenceEqual(File.ReadAllBytes(original.FullName));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    private static FolderOperationResult Describe(RestoreTally tally, int removed, int kept, IReadOnlyList<string> problems)
    {
        StringBuilder text = new();
        text.AppendLine(removed switch
        {
            0 => "No se eliminó ninguna carpeta.",
            1 => "Se eliminó 1 carpeta.",
            _ => $"Se eliminaron {removed} carpetas.",
        });

        if (tally.Moved > 0)
        {
            text.AppendLine($"Accesos devueltos al escritorio: {tally.Moved}.");
        }

        if (tally.LinksCreated > 0)
        {
            text.AppendLine($"Apps de Microsoft Store puestas en el escritorio: {tally.LinksCreated}.");
        }

        if (tally.KeptInStorage > 0)
        {
            text.AppendLine($"Accesos que siguen en el escritorio público (su copia queda en Documentos\\{AppPaths.ProductFolderName}): {tally.KeptInStorage}.");
        }

        if (tally.Missing > 0)
        {
            text.AppendLine($"Accesos que ya no estaban en Documentos\\{AppPaths.ProductFolderName}: {tally.Missing}.");
        }

        if (tally.MoveFailures > 0)
        {
            text.AppendLine($"Accesos que no se pudieron mover (¿abiertos o en uso?): {tally.MoveFailures}. Siguen en su carpeta, que no se eliminó; inténtalo de nuevo.");
        }

        if (tally.LinkFailures > 0)
        {
            text.AppendLine($"Apps de Microsoft Store sin acceso en el escritorio: {tally.LinkFailures}. Siguen instaladas; búscalas en Inicio.");
        }

        foreach (string problem in problems)
        {
            text.AppendLine(problem);
        }

        string message = text.ToString().TrimEnd();
        if (kept > 0 || tally.MoveFailures > 0 || problems.Count > 0)
        {
            return kept > 0 && removed == 0 && tally.Moved == 0 && tally.LinksCreated == 0
                ? FolderOperationResult.Failed(message)
                : FolderOperationResult.SucceededWithWarning(message);
        }

        return tally.LinkFailures > 0
            ? FolderOperationResult.SucceededWithWarning(message)
            : FolderOperationResult.SucceededWithReport(message);
    }
}
