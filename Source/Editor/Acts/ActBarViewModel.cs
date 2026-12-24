using System.ComponentModel;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Acts;

namespace Straylight.Editor.Acts;

/// <summary>The bar over the stage: the versions, why each can't play with those who stand there, and a wall to try them beside.</summary>
public sealed class ActBarViewModel : ObservableObject
{
    private readonly ActStage _stage;

    public ActBarViewModel(ActEditorViewModel editor, ActStage stage)
    {
        Editor = editor;
        _stage = stage;
    }

    public ActEditorViewModel Editor { get; }

    public bool HasWall
    {
        get { return _stage.HasWall; }
        set
        {
            _stage.HasWall = value;
            OnPropertyChanged(nameof(HasWall));
        }
    }
}
