using Avalonia.Media;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Acts;

namespace Straylight.Editor.Acts;

/// <summary>A switch over the stage that puts a piece of a level there to try the versions on.</summary>
public sealed class ActPieceRow : ObservableObject
{
    private readonly ActStage _stage;
    private readonly ActPiece _piece;

    public ActPieceRow(ActStage stage, ActPiece piece, Geometry icon)
    {
        _stage = stage;
        _piece = piece;
        Icon = icon;
    }

    public string Name
    {
        get { return _piece.Name; }
    }

    public Geometry Icon { get; }

    public bool IsThere
    {
        get { return _piece.IsThere; }
        set
        {
            _stage.PutPiece(_piece, value);
            OnPropertyChanged(nameof(IsThere));
        }
    }
}
