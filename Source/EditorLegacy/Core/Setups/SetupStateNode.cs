using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.EngineLegacy.Animation.Logic;

namespace FlickerVoid.EditorLegacy.Core.Setups;

/// <summary>A state of the machine on the canvas: its name, the scope it plays into, its place and its rows, and whether it plays live.</summary>
public sealed partial class SetupStateNode(string name, SetupState state, string scope, IReadOnlyList<SetupStateRow> rows) : ObservableObject
{
    public const double Width = 220;

    public const double HeaderHeight = 24;

    public const double RowHeight = 20;

    public string Name { get; } = name;

    public SetupState State { get; } = state;

    public string Scope { get; } = scope;

    public IReadOnlyList<SetupStateRow> Rows { get; } = rows;

    /// <summary>
    /// What the state is, which tints its header: <c>SetupLoop</c> for one that plays on (standing, moving), <c>SetupAction</c> for
    /// one left when its play is done, <c>SetupTag</c> for one entered on a tag the game gives (talking).
    /// </summary>
    public string Kind { get; init; } = "SetupLoop";

    public double X => State.X;

    public double Y => State.Y;

    public double Height => HeaderHeight + (Rows.Count * RowHeight) + 6;

    public double CenterY => Y + (Height / 2);

    [ObservableProperty]
    public partial bool IsEntry { get; set; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>Whether the live character's machine is in this state now.</summary>
    [ObservableProperty]
    public partial bool IsLive { get; set; }

    /// <summary>How far the live character is into this loop of what the state plays, or empty.</summary>
    [ObservableProperty]
    public partial string LiveTime { get; set; } = "";

    /// <summary>How long the live character has been in the state, or empty.</summary>
    [ObservableProperty]
    public partial string LiveStateTime { get; set; } = "";

    /// <summary>The variation the live character plays, or empty.</summary>
    [ObservableProperty]
    public partial string LiveRow { get; set; } = "";

    partial void OnLiveRowChanged(string value)
    {
        foreach (SetupStateRow row in Rows)
        {
            row.IsLive = row.Name == value;
        }
    }

    internal void MoveTo(double x, double y)
    {
        State.X = (float)x;
        State.Y = (float)y;
        OnPropertyChanged(nameof(X));
        OnPropertyChanged(nameof(Y));
    }
}
