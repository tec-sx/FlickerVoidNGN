using Straylight.Editor.Core.Undo;

namespace Straylight.Editor.Assets;

/// <summary>An edit of a content file held unsaved: the whole file before it (null when it wasn't on disk yet) and after it.</summary>
internal sealed class ContentStep(UnsavedContent content, string path, byte[]? before, byte[] after) : UndoStep($"Edit {System.IO.Path.GetFileNameWithoutExtension(path)}")
{
    private byte[] _after = after;

    private string File { get; } = path;

    public override long Size => (before?.Length ?? 0) + _after.Length;

    public override void Undo() => content.Restore(File, before);

    public override void Redo() => content.Restore(File, _after);

    public override bool TryMerge(UndoStep next)
    {
        if (next is not ContentStep step || step.File != File)
        {
            return false;
        }

        _after = step._after;
        return true;
    }
}
