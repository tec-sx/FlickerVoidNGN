using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.EngineLegacy.Animation.Logic;

namespace FlickerVoid.EditorLegacy.Core.Setups;

/// <summary>A note on the machine's canvas: where it stands and what it says, each edit reported to <paramref name="edited"/>.</summary>
public sealed partial class SetupCommentNode(SetupComment comment, Action edited) : ObservableObject
{
    public SetupComment Comment { get; } = comment;

    public double X => Comment.X;

    public double Y => Comment.Y;

    public string Text
    {
        get => Comment.Text;
        set
        {
            if (Comment.Text != value)
            {
                Comment.Text = value;
                OnPropertyChanged();
                edited();
            }
        }
    }

    internal void MoveTo(double x, double y)
    {
        Comment.X = (float)x;
        Comment.Y = (float)y;
        OnPropertyChanged(nameof(X));
        OnPropertyChanged(nameof(Y));
    }
}
