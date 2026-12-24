using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Straylight.Editor.Assets.References;

/// <summary>
/// What a file names: every content path and every word of a text content file (the words are kept as tags, matched later against
/// the ids of definitions), the content paths code writes as text, and the images and buffers a model keeps beside it. Each name
/// comes with where it is, the steps joined by <see cref="Separator"/> (<c>Bell › trigger › kind</c>); an object in a list with a
/// <c>name</c> stands by that name where the list does. A file that can't be read names nothing.
/// </summary>
public static partial class ContentNames
{
    public const string Separator = " › ";

    /// <summary>The extension a definition file has; its top <c>id</c> is the id other content names it by.</summary>
    public const string DefinitionExtension = ".sldata";

    private const string IdProperty = "id";
    private const string NameProperty = "name";
    private const int LongestTag = 128;
    private const uint GlbMagic = 0x46546C67;
    private const uint JsonChunk = 0x4E4F534A;

    /// <summary>The extensions of the files content names besides its own <c>.sl</c> kinds: images, models, sounds and shaders.</summary>
    private static readonly string[] SourceExtensions = new string[] { ".png", ".jpg", ".jpeg", ".tga", ".bmp", ".dds", ".glb", ".gltf", ".bin", ".wav", ".ogg", ".hlsl" };

    private static readonly JsonDocumentOptions ParseOptions = CreateParseOptions();

    public static NamedContent Read(string path, byte[] json)
    {
        string extension = Path.GetExtension(path);
        if (!IsOwnKind(extension))
        {
            return NamedContent.Empty;
        }

        JsonDocument? document = Parse(json);
        if (document == null)
        {
            return NamedContent.Empty;
        }

        using (document)
        {
            JsonElement root = document.RootElement;
            List<ContentName> files = new List<ContentName>();
            List<ContentName> tags = new List<ContentName>();
            string? id = null;
            bool isDefinition = extension.Equals(DefinitionExtension, StringComparison.OrdinalIgnoreCase);
            if (isDefinition && root.ValueKind == JsonValueKind.Object && root.TryGetProperty(IdProperty, out JsonElement found) && found.ValueKind == JsonValueKind.String)
            {
                id = found.GetString();
            }

            Walk(root, "", files, tags, isDefinition);
            return new NamedContent(id, files, tags);
        }
    }

    /// <summary>The content paths in the code's string literals (comments too), each with its line.</summary>
    public static IReadOnlyList<ContentName> ReadCode(string code)
    {
        List<ContentName> found = new List<ContentName>();
        string[] lines = code.Split('\n');
        Regex quoted = QuotedText();
        for (int index = 0; index < lines.Length; index++)
        {
            MatchCollection matches = quoted.Matches(lines[index]);
            for (int i = 0; i < matches.Count; i++)
            {
                string text = matches[i].Groups[1].Value;
                if (IsContentPath(text))
                {
                    int line = index + 1;
                    found.Add(new ContentName(text, "line " + line.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                }
            }
        }

        return found;
    }

    /// <summary>The files a glTF model (<c>.gltf</c> or binary <c>.glb</c>) names beside it by URI, as content paths.</summary>
    public static IReadOnlyList<ContentName> ReadModel(string path, byte[] bytes)
    {
        List<ContentName> found = new List<ContentName>();
        byte[] json = bytes;
        if (Path.GetExtension(path).Equals(".glb", StringComparison.OrdinalIgnoreCase))
        {
            json = GetGlbJson(bytes);
        }

        if (json.Length == 0)
        {
            return found;
        }

        JsonDocument? document = Parse(json);
        if (document == null)
        {
            return found;
        }

        using (document)
        {
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return found;
            }

            string? directory = Path.GetDirectoryName(path);
            string folder = "";
            if (directory != null)
            {
                folder = directory.Replace('\\', '/');
            }

            AddUris(root, "images", folder, found);
            AddUris(root, "buffers", folder, found);
        }

        return found;
    }

    /// <summary>Whether the text looks like a content path: a file name with one of the kinds content names.</summary>
    public static bool IsContentPath(string text)
    {
        if (text.Length < 4 || text.StartsWith("..", StringComparison.Ordinal) || text.Contains('{') || text.Contains('\\') || text.Contains(':'))
        {
            return false;
        }

        string extension = Path.GetExtension(text);
        if (extension.Length < 3)
        {
            return false;
        }

        if (IsOwnKind(extension))
        {
            return true;
        }

        for (int i = 0; i < SourceExtensions.Length; i++)
        {
            if (extension.Equals(SourceExtensions[i], StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the extension is one of the engine's own text kinds: <c>.sl</c> and letters.</summary>
    public static bool IsOwnKind(string extension)
    {
        if (extension.Length < 4 || !extension.StartsWith(".sl", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        for (int i = 1; i < extension.Length; i++)
        {
            if (!char.IsAsciiLetter(extension[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static void Walk(JsonElement value, string at, List<ContentName> files, List<ContentName> tags, bool isDefinition)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty property in value.EnumerateObject())
            {
                if (property.Name == "$schema")
                {
                    continue;
                }

                if (isDefinition && at.Length == 0 && property.Name == IdProperty)
                {
                    continue;
                }

                string where = Join(at, property.Name);
                if (property.Value.ValueKind == JsonValueKind.Array)
                {
                    WalkList(property.Value, at, where, files, tags, isDefinition);
                }
                else
                {
                    Walk(property.Value, where, files, tags, isDefinition);
                }
            }

            return;
        }

        if (value.ValueKind == JsonValueKind.Array)
        {
            WalkList(value, at, at, files, tags, isDefinition);
            return;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            return;
        }

        string? text = value.GetString();
        if (text == null || text.Length == 0)
        {
            return;
        }

        if (IsContentPath(text))
        {
            files.Add(new ContentName(text, at));
        }
        else if (text.Length <= LongestTag && !text.Contains(' '))
        {
            tags.Add(new ContentName(text, at));
        }
    }

    /// <summary>An object in a list named by its <c>name</c> stands where the list does; the rest by their place in the list.</summary>
    private static void WalkList(JsonElement list, string owner, string at, List<ContentName> files, List<ContentName> tags, bool isDefinition)
    {
        int index = 0;
        foreach (JsonElement item in list.EnumerateArray())
        {
            string? name = GetItemName(item);
            string where;
            if (name is not null)
            {
                where = Join(owner, name);
            }
            else
            {
                where = Join(at, "[" + index.ToString(System.Globalization.CultureInfo.InvariantCulture) + "]");
            }

            Walk(item, where, files, tags, isDefinition);
            index++;
        }
    }

    private static string? GetItemName(JsonElement item)
    {
        if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty(NameProperty, out JsonElement name) && name.ValueKind == JsonValueKind.String)
        {
            string? text = name.GetString();
            if (text != null && text.Length > 0)
            {
                return text;
            }
        }

        return null;
    }

    private static string Join(string at, string step)
    {
        if (at.Length == 0)
        {
            return step;
        }

        return at + Separator + step;
    }

    private static JsonDocument? Parse(byte[] json)
    {
        try
        {
            return JsonDocument.Parse(json, ParseOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The JSON chunk of a binary glTF, or nothing when the bytes aren't one.</summary>
    private static byte[] GetGlbJson(byte[] bytes)
    {
        if (bytes.Length < 20 || BinaryPrimitives.ReadUInt32LittleEndian(bytes) != GlbMagic)
        {
            return Array.Empty<byte>();
        }

        uint length = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(12));
        uint kind = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(16));
        if (kind != JsonChunk || length > bytes.Length - 20)
        {
            return Array.Empty<byte>();
        }

        return bytes.AsSpan(20, (int)length).ToArray();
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
            if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty("uri", out JsonElement uri) && uri.ValueKind == JsonValueKind.String)
            {
                string? text = uri.GetString();
                if (text != null && text.Length > 0 && !text.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                {
                    string file = Uri.UnescapeDataString(text);
                    string combined = file;
                    if (folder.Length > 0)
                    {
                        combined = folder + "/" + file;
                    }

                    string where = property + "[" + index.ToString(System.Globalization.CultureInfo.InvariantCulture) + "]";
                    found.Add(new ContentName(combined, where));
                }
            }

            index++;
        }
    }

    private static JsonDocumentOptions CreateParseOptions()
    {
        JsonDocumentOptions options = new JsonDocumentOptions();
        options.CommentHandling = JsonCommentHandling.Skip;
        options.AllowTrailingCommas = true;
        return options;
    }

    [GeneratedRegex("\"([^\"\\r\\n]*)\"")]
    private static partial Regex QuotedText();
}
