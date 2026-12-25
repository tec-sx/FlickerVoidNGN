using System;
using System.IO;
using System.Text;
using System.Text.Json.Nodes;

namespace Straylight.Editor.Tests.Music.Files;

/// <summary>Gives the courtyard's ambience file, as the game reads it, and reads written bytes back as JSON to compare.</summary>
internal sealed class MusicFilesTestsBuilder
{
    public const string YardPath = "Samples/Courtyard/Content/Music/Yard.slmusic";

    public byte[] ReadYard()
    {
        string engine = Environment.GetEnvironmentVariable("FLICKERVOID_ENGINE") ?? FindEngine();
        string path = Path.Combine(engine, YardPath);
        return File.ReadAllBytes(path);
    }

    public static JsonNode Parse(byte[] bytes)
    {
        string text = Encoding.UTF8.GetString(bytes);
        return JsonNode.Parse(text)!;
    }

    private static string FindEngine()
    {
        string? folder = AppContext.BaseDirectory;
        while (folder is not null && !File.Exists(Path.Combine(folder, "FlickerVoidNGN.slnx")))
        {
            folder = Path.GetDirectoryName(folder);
        }

        return folder ?? string.Empty;
    }
}
