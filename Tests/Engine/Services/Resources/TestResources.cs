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
    private int _loads;

    public int Loads => _loads;

    /// <summary>What the next loads throw instead of reading, as a loader fed a damaged file does.</summary>
    public Exception? Fault { get; set; }

    /// <summary>Thrown by the next saves, after half the file is written.</summary>
    public Exception? SaveFault { get; set; }

    /// <summary>Set, a load waits inside the loader until it is signalled, so a test can have a second thread ask meanwhile.</summary>
    public ManualResetEventSlim? Gate { get; set; }

    /// <summary>Released once for each load that entered the loader.</summary>
    public SemaphoreSlim Entered { get; } = new SemaphoreSlim(0);

    /// <summary>Set, a file whose text starts with '@' loads the shout the rest names first, as a material loads its parent.</summary>
    public ResourceManager? Resources { get; set; }

    public bool CanSave => true;

    public Shout Load(Stream file, string path)
    {
        Interlocked.Increment(ref _loads);
        Entered.Release();
        Gate?.Wait();
        if (Fault != null)
        {
            throw Fault;
        }

        StreamReader reader = new StreamReader(file, Encoding.UTF8);
        string text = reader.ReadToEnd();
        if (Resources != null && text.StartsWith('@'))
        {
            Shout named = Resources.Load<Shout>(text.Substring(1));
            text = named.Text;
        }

        Shout shout = new Shout();
        shout.Text = text.ToUpperInvariant();
        return shout;
    }

    public void Save(Shout resource, Stream file)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(resource.Text.ToLowerInvariant());
        Exception? fault = SaveFault;
        if (fault is not null)
        {
            file.Write(bytes, 0, bytes.Length / 2);
            throw fault;
        }

        file.Write(bytes);
    }
}
