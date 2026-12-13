namespace Tukifold.Core.Models;

/// <summary>What happens to one item when its folder is deleted or the desktop is restored (R11).</summary>
public enum RestoreAction
{
    /// <summary>Win32 item: its stored file is moved back to the user's desktop.</summary>
    MoveToDesktop,

    /// <summary>Packaged item: a new <c>.lnk</c> to <c>shell:AppsFolder\&lt;AUMID&gt;</c> is created on the desktop.</summary>
    CreateAppLink,

    /// <summary>
    /// Win32 item copied from the public desktop whose original is still there (R10): moving the copy back would show
    /// the same icon twice, so the copy stays in the storage directory. Nothing is deleted.
    /// </summary>
    KeepInStorage,

    /// <summary>Win32 item whose stored file no longer exists: there is nothing left to restore or to lose.</summary>
    Missing,
}

/// <param name="SourceFileName">Stored file name inside the storage directory (Win32 only).</param>
/// <param name="TargetFileName">Free file name on the desktop (<see cref="RestoreAction.MoveToDesktop"/>, <see cref="RestoreAction.CreateAppLink"/>).</param>
public sealed record RestoreStep(FolderItem Item, RestoreAction Action, string? SourceFileName, string? TargetFileName);

/// <summary>Counts for the message shown to the user after deleting folders or restoring the desktop.</summary>
public sealed record RestoreTally
{
    public int Moved { get; init; }
    public int LinksCreated { get; init; }
    public int KeptInStorage { get; init; }
    public int Missing { get; init; }

    /// <summary>Win32 files that could not be moved back. Any of these keeps the folder (ADR 0008).</summary>
    public int MoveFailures { get; init; }

    /// <summary>Store apps without a desktop link. The app is still installed, so these do not keep the folder.</summary>
    public int LinkFailures { get; init; }

    public static RestoreTally operator +(RestoreTally a, RestoreTally b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        return new RestoreTally
        {
            Moved = a.Moved + b.Moved,
            LinksCreated = a.LinksCreated + b.LinksCreated,
            KeptInStorage = a.KeptInStorage + b.KeptInStorage,
            Missing = a.Missing + b.Missing,
            MoveFailures = a.MoveFailures + b.MoveFailures,
            LinkFailures = a.LinkFailures + b.LinkFailures,
        };
    }
}

/// <summary>Result of running a plan: the items that must stay in the folder and whether the folder may go.</summary>
/// <param name="RemainingItems">Items whose restore failed, in their original order. The folder keeps them.</param>
/// <param name="CanRemoveFolder">
/// <see langword="true"/> only when every stored file reached the desktop (or never existed): deleting the folder then
/// loses nothing (ADR 0008).
/// </param>
public sealed record RestoreResult(IReadOnlyList<FolderItem> RemainingItems, RestoreTally Tally, bool CanRemoveFolder);

/// <summary>
/// Plans how a folder's items go back to the desktop. Pure: the App supplies what is on disk through callbacks, runs
/// the steps, and hands the per-step outcome to <see cref="Evaluate"/>.
/// </summary>
public static class RestorePlanner
{
    /// <summary>Stem for a Store app whose display name has no usable character.</summary>
    public const string FallbackAppStem = "App";

    /// <param name="storedFileExists">Whether a stored file name exists in the folder's storage directory.</param>
    /// <param name="isOnPublicDesktop">Whether a Win32 item is an unchanged copy of a shortcut still on the public desktop.</param>
    /// <param name="desktopHas">Whether a file name is taken on the user's desktop (case-insensitivity is the caller's).</param>
    /// <remarks>
    /// <para>Names picked earlier in this plan are taken too, although nothing is on disk yet.</para>
    /// <para>The display name is the name the shortcut had before it was dropped; the stored one may carry " (2)".</para>
    /// </remarks>
    public static IReadOnlyList<RestoreStep> Plan(
        Folder folder,
        Func<string, bool> storedFileExists,
        Func<FolderItem, bool> isOnPublicDesktop,
        Func<string, bool> desktopHas)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(storedFileExists);
        ArgumentNullException.ThrowIfNull(isOnPublicDesktop);
        ArgumentNullException.ThrowIfNull(desktopHas);

        HashSet<string> chosen = new(StringComparer.OrdinalIgnoreCase);
        bool IsTaken(string name) => chosen.Contains(name) || desktopHas(name);

        List<RestoreStep> steps = new(folder.Items.Count);
        foreach (FolderItem item in folder.Items)
        {
            if (item.Kind == FolderItemKind.Packaged)
            {
                string stem = StemFor(item.DisplayName, FallbackAppStem);
                string target = UniqueFileName.Choose(stem, ".lnk", IsTaken);
                chosen.Add(target);
                steps.Add(new RestoreStep(item, RestoreAction.CreateAppLink, null, target));
                continue;
            }

            string? stored = item.StoredPath;
            if (string.IsNullOrWhiteSpace(stored) || !ShortcutFiles.HasShortcutExtension(stored) || !storedFileExists(stored))
            {
                steps.Add(new RestoreStep(item, RestoreAction.Missing, stored, null));
                continue;
            }

            if (isOnPublicDesktop(item))
            {
                steps.Add(new RestoreStep(item, RestoreAction.KeepInStorage, stored, null));
                continue;
            }

            string storedStem = stored[..^4];
            string name = UniqueFileName.Choose(StemFor(item.DisplayName, StemFor(storedStem, ShortcutDrop.FallbackStem)), stored[^4..], IsTaken);
            chosen.Add(name);
            steps.Add(new RestoreStep(item, RestoreAction.MoveToDesktop, stored, name));
        }

        return steps;
    }

    /// <summary>
    /// Folds the outcome of each step into what the folder keeps. <paramref name="succeeded"/>[i] is whether step i did
    /// its file operation; it is ignored for <see cref="RestoreAction.KeepInStorage"/> and <see cref="RestoreAction.Missing"/>.
    /// </summary>
    public static RestoreResult Evaluate(IReadOnlyList<RestoreStep> steps, IReadOnlyList<bool> succeeded)
    {
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(succeeded);
        if (steps.Count != succeeded.Count)
        {
            throw new ArgumentException("One outcome per step is required.", nameof(succeeded));
        }

        List<FolderItem> remaining = new();
        int moved = 0, links = 0, kept = 0, missing = 0, moveFailures = 0, linkFailures = 0;

        for (int i = 0; i < steps.Count; i++)
        {
            RestoreStep step = steps[i];
            switch (step.Action)
            {
                case RestoreAction.MoveToDesktop when succeeded[i]:
                    moved++;
                    break;
                case RestoreAction.MoveToDesktop:
                    moveFailures++;
                    remaining.Add(step.Item);
                    break;
                case RestoreAction.CreateAppLink when succeeded[i]:
                    links++;
                    break;
                case RestoreAction.CreateAppLink:
                    linkFailures++;
                    remaining.Add(step.Item);
                    break;
                case RestoreAction.KeepInStorage:
                    kept++;
                    break;
                case RestoreAction.Missing:
                    missing++;
                    break;
            }
        }

        RestoreTally tally = new()
        {
            Moved = moved,
            LinksCreated = links,
            KeptInStorage = kept,
            Missing = missing,
            MoveFailures = moveFailures,
            LinkFailures = linkFailures,
        };

        return new RestoreResult(remaining, tally, moveFailures == 0);
    }

    private static string StemFor(string? text, string fallback)
    {
        string stem = StorageFolderName.Sanitize(text);
        return stem.Length == 0 ? fallback : stem;
    }
}
