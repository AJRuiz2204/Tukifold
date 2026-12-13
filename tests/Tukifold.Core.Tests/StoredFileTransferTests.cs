using Tukifold.Core.Persistence;

namespace Tukifold.Core.Tests;

/// <summary>The move, save, undo sequence that protects the user's shortcuts (ADR 0008), on real temporary files.</summary>
public sealed class StoredFileTransferTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("tukifold-transfer-");
    private readonly string _source;
    private readonly string _destination;

    public StoredFileTransferTests()
    {
        _source = Path.Combine(_root.FullName, "Steam.lnk");
        _destination = Path.Combine(_root.FullName, "storage", "Steam.lnk");
        Directory.CreateDirectory(Path.GetDirectoryName(_destination)!);
        File.WriteAllText(_source, "user");
    }

    public void Dispose() => _root.Delete(recursive: true);

    [Fact]
    public void Move_ThenSave_LeavesTheFileOnlyInStorage()
    {
        StoredFileTransferResult result = StoredFileTransfer.Run(_source, _destination, move: true, () => true, out _);

        Assert.Equal(StoredFileTransferResult.Saved, result);
        Assert.False(File.Exists(_source));
        Assert.Equal("user", File.ReadAllText(_destination));
    }

    [Fact]
    public void Move_WhenTheSaveFails_PutsTheFileBack()
    {
        StoredFileTransferResult result = StoredFileTransfer.Run(_source, _destination, move: true, () => false, out _);

        Assert.Equal(StoredFileTransferResult.SaveFailedUndone, result);
        Assert.Equal("user", File.ReadAllText(_source));
        Assert.False(File.Exists(_destination));
    }

    [Fact]
    public void Copy_WhenTheSaveFails_DeletesOnlyTheCopy()
    {
        StoredFileTransferResult result = StoredFileTransfer.Run(_source, _destination, move: false, () => false, out _);

        Assert.Equal(StoredFileTransferResult.SaveFailedUndone, result);
        Assert.Equal("user", File.ReadAllText(_source));
        Assert.False(File.Exists(_destination));
    }

    [Fact]
    public void ADestinationThatAppeared_IsNeverOverwritten()
    {
        File.WriteAllText(_destination, "other");
        bool saved = false;

        StoredFileTransferResult result = StoredFileTransfer.Run(_source, _destination, move: true, () => saved = true, out Exception? failure);

        Assert.Equal(StoredFileTransferResult.TransferFailed, result);
        Assert.IsAssignableFrom<IOException>(failure);
        Assert.False(saved);
        Assert.Equal("user", File.ReadAllText(_source));
        Assert.Equal("other", File.ReadAllText(_destination));
    }

    [Fact]
    public void WhenTheUndoCannotMoveBack_TheFileStaysInStorage()
    {
        StoredFileTransferResult result = StoredFileTransfer.Run(
            _source,
            _destination,
            move: true,
            () =>
            {
                File.WriteAllText(_source, "new");
                return false;
            },
            out Exception? failure);

        Assert.Equal(StoredFileTransferResult.SaveFailedKept, result);
        Assert.NotNull(failure);
        Assert.Equal("new", File.ReadAllText(_source));
        Assert.Equal("user", File.ReadAllText(_destination));
    }
}
