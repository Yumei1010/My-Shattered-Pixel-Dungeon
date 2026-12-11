using System.Text.Json;
using Godot;
using GodotFileAccess = Godot.FileAccess;

namespace MyShatteredPixelDungeon.scripts.ui.dev.asset_preview;

public sealed record AssetPreviewEntry(
    string Id,
    string Kind,
    string ResourcePath,
    string SourcePath,
    string SourceSha256,
    string SourceSymbol,
    string Status,
    Vector2I? PixelSize,
    string? SourceTextureId,
    string? SourceTexturePath,
    int? Tier,
    Vector2I? FrameSize);

public sealed class AssetPreviewCatalog
{
    public const string DefaultCatalogPath = "res://resource/catalog/shattered_slice.json";

    public required int SchemaVersion { get; init; }
    public required string SourceCommit { get; init; }
    public required IReadOnlyList<AssetPreviewEntry> MappedAnimations { get; init; }
    public required IReadOnlyList<AssetPreviewEntry> RegisteredTextures { get; init; }
    public required IReadOnlyList<AssetPreviewEntry> RegisteredAudios { get; init; }

    public static AssetPreviewCatalog Load(string catalogPath = DefaultCatalogPath)
    {
        if (!GodotFileAccess.FileExists(catalogPath))
            throw new InvalidOperationException($"Asset catalog file does not exist: {catalogPath}");

        var rawJson = GodotFileAccess.GetFileAsString(catalogPath);
        using var document = JsonDocument.Parse(rawJson);
        var root = document.RootElement;

        var schemaVersion = root.GetProperty("schema_version").GetInt32();
        if (schemaVersion != 1)
            throw new InvalidOperationException($"Unsupported asset catalog schema_version: {schemaVersion}");

        var sourceCommit = ReadRequiredString(root, "source_commit");
        var entriesElement = root.GetProperty("entries");

        var animations = new List<AssetPreviewEntry>();
        var textures = new List<AssetPreviewEntry>();
        var audios = new List<AssetPreviewEntry>();

        foreach (var item in entriesElement.EnumerateArray())
        {
            var entry = ParseEntry(item);
            switch (entry.Kind)
            {
                case "sprite_frames":
                    animations.Add(entry);
                    break;
                case "texture":
                    textures.Add(entry);
                    break;
                case "audio":
                    audios.Add(entry);
                    break;
                default:
                    throw new InvalidOperationException($"Unsupported catalog entry kind '{entry.Kind}' for '{entry.Id}'.");
            }
        }

        return new AssetPreviewCatalog
        {
            SchemaVersion = schemaVersion,
            SourceCommit = sourceCommit,
            MappedAnimations = animations.AsReadOnly(),
            RegisteredTextures = textures.AsReadOnly(),
            RegisteredAudios = audios.AsReadOnly()
        };
    }

    private static AssetPreviewEntry ParseEntry(JsonElement item)
    {
        var id = ReadRequiredString(item, "id");
        var kind = ReadRequiredString(item, "kind");
        var resourcePath = ReadRequiredString(item, "resource_path");
        var sourcePath = ReadRequiredString(item, "source_path");
        var sourceSha256 = ReadRequiredString(item, "source_sha256");
        var sourceSymbol = ReadRequiredString(item, "source_symbol");
        var status = ReadRequiredString(item, "status");

        Vector2I? pixelSize = TryReadSize(item, "pixel_size");
        Vector2I? frameSize = TryReadSize(item, "frame_size");
        string? sourceTextureId = TryReadOptionalString(item, "source_texture_id");
        string? sourceTexturePath = TryReadOptionalString(item, "source_texture");
        int? tier = item.TryGetProperty("tier", out var tierProp) && tierProp.ValueKind == JsonValueKind.Number
            ? tierProp.GetInt32()
            : null;

        return new AssetPreviewEntry(
            id,
            kind,
            resourcePath,
            sourcePath,
            sourceSha256,
            sourceSymbol,
            status,
            pixelSize,
            sourceTextureId,
            sourceTexturePath,
            tier,
            frameSize);
    }

    private static string ReadRequiredString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property) || property.ValueKind != JsonValueKind.String)
            throw new InvalidOperationException($"Missing required string property '{propertyName}'.");

        var value = property.GetString();
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException($"Catalog property '{propertyName}' must not be empty.");

        return value;
    }

    private static string? TryReadOptionalString(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;
    }

    private static Vector2I? TryReadSize(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property) || property.ValueKind != JsonValueKind.Object)
            return null;

        return new Vector2I(
            property.GetProperty("width").GetInt32(),
            property.GetProperty("height").GetInt32());
    }
}
