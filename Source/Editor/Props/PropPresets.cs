using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;

using Straylight.Engine.Services.Resources;

namespace Straylight.Editor.Props;

/// <summary>What a new prop starts from: a plain box of the editor's own, and some of the props of the Props extension.</summary>
public static class PropPresets
{
    private const string Own = "Props/Box.slprop";
    private const string Folder = "Extensions/Props/";
    private const string Extension = ".slprop";

    private static readonly string[] Files = new string[]
    {
        "Box", "Crate", "Barrel", "Chest", "ChestOfDrawers", "Wardrobe", "Table", "Chair", "FloorLamp", "Lantern", "Vase", "Handcart",
    };

    private static readonly string[] Names = new string[]
    {
        "Box", "Crate", "Barrel", "Chest", "Drawers", "Wardrobe", "Table", "Chair", "Lamp", "Lantern", "Vase", "Handcart",
    };

    public static int Count
    {
        get { return Files.Length; }
    }

    public static string GetName(int preset)
    {
        return Names[preset];
    }

    public static JsonObject Read(int preset, ResourceManager resources)
    {
        string text = ReadText(preset, resources);
        JsonDocumentOptions options = new JsonDocumentOptions();
        options.CommentHandling = JsonCommentHandling.Skip;
        options.AllowTrailingCommas = true;
        JsonNode file = JsonNode.Parse(text, null, options)!;
        return file.AsObject();
    }

    /// <summary>What New writes: the plain box. Props have no schema to name.</summary>
    public static string WriteNew(string schemaPath)
    {
        return ReadOwn();
    }

    private static string ReadText(int preset, ResourceManager resources)
    {
        if (preset == 0)
        {
            return ReadOwn();
        }

        using Stream stream = resources.Open(Folder + Files[preset] + Extension);
        using StreamReader reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static string ReadOwn()
    {
        Assembly assembly = typeof(PropPresets).Assembly;
        using Stream stream = assembly.GetManifestResourceStream(Own)!;
        using StreamReader reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
