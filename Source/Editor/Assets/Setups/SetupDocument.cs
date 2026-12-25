using System.IO;

using Straylight.Editor.Core.Setups.Files;
using Straylight.Framework.Animation.Graphs;

namespace Straylight.Editor.Assets.Setups;

/// <summary>
/// An animation setup file (<c>.slanim</c>) being edited: the setup editor edits <see cref="Setup"/> in place, and
/// <see cref="Hold"/> keeps it unsaved in the content until it is saved or discarded. Throws <see cref="InvalidDataException"/>
/// when the file can't be read.
/// </summary>
public sealed class SetupDocument
{
    private readonly UnsavedContent _content;
    private readonly SetupTypes _types;

    public SetupDocument(UnsavedContent content, SetupTypes types, string path)
    {
        _content = content;
        _types = types;
        Path = path;
        byte[] bytes = content.Read(path);
        Setup = types.ReadSetup(path, bytes);
    }

    public string Path { get; }

    public PoseGraphFile Setup { get; }

    /// <summary>Keeps the setup as the file's unsaved contents, one undo step.</summary>
    public void Hold()
    {
        byte[] contents = _types.Write(Setup);
        _content.Edit(Path, contents, Rewrite);
    }

    private byte[] Rewrite(byte[] contents)
    {
        PoseGraphFile read = _types.ReadSetup(Path, contents);
        return _types.Write(read);
    }
}
