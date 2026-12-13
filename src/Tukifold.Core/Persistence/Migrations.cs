using System.Text.Json;
using Tukifold.Core.Models;

namespace Tukifold.Core.Persistence;

/// <summary>Schema version handling for <c>folders.json</c>. Version 1 is the only one so far.</summary>
public static class Migrations
{
    /// <summary>
    /// Reads <c>schemaVersion</c> without binding the whole document. A missing field counts as version 1 so a
    /// hand-written file still loads.
    /// </summary>
    /// <exception cref="JsonException">The text is not a JSON object or the version is not an integer.</exception>
    public static int ReadSchemaVersion(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json, new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        });

        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("folders.json root must be an object.");
        }

        foreach (JsonProperty property in document.RootElement.EnumerateObject())
        {
            if (string.Equals(property.Name, "schemaVersion", StringComparison.OrdinalIgnoreCase))
            {
                return property.Value.ValueKind == JsonValueKind.Number && property.Value.TryGetInt32(out int version)
                    ? version
                    : throw new JsonException("schemaVersion must be an integer.");
            }
        }

        return 1;
    }

    public static bool IsSupported(int schemaVersion) => schemaVersion is >= 1 and <= FolderDocument.CurrentSchemaVersion;
}
