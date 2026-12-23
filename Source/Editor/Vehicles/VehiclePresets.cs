using System;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Straylight.Editor.Vehicles;

/// <summary>The vehicles a new one starts from: those of the Vehicles extension, whose files the editor carries.</summary>
public static class VehiclePresets
{
    private const string Folder = "Vehicles/";
    private const string Extension = ".slvehicle";

    private static readonly string[] Files = new string[] { "SmallCar", "Van", "Truck", "Motorcycle", "MotorBoat", "RowingBoat", "Trailer" };
    private static readonly string[] Names = new string[] { "Small car", "Van", "Truck", "Motorcycle", "Motor boat", "Rowing boat", "Trailer" };

    public static int Count
    {
        get { return Files.Length; }
    }

    public static string GetName(int preset)
    {
        return Names[preset];
    }

    /// <summary>Where the picture of it is, among the editor's own.</summary>
    public static Uri GetPicture(int preset)
    {
        return new Uri("avares://Straylight.Editor/Vehicles/Presets/" + Files[preset] + ".png");
    }

    public static JsonObject Read(int preset)
    {
        string text = ReadText(preset);
        JsonDocumentOptions options = new JsonDocumentOptions();
        options.CommentHandling = JsonCommentHandling.Skip;
        options.AllowTrailingCommas = true;
        JsonNode file = JsonNode.Parse(text, null, options)!;
        return file.AsObject();
    }

    /// <summary>What New writes: the small car, naming its schema.</summary>
    public static string WriteNew(string schemaPath)
    {
        string text = ReadText(0);
        int start = text.IndexOf('{') + 1;
        return text.Insert(start, "\n  \"$schema\": \"" + schemaPath + "\",");
    }

    private static string ReadText(int preset)
    {
        Assembly assembly = typeof(VehiclePresets).Assembly;
        using Stream stream = assembly.GetManifestResourceStream(Folder + Files[preset] + Extension)!;
        using StreamReader reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
