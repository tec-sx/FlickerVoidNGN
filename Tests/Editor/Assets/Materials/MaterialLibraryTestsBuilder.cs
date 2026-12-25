using System;
using System.IO;

using Straylight.Editor.Assets;
using Straylight.Editor.Assets.Materials;

namespace Straylight.Editor.Assets.Tests.Materials;

/// <summary>Builds a material library over a temporary content folder and a temporary built content folder.</summary>
internal sealed class MaterialLibraryTestsBuilder : IDisposable
{
    private readonly MaterialBrowserTestsBuilder _content = new MaterialBrowserTestsBuilder();
    private readonly MaterialBrowserTestsBuilder _built = new MaterialBrowserTestsBuilder();
    private UnsavedContent? _unsaved;

    public UnsavedContent Content
    {
        get
        {
            if (_unsaved is null)
            {
                _unsaved = new UnsavedContent(new ContentManager(_content.Folder));
            }

            return _unsaved;
        }
    }

    public MaterialLibraryTestsBuilder WithFile(string path, string text)
    {
        _content.WithFile(path, text);
        return this;
    }

    public MaterialLibraryTestsBuilder WithBuilt(string path, string text)
    {
        _built.WithFile(path, text);
        return this;
    }

    public MaterialLibrary Build()
    {
        return new MaterialLibrary(Content, _built.Folder);
    }

    public void Dispose()
    {
        _content.Dispose();
        _built.Dispose();
    }
}
