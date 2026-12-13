using System.Text;
using System.Text.Json.Serialization;

using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Services.Tests.Resources;

/// <summary>A JSON file kind for the tests.</summary>
public sealed class Mood
{
    public string Name { get; set; } = "";

    public float Exposure { get; set; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Mood))]
internal sealed partial class TestJsonContext : JsonSerializerContext
{
}

/// <summary>A binary file kind for the tests: the file's text, upper-cased, counting how often it was read.</summary>
public sealed class Shout : IDisposable
{
    public string Text { get; set; } = "";

    public bool IsDisposed { get; private set; }

    public void Dispose()
    {
        IsDisposed = true;
    }
}

internal sealed class ShoutLoader : IResourceLoader<Shout>
{
    public int Loads { get; private set; }

    public bool CanSave => true;

    public Shout Load(Stream file, string path)
    {
        Loads++;
        StreamReader reader = new StreamReader(file, Encoding.UTF8);
        string text = reader.ReadToEnd();
        Shout shout = new Shout();
        shout.Text = text.ToUpperInvariant();
        return shout;
    }

    public void Save(Shout resource, Stream file)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(resource.Text.ToLowerInvariant());
        file.Write(bytes);
    }
}
