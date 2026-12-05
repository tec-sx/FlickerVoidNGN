using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.Editor.Core.Flows;
using FlickerVoid.Engine.Animation.Logic;

namespace FlickerVoid.Editor.Core.Setups;

/// <summary>
/// A transition drawn on the canvas: a curve from the side of the state or group it leaves facing the state it enters, the two
/// curves of a pair of states that go both ways apart, and its label halfway.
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

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>Whether the live character's machine is crossing it now.</summary>
    [ObservableProperty]
    public partial bool IsLive { get; set; }

    private double Direction => End.X >= Start.X ? 1 : -1;
}
