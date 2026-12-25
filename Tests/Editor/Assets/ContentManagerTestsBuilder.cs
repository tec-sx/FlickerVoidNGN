using System;
using System.IO;

using Straylight.Tools.Builder.Formats;

namespace Straylight.Editor.Assets.Tests;

/// <summary>Builds a content manager over a temporary built content folder and the temporary source folder it was copied from.</summary>
internal sealed class ContentManagerTestsBuilder : IDisposable
{
    private readonly string _folder;

    public ContentManagerTestsBuilder()
    {
        string name = Path.GetRandomFileName();
        _folder = Path.Combine(Path.GetTempPath(), name);
        Directory.CreateDirectory(Built);
        Directory.CreateDirectory(Source);
        Directory.CreateDirectory(Config);
        Directory.CreateDirectory(Module);
        string[] manifest = new string[]
        {
            "engine=" + _folder + "|Engine/Rendering",
            "engine=" + _folder + "|Extensions/Props",
            "engine=" + _folder + "|Kits/Map",
            "folder=" + Source + "|",
            "folder=" + Config + "|Config",
            "folder=" + Module + "|Kits/Handling",
        };
        File.WriteAllLines(Path.Combine(Built, ContentBuildManifest.FileName), manifest);
    }

    public string Built
    {
        get { return Path.Combine(_folder, "Built"); }
    }

    public string Source
    {
        get { return Path.Combine(_folder, "Source"); }
    }

    /// <summary>The project's second source folder, built into the Config folder of the content.</summary>
    public string Config
    {
        get { return Path.Combine(_folder, "Config"); }
    }

    /// <summary>The content of a kit copied into the project, which another kit's, still the engine's, is built beside.</summary>
    public string Module
    {
        get { return Path.Combine(_folder, "Handling", "Content"); }
    }

    public ContentManager Build()
    {
        return new ContentManager(Built);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, true);
    }
}
