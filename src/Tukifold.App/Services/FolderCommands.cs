using System.Windows;
using Tukifold.App.Dialogs;
using Tukifold.Core.Models;
using Serilog;

namespace Tukifold.App.Services;

/// <summary>
/// The interactive folder operations shared by the tray menu and the Settings window: ask, confirm, run, report.
/// Every exception is caught and reported, so a tray click or a button never reaches the dispatcher with one.
/// </summary>
internal sealed class FolderCommands
{
    private static readonly ILogger Logger = Log.ForContext<FolderCommands>();

    private readonly FolderService _folders;

    public FolderCommands(FolderService folders) => _folders = folders;

    /// <remarks>async void: click handlers; every exception is caught so none reaches the dispatcher.</remarks>
    public async void CreateFolder(Window? owner = null)
    {
        if (FolderNameDialog.Ask("Nueva carpeta", owner: owner) is not { } name)
        {
            return;
        }

        try
        {
            MessageDialogs.ShowResult(await _folders.CreateFolderAsync(name), owner);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Creating folder {Name} failed", name);
            MessageDialogs.ShowResult(FolderOperationResult.Failed($"No se pudo crear la carpeta:\n{ex.Message}"), owner);
        }
    }

    public void RenameFolder(Guid folderId, Window? owner = null)
    {
        Folder? folder = _folders.Folders.FirstOrDefault(f => f.Id == folderId);
        if (folder is null || FolderNameDialog.Ask("Renombrar carpeta", folder.Name, owner) is not { } name)
        {
            return;
        }

        try
        {
            MessageDialogs.ShowResult(_folders.RenameFolder(folderId, name), owner);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Renaming folder {FolderId} failed", folderId);
            MessageDialogs.ShowResult(FolderOperationResult.Failed($"No se pudo renombrar la carpeta:\n{ex.Message}"), owner);
        }
    }

    public void DeleteFolder(Guid folderId, Window? owner = null)
    {
        Folder? folder = _folders.Folders.FirstOrDefault(f => f.Id == folderId);
        if (folder is null)
        {
            return;
        }

        bool confirmed = MessageDialogs.Confirm(
            $"¿Eliminar la carpeta \"{folder.Name}\"?\n\n" +
            $"Los accesos directos que contiene ({folder.Items.Count}) vuelven a tu escritorio; no se borra ninguno. " +
            "Después se quita del escritorio el acceso de la carpeta.",
            owner);
        if (!confirmed)
        {
            return;
        }

        try
        {
            MessageDialogs.ShowResult(_folders.DeleteFolder(folderId), owner);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Deleting folder {FolderId} failed", folderId);
            MessageDialogs.ShowResult(FolderOperationResult.Failed($"No se pudo eliminar la carpeta:\n{ex.Message}"), owner);
        }
    }

    public void RestoreDesktop(Window? owner = null)
    {
        IReadOnlyList<Folder> folders = _folders.Folders;
        bool confirmed = MessageDialogs.Confirm(
            "¿Restaurar el escritorio?\n\n" +
            $"Se quitan todas las carpetas de Tukifold ({folders.Count}) y sus accesos directos ({folders.Sum(f => f.Items.Count)}) vuelven a tu escritorio. " +
            "No se borra ningún acceso directo.\n\n" +
            "Hazlo antes de desinstalar Tukifold: Windows no avisa a la app al desinstalarla.",
            owner);
        if (!confirmed)
        {
            return;
        }

        try
        {
            MessageDialogs.ShowResult(_folders.RestoreDesktop(), owner);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Restoring the desktop failed");
            MessageDialogs.ShowResult(FolderOperationResult.Failed($"No se pudo restaurar el escritorio:\n{ex.Message}"), owner);
        }
    }
}
