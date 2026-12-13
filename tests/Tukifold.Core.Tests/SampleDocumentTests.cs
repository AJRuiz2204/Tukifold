using Tukifold.Core.Models;
using Tukifold.Core.Persistence;

namespace Tukifold.Core.Tests;

/// <summary>The hand-written sample in <c>docs/samples</c> is how F1 is tested on Windows; it must stay loadable.</summary>
public sealed class SampleDocumentTests
{
    [Fact]
    public void FoldersSample_LoadsWithoutProblems()
    {
        FolderStoreLoadResult result = new FolderStore(Path.Combine(FindRepositoryRoot(), "docs", "samples", "folders.sample.json")).Load();

        Assert.Equal(FolderStoreStatus.Loaded, result.Status);
        Assert.Empty(result.Problems);
        Folder folder = Assert.Single(result.Document.Folders);
        Assert.Contains(folder.Items, item => item.Kind == FolderItemKind.Win32);
        Assert.Contains(folder.Items, item => item.Kind == FolderItemKind.Packaged);
    }

    private static string FindRepositoryRoot()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Tukifold.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("Tukifold.slnx not found above the test output directory.");
    }
}
