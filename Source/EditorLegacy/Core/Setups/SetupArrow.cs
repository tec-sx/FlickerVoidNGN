using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.EditorLegacy.Core.Flows;
using FlickerVoid.EngineLegacy.Animation.Logic;

namespace FlickerVoid.EditorLegacy.Core.Setups;

/// <summary>
/// A transition drawn on the canvas: a curve from the side of the state or group it leaves facing the state it enters, the two
/// curves of a pair of states that go both ways apart, and its label halfway; the arrows between two states share one card.
/// </summary>
public sealed partial class SetupArrow(SetupTransition transition, string label, FlowPoint start, FlowPoint end) : ObservableObject
{
    public SetupTransition Transition { get; } = transition;

    public string Label { get; } = label;

    public FlowPoint Start { get; } = start;

    public FlowPoint End { get; } = end;

    /// <summary>How far the curve bends out of each end, along the way it leaves and enters.</summary>
    public double Bend => Math.Max(40, Math.Abs(End.X - Start.X) / 2);

    public FlowPoint FirstControl => new(Start.X + (Direction * Bend), Start.Y);

    public FlowPoint SecondControl => new(End.X - (Direction * Bend), End.Y);

    /// <summary>Where the label stands: the curve's middle.</summary>
    public FlowPoint Middle => new((Start.X + End.X) / 2, (Start.Y + End.Y) / 2);

    /// <summary>The arrows whose rules this one's card shows, from the top: itself and those between the same two states; empty when another's card shows its rules.</summary>
    public IReadOnlyList<SetupArrow> Card { get; internal set; } = [];

    public bool ShowsCard => Card.Count > 0;

    /// <summary>Where the card stands: halfway between the middles of the arrows it shows.</summary>
    public FlowPoint CardMiddle { get; internal set; }

    /// <summary>Whether it points right, as its row on the card shows.</summary>
    public bool IsRightward => End.X >= Start.X;

    /// <summary>Whether its row on the card follows another's, under a line.</summary>
    public bool IsLaterRow { get; internal set; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>Whether the live character's machine is crossing it now.</summary>
    [ObservableProperty]
    public partial bool IsLive { get; set; }

    private double Direction => IsRightward ? 1 : -1;
}
