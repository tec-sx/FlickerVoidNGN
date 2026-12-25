using System.IO;

using Straylight.Editor.Music.Files;

namespace Straylight.Editor.Assets.Music;

/// <summary>
/// A music or ambience file (<c>.slmusic</c>) being edited: the music editor edits <see cref="Arrangement"/> in place, and
/// <see cref="Hold"/> keeps it unsaved in the content until it is saved or discarded. Throws <see cref="InvalidDataException"/>
/// when the file can't be read.
/// </summary>
public sealed class MusicDocument
{
    private readonly UnsavedContent _content;

    public MusicDocument(UnsavedContent content, string path)
    {
        _content = content;
        Path = path;
        byte[] bytes = content.Read(path);
        Arrangement = MusicFiles.Read(bytes);
    }

    public string Path { get; }

    public MusicArrangement Arrangement { get; }

    /// <summary>Keeps the arrangement as the file's unsaved contents, one undo step.</summary>
    public void Hold()
    {
        byte[] contents = MusicFiles.Write(Arrangement);
        _content.Edit(Path, contents, Rewrite);
    }

    private static byte[] Rewrite(byte[] contents)
    {
        MusicArrangement read = MusicFiles.Read(contents);
        return MusicFiles.Write(read);
    }
}
