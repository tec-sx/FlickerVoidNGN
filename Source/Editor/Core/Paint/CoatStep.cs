using System.Collections.Generic;

using Straylight.Editor.Core.Undo;

namespace Straylight.Editor.Core.Paint;

/// <summary>One stroke over a thing's paint: the bricks it changed, as they were before it and after.</summary>
public sealed class CoatStep : UndoStep
{
    private readonly CoatDocument _document;
    private readonly string _path;
    private readonly List<CoatBrickEdit> _edits;

    public CoatStep(string name, CoatDocument document, string path, List<CoatBrickEdit> edits)
        : base(name)
    {
        _document = document;
        _path = path;
        _edits = edits;
    }

    public override long Size
    {
        get
        {
            long bytes = 0;
            for (int index = 0; index < _edits.Count; index++)
            {
                bytes += _edits[index].Before.Length + _edits[index].After.Length;
            }

            return bytes;
        }
    }

    public override bool IsShown
    {
        get { return true; }
    }

    public override bool ShowsItself
    {
        get { return true; }
    }

    public override void Undo()
    {
        _document.Paste(_path, _edits, false);
    }

    public override void Redo()
    {
        _document.Paste(_path, _edits, true);
    }
}
