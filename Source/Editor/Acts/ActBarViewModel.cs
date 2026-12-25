using System.Collections.Generic;

using Avalonia.Media;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Acts;

namespace Straylight.Editor.Acts;

/// <summary>The bar over the stage: the versions, why each can't play with those who stand there, and what to try them on.</summary>
public sealed class ActBarViewModel : ObservableObject
{
    public ActBarViewModel(ActEditorViewModel editor, ActStage stage)
    {
        Editor = editor;
        IReadOnlyList<ActPiece> pieces = stage.Pieces;
        Geometry[] icons = new Geometry[] { LucideIcons.DrawWall, LucideIcons.Prop, LucideIcons.Steps };
        ActPieceRow[] rows = new ActPieceRow[pieces.Count];
        for (int i = 0; i < rows.Length; i++)
        {
            rows[i] = new ActPieceRow(stage, pieces[i], icons[i]);
        }

        Pieces = rows;
    }

    public ActEditorViewModel Editor { get; }

    public IReadOnlyList<ActPieceRow> Pieces { get; }
}
