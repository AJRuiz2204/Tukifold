namespace Tukifold.Core.Persistence;

/// <summary>Outcome of <see cref="StoredFileTransfer.Run"/>.</summary>
public enum StoredFileTransferResult
{
    /// <summary>The file is in storage and the document was saved.</summary>
    Saved,

    /// <summary>The move or copy failed; nothing changed on disk.</summary>
    TransferFailed,

    /// <summary>The save failed and the disk is back to how it was.</summary>
    SaveFailedUndone,

    /// <summary>The save failed and so did the undo: the file stays in storage, so it is not lost.</summary>
    SaveFailedKept,
}

/// <summary>
/// Puts a user's shortcut into a folder's storage directory, then saves <c>folders.json</c>; if the save fails, leaves
/// the disk as it was. This is the sequence that keeps the user's shortcuts safe (ADR 0008).
/// </summary>
/// <remarks>
/// <c>overwrite: false</c> everywhere: the destination name was just checked, and a file that appeared since then is the
/// user's. A failed save moves the file back to <c>source</c>; a copy is deleted instead, because it is a file this call
/// created a moment ago, so deleting it loses nothing.
/// </remarks>
public static class StoredFileTransfer
{
    /// <param name="source">The user's file.</param>
    /// <param name="destination">Free path in the storage directory.</param>
    /// <param name="move"><see langword="true"/> to move (user desktop), <see langword="false"/> to copy (public desktop, R10).</param>
    /// <param name="save">Saves the document that lists the file; <see langword="false"/> if it could not.</param>
    /// <param name="failure">The exception of the failed transfer or undo, for the log.</param>
    public static StoredFileTransferResult Run(string source, string destination, bool move, Func<bool> save, out Exception? failure)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(save);

        failure = null;
        try
        {
            if (move)
            {
                File.Move(source, destination, overwrite: false);
            }
            else
            {
                File.Copy(source, destination, overwrite: false);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            failure = ex;
            return StoredFileTransferResult.TransferFailed;
        }

        if (save())
        {
            return StoredFileTransferResult.Saved;
        }

        try
        {
            if (move)
            {
                File.Move(destination, source, overwrite: false);
            }
            else
            {
                File.Delete(destination);
            }

            return StoredFileTransferResult.SaveFailedUndone;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            failure = ex;
            return StoredFileTransferResult.SaveFailedKept;
        }
    }
}
