using Tukifold.Core.Models;

namespace Tukifold.Core.Tests;

public sealed class RestorePlannerTests
{
    private static readonly FolderItem Steam = Win32("a1", "Steam", "Steam (2).lnk");
    private static readonly FolderItem Epic = Win32("a2", "Epic Games", "Epic Games.lnk");
    private static readonly FolderItem Web = Win32("a3", "Mi web", "Mi web.url");
    private static readonly FolderItem Xbox = new()
    {
        Id = "a4",
        Kind = FolderItemKind.Packaged,
        DisplayName = "Xbox",
        Aumid = "Microsoft.GamingApp_8wekyb3d8bbwe!Microsoft.Xbox.App",
    };

    [Fact]
    public void Win32Items_GoBackUnderTheirOriginalName()
    {
        IReadOnlyList<RestoreStep> steps = Plan([Steam, Web], desktop: []);

        Assert.Collection(
            steps,
            s => Assert.Equal((RestoreAction.MoveToDesktop, "Steam (2).lnk", "Steam.lnk"), (s.Action, s.SourceFileName, s.TargetFileName)),
            s => Assert.Equal((RestoreAction.MoveToDesktop, "Mi web.url", "Mi web.url"), (s.Action, s.SourceFileName, s.TargetFileName)));
    }

    [Fact]
    public void DesktopNames_AreUniqueAgainstTheDesktopAndEachOther()
    {
        FolderItem steamAgain = Win32("a9", "Steam", "Steam.lnk");

        IReadOnlyList<RestoreStep> steps = Plan([Steam, steamAgain], desktop: ["STEAM.lnk"]);

        Assert.Equal(["Steam (2).lnk", "Steam (3).lnk"], steps.Select(s => s.TargetFileName));
    }

    [Fact]
    public void PackagedItems_GetANewAppLink()
    {
        IReadOnlyList<RestoreStep> steps = Plan([Xbox], desktop: ["Xbox.lnk"]);

        RestoreStep step = Assert.Single(steps);
        Assert.Equal(RestoreAction.CreateAppLink, step.Action);
        Assert.Equal("Xbox (2).lnk", step.TargetFileName);
    }

    [Fact]
    public void UnusableNames_FallBack()
    {
        FolderItem odd = new() { Id = "p", Kind = FolderItemKind.Packaged, DisplayName = "  ", Aumid = "A_b!C" };
        FolderItem oddWin32 = Win32("w", "...", "Juego.lnk");

        IReadOnlyList<RestoreStep> steps = Plan([odd, oddWin32], desktop: []);

        Assert.Equal(["App.lnk", "Juego.lnk"], steps.Select(s => s.TargetFileName));
    }

    [Fact]
    public void MissingStoredFiles_AreMarkedMissing()
    {
        IReadOnlyList<RestoreStep> steps = RestorePlanner.Plan(Folder(Steam, Epic), name => name == "Epic Games.lnk", _ => false, _ => false);

        Assert.Equal([RestoreAction.Missing, RestoreAction.MoveToDesktop], steps.Select(s => s.Action));
    }

    [Fact]
    public void PublicDesktopCopies_StayInStorage()
    {
        IReadOnlyList<RestoreStep> steps = RestorePlanner.Plan(Folder(Steam, Epic), _ => true, item => item.Id == Epic.Id, _ => false);

        Assert.Equal([RestoreAction.MoveToDesktop, RestoreAction.KeepInStorage], steps.Select(s => s.Action));
        Assert.Null(steps[1].TargetFileName);
    }

    [Fact]
    public void Evaluate_AllGood_RemovesTheFolder()
    {
        IReadOnlyList<RestoreStep> steps = RestorePlanner.Plan(Folder(Steam, Xbox, Epic), name => name != "Epic Games.lnk", _ => false, _ => false);

        RestoreResult result = RestorePlanner.Evaluate(steps, [true, true, false]);

        Assert.True(result.CanRemoveFolder);
        Assert.Empty(result.RemainingItems);
        Assert.Equal(new RestoreTally { Moved = 1, LinksCreated = 1, Missing = 1 }, result.Tally);
    }

    [Fact]
    public void Evaluate_AFailedMove_KeepsTheFolderWithTheFailedItems()
    {
        IReadOnlyList<RestoreStep> steps = Plan([Steam, Epic, Xbox, Web], desktop: []);

        RestoreResult result = RestorePlanner.Evaluate(steps, [true, false, false, true]);

        Assert.False(result.CanRemoveFolder);
        Assert.Equal([Epic, Xbox], result.RemainingItems);
        Assert.Equal(new RestoreTally { Moved = 2, MoveFailures = 1, LinkFailures = 1 }, result.Tally);
    }

    [Fact]
    public void Evaluate_AFailedAppLinkAlone_DoesNotKeepTheFolder()
    {
        IReadOnlyList<RestoreStep> steps = Plan([Steam, Xbox], desktop: []);

        RestoreResult result = RestorePlanner.Evaluate(steps, [true, false]);

        Assert.True(result.CanRemoveFolder);
        Assert.Equal(1, result.Tally.LinkFailures);
    }

    [Fact]
    public void Evaluate_NeedsOneOutcomePerStep()
    {
        IReadOnlyList<RestoreStep> steps = Plan([Steam], desktop: []);

        Assert.Throws<ArgumentException>(() => RestorePlanner.Evaluate(steps, []));
    }

    [Fact]
    public void Tallies_AddUp()
    {
        RestoreTally sum = new RestoreTally { Moved = 2, LinkFailures = 1 } + new RestoreTally { Moved = 1, MoveFailures = 3, Missing = 1 };

        Assert.Equal(new RestoreTally { Moved = 3, MoveFailures = 3, LinkFailures = 1, Missing = 1 }, sum);
    }

    /// <remarks>The F3 exit criterion in miniature: 49 shortcuts, some with the same name, all planned back.</remarks>
    [Fact]
    public void Plan_ForAManyShortcutDesktop_LosesNothing()
    {
        FolderItem[] items = Enumerable.Range(0, 49)
            .Select(i => Win32($"i{i}", $"App {i % 40}", $"App {i % 40}{(i >= 40 ? " (2)" : string.Empty)}.lnk"))
            .ToArray();

        IReadOnlyList<RestoreStep> steps = Plan(items, desktop: []);

        Assert.All(steps, s => Assert.Equal(RestoreAction.MoveToDesktop, s.Action));
        Assert.Equal(49, steps.Select(s => s.TargetFileName).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.True(RestorePlanner.Evaluate(steps, steps.Select(_ => true).ToArray()).CanRemoveFolder);
    }

    private static IReadOnlyList<RestoreStep> Plan(FolderItem[] items, string[] desktop)
    {
        HashSet<string> taken = new(desktop, StringComparer.OrdinalIgnoreCase);
        return RestorePlanner.Plan(Folder(items), _ => true, _ => false, taken.Contains);
    }

    private static Folder Folder(params FolderItem[] items) => new()
    {
        Id = Guid.Parse("8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f"),
        Name = "Juegos",
        ShortcutFile = "Juegos.lnk",
        Items = items,
    };

    private static FolderItem Win32(string id, string name, string stored) =>
        new() { Id = id, Kind = FolderItemKind.Win32, DisplayName = name, StoredPath = stored };
}
