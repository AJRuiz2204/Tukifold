using System.Text.Json.Serialization;
using Tukifold.Core.Models;

namespace Tukifold.Core.Persistence;

/// <remarks>
/// Indented because folders.json is meant to be readable and editable by hand (F1 starts from a hand-written file).
/// Unknown members are skipped so an older build can still read a file a newer build touched.
/// </remarks>
[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true,
    ReadCommentHandling = System.Text.Json.JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(FolderDocument))]
internal sealed partial class StorageJsonContext : JsonSerializerContext;
