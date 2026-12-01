using System.Text.Json.Serialization;

namespace Paperbunkr.Mobile.Core.Library;

/// <summary>Source-generated (trim- and AOT-safe) serializer for <see cref="Catalog"/>.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(Catalog))]
internal sealed partial class CatalogJsonContext : JsonSerializerContext
{
}
