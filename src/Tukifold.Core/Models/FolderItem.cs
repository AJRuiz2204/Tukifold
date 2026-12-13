using System.Text.Json.Serialization;

namespace Tukifold.Core.Models;

public enum FolderItemKind
{
    [JsonStringEnumMemberName("win32")] Win32,
    [JsonStringEnumMemberName("packaged")] Packaged,
}

/// <summary>An app inside a folder: a moved <c>.lnk</c>/<c>.url</c> (Win32) or a Store app launched by AUMID.</summary>
public sealed record FolderItem
{
    public required string Id { get; init; }
    public required FolderItemKind Kind { get; init; }
    public required string DisplayName { get; init; }

    /// <summary>File name inside the folder's storage directory (<c>Documents\&lt;App&gt;\&lt;Folder&gt;</c>). Win32 only.</summary>
    public string? StoredPath { get; init; }

    /// <summary>Application User Model ID. Packaged only.</summary>
    public string? Aumid { get; init; }
}
