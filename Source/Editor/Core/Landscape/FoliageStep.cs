using System.Collections.Generic;

using Straylight.Editor.Core.Undo;

namespace Straylight.Editor.Core.Landscape;

/// <summary>One stroke over the painted plants: the cells it changed, as they were before it and after.</summary>
public sealed class FoliageStep : UndoStep
{
    private const int CopyBytes = 12;

    private readonly FoliageDocument _document;
    private readonly List<FieldCellEdit> _edits;

    public FoliageStep(string name, FoliageDocument document, List<FieldCellEdit> edits)
        : base(name)
    {
        _document = document;
        _edits = edits;
    }

    public override long Size
    {
        get
        {
            long copies = 0;
            for (int i = 0; i < _edits.Count; i++)
            {
                copies += _edits[i].Before.Length + _edits[i].After.Length;
            }

            return copies * CopyBytes;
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
        _document.Paste(_edits, false);
    }

    public override void Redo()
    {
        _document.Paste(_edits, true);
    }
}
