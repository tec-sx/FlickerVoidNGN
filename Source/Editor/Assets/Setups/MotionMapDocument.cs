using System.IO;

using Straylight.Editor.Core.Setups.Files;
using Straylight.Framework.Animation.Logic;

namespace Straylight.Editor.Assets.Setups;

/// <summary>
/// A motion map file (<c>.slmotions</c>) being edited in the setup editor's Motion map view: edited in place, kept unsaved in the
/// content by <see cref="Hold"/> until it is saved or discarded. Throws <see cref="InvalidDataException"/> when the file can't be read.
/// </summary>
public sealed class MotionMapDocument
{
    private readonly UnsavedContent _content;
    private readonly SetupTypes _types;

    public MotionMapDocument(UnsavedContent content, SetupTypes types, string path)
    {
        _content = content;
        _types = types;
        Path = path;
        byte[] bytes = content.Read(path);
        Map = types.ReadMotionMap(path, bytes);
    }

    public string Path { get; }

    public MotionMapFile Map { get; }

    public void Hold()
    {
        byte[] contents = _types.Write(Map);
        _content.Edit(Path, contents, Rewrite);
    }

    private byte[] Rewrite(byte[] contents)
    {
        MotionMapFile read = _types.ReadMotionMap(Path, contents);
        return _types.Write(read);
    }
}
