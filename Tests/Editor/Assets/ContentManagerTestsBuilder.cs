using System;
using System.IO;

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
    }

    public string Built
    {
        get { return Path.Combine(_folder, "Built"); }
    }

    public string Source
    {
        get { return Path.Combine(_folder, "Source"); }
    }

    public ContentManager Build()
    {
        return new ContentManager(Built, Source);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, true);
    }
}
