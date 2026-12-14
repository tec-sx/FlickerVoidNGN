using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using System.Text.RegularExpressions;

using FlickerVoid.EngineLegacy.Gameplay.Localization;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Data;
using FlickerVoid.EngineLegacy.Runtime.Loop;
using FlickerVoid.EngineLegacy.Runtime.Scenes;
using FlickerVoid.EngineLegacy.Runtime.Serialization;

namespace FlickerVoid.EngineLegacy.Runtime.Content;

/// <summary>
/// What a file names, as the game reads it: the content files and tags of a text content file (through <see cref="ContentWalker"/>),
/// the content paths code writes as text, and the images and buffers a model keeps beside it. Each name comes with where it is,
/// the steps joined by <see cref="Separator"/> (<c>Innkeeper › dialogue</c>). A file that can't be read names nothing.
/// </summary>
public static partial class ContentNames
{
    public const string Separator = " › ";

    private static readonly JsonDocumentOptions ParseOptions = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <summary>The extensions of the files content names besides its own <c>.fv</c> kinds: images, models, sounds and shaders.</summary>
    private static readonly string[] SourceExtensions = [".png", ".jpg", ".jpeg", ".tga", ".bmp", ".dds", ".glb", ".gltf", ".bin", ".wav", ".ogg", ".hlsl"];

    /// <summary>The property of a data asset holding its id (a definition's <c>Id</c>), which other content names it by.</summary>
    private const string IdProperty = "id";

    private const uint GlbMagic = 0x46546C67;
    private const uint JsonChunk = 0x4E4F534A;

    public static NamedContent Read(Game game, string path, byte[] json)
    {
        string extension = Path.GetExtension(path);
        bool known = extension is SceneData.Extension or EntityTemplates.Extension or DataAssets.AssetExtension or DataAssets.TableExtension
            || game.Data.IsAssetFile(path) || game.Schemas.Files.ContainsKey(extension);
        if (!known || Parse(json) is not { } root)
        {
            return NamedContent.Empty;
        }

        Visitor visitor = new();
        ContentWalker walker = new(visitor, Separator);
        try
        {
            ReadFile(game, path, extension, root, walker, visitor);
        }
        catch (Exception exception) when (exception is InvalidDataException or JsonException or InvalidOperationException or NotSupportedException)
        {
            return NamedContent.Empty;
        }

        return new NamedContent(visitor.Id, visitor.Files, visitor.Tags);
    }

    /// <summary>The content paths in the code's string literals (comments too), each with its line.</summary>
    public static IReadOnlyList<ContentName> ReadCode(string code)
    {
        List<ContentName> found = [];
        string[] lines = code.Split('\n');
        for (int index = 0; index < lines.Length; index++)
        {
            foreach (Match match in QuotedText().Matches(lines[index]))
            {
                string text = match.Groups[1].Value;
                if (IsContentPath(text))
                {
                    found.Add(new ContentName(text, $"line {index + 1}"));
                }
            }
        }

        return found;
    }

    /// <summary>The files a glTF model (<c>.gltf</c> or binary <c>.glb</c>) names beside it by URI, as content paths.</summary>
    public static IReadOnlyList<ContentName> ReadModel(string path, byte[] bytes)
    {
        ReadOnlySpan<byte> json = bytes;
        if (Path.GetExtension(path).Equals(".glb", StringComparison.OrdinalIgnoreCase))
        {
            json = GetGlbJson(bytes);
        }

        if (json.IsEmpty || Parse(json.ToArray()) is not { ValueKind: JsonValueKind.Object } root)
        {
            return [];
        }

        string folder = Path.GetDirectoryName(path)?.Replace('\\', '/') ?? "";
        List<ContentName> found = [];
        AddUris(root, "images", folder, found);
        AddUris(root, "buffers", folder, found);
        return found;
    }

    /// <summary>Whether the text looks like a content path: a file name with one of the kinds content names.</summary>
    public static bool IsContentPath(string text)
    {
        if (text.Length < 4 || text.Contains('{') || text.Contains('\\') || text.Contains(':'))
        {
            return false;
        }

        string extension = Path.GetExtension(text);
        if (extension.Length < 3)
        {
            return false;
        }

        if (extension.StartsWith(".fv", StringComparison.OrdinalIgnoreCase) && extension.Skip(1).All(char.IsAsciiLetter))
        {
            return true;
        }

        return SourceExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase);
    }

    private static void ReadFile(Game game, string path, string extension, JsonElement root, ContentWalker walker, Visitor visitor)
    {
        switch (extension)
        {
            case SceneData.Extension:
                ReadScene(game, root, walker, visitor);
                break;
            case EntityTemplates.Extension:
                ReadTemplate(game, root, walker, visitor);
                break;
            case DataAssets.TableExtension:
                ReadTable(game, path, root, walker);
                break;
            default:
                if (extension == DataAssets.AssetExtension || game.Data.IsAssetFile(path))
                {
                    ReadAsset(game, path, root, walker, visitor);
                }
                else if (game.Schemas.Files.TryGetValue(extension, out Func<JsonTypeInfo>? file))
                {
                    JsonTypeInfo typeInfo = file();
                    walker.Walk(typeInfo, root, "");
                }

                break;
        }
    }

    private static void ReadScene(Game game, JsonElement root, ContentWalker walker, Visitor visitor)
    {
        if (root.Deserialize(RuntimeJsonContext.Default.SceneData) is not { } scene)
        {
            return;
        }

        foreach (EntityData entity in scene.Entities)
        {
            if (entity.Template is { Length: > 0 } template)
            {
                visitor.Files.Add(new ContentName(template, walker.Join(entity.Name, "template")));
            }

            ReadComponents(game, entity.Components, entity.Name, walker);
        }
    }

    private static void ReadTemplate(Game game, JsonElement root, ContentWalker walker, Visitor visitor)
    {
        if (root.Deserialize(RuntimeJsonContext.Default.EntityTemplateFile) is not { } template)
        {
            return;
        }

        if (template.Base is { Length: > 0 } under)
        {
            visitor.Files.Add(new ContentName(under, "base"));
        }

        ReadComponents(game, template.Components, "", walker);
    }

    private static void ReadComponents(Game game, Dictionary<string, JsonElement> components, string at, ContentWalker walker)
    {
        foreach ((string name, JsonElement value) in components)
        {
            SceneComponent? component = game.Spawner.Components.FirstOrDefault(registered => registered.Name == name);
            if (component is not null)
            {
                string where = walker.Join(at, name);
                walker.Walk(component.TypeInfo, value, where);
            }
        }
    }

    private static void ReadAsset(Game game, string path, JsonElement root, ContentWalker walker, Visitor visitor)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        JsonObject node = JsonObject.Create(root)!;
        object asset = game.Data.ReadAsset(path, node);
        JsonTypeInfo typeInfo = game.Data.Options.GetTypeInfo(asset.GetType());
        visitor.TakesId = true;
        walker.Walk(typeInfo, root, "");
    }

    private static void ReadTable(Game game, string path, JsonElement root, ContentWalker walker)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        JsonObject node = JsonObject.Create(root)!;
        game.Data.ReadRows(path, node, out Type type);
        JsonTypeInfo typeInfo = game.Data.Options.GetTypeInfo(type);
        if (!root.TryGetProperty("rows", out JsonElement rows) || rows.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        foreach (JsonProperty row in rows.EnumerateObject())
        {
            walker.Walk(typeInfo, row.Value, row.Name);
        }
    }

    private static JsonElement? Parse(byte[] json)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(json, ParseOptions);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The JSON chunk of a binary glTF, or nothing when the bytes aren't one.</summary>
    private static ReadOnlySpan<byte> GetGlbJson(byte[] bytes)
    {
        if (bytes.Length < 20 || BinaryPrimitives.ReadUInt32LittleEndian(bytes) != GlbMagic)
        {
            return [];
        }

        uint length = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(12));
        uint kind = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(16));
        if (kind != JsonChunk || length > bytes.Length - 20)
        {
            return [];
        }

        return bytes.AsSpan(20, (int)length);
    }

    private static void AddUris(JsonElement root, string property, string folder, List<ContentName> found)
    {
        if (!root.TryGetProperty(property, out JsonElement items) || items.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        int index = 0;
        foreach (JsonElement item in items.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty("uri", out JsonElement uri) && uri.GetString() is { Length: > 0 } text
                && !text.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                string file = Uri.UnescapeDataString(text);
                string combined = folder.Length == 0 ? file : $"{folder}/{file}";
                found.Add(new ContentName(combined, $"{property}[{index}]"));
            }

            index++;
        }
    }

    [GeneratedRegex("\"([^\"\\r\\n]*)\"")]
    private static partial Regex QuotedText();

    /// <summary>Collects what the walker finds; a data asset's own id apart from the tags it names.</summary>
    private sealed class Visitor : IContentVisitor
    {
        public List<ContentName> Files { get; } = [];

        public List<ContentName> Tags { get; } = [];

        public string? Id { get; private set; }

        public bool TakesId { get; set; }

        public void VisitFile(string file, string at, ContentFileAttribute wanted) => Files.Add(new ContentName(file, at));

        public void VisitTag(string tag, string at)
        {
            if (TakesId && at == IdProperty)
            {
                Id = tag;
                return;
            }

            Tags.Add(new ContentName(tag, at));
        }

        public void VisitText(LocalizedText text, string at)
        {
        }
    }
}
