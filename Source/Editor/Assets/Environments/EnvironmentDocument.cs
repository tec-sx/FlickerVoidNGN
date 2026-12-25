using System.Text;

using Straylight.Editor.Core.Environments;

namespace Straylight.Editor.Assets.Environments;

/// <summary>
/// An environment file being edited: the Day dock edits <see cref="Environment"/> in place, and <see cref="Hold"/> keeps it unsaved
/// in the content, one undo step in the file's history each time, until it is saved or discarded.
/// </summary>
public sealed class EnvironmentDocument
{
    private readonly UnsavedContent _content;

    public EnvironmentDocument(UnsavedContent content, string path)
    {
        _content = content;
        Path = path;
        byte[] contents = content.Read(path);
        Environment = Read(contents);
    }

    public string Path { get; }

    public EnvironmentCurves Environment { get; }

    /// <summary>Keeps the environment as the file's unsaved contents.</summary>
    public void Hold()
    {
        byte[] contents = Write(Environment);
        _content.Edit(Path, contents, Rewrite);
    }

    private static EnvironmentCurves Read(byte[] contents)
    {
        string text = Encoding.UTF8.GetString(contents);
        return EnvironmentCurves.Read(text);
    }

    private static byte[] Write(EnvironmentCurves environment)
    {
        string text = environment.Write();
        return Encoding.UTF8.GetBytes(text);
    }

    private static byte[] Rewrite(byte[] contents)
    {
        EnvironmentCurves read = Read(contents);
        return Write(read);
    }
}
