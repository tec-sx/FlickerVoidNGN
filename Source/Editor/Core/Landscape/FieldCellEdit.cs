using System;

using Straylight.Extensions.Foliage.Placing;

namespace Straylight.Editor.Core.Landscape;

/// <summary>What a stroke made of one cell of painted plants.</summary>
public sealed class FieldCellEdit
{
    public FieldCellEdit(int column, int row, FieldCopy[] before)
    {
        Column = column;
        Row = row;
        Before = before;
    }

    public int Column { get; }

    public int Row { get; }

    public FieldCopy[] Before { get; }

    public FieldCopy[] After { get; set; } = Array.Empty<FieldCopy>();
}
