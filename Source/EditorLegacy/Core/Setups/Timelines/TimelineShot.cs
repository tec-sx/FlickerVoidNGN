using System.Numerics;

namespace FlickerVoid.EditorLegacy.Core.Setups.Timelines;

/// <summary>
/// What the Timelines view's preview draws at one time of the timeline: the bound characters, the other bound entities as boxes,
/// the places its clips name and the lines to them, and the point and radius the view frames, which stay as the timeline plays;
/// with a stance, how far the player stands from what it reaches and how far its limb falls short; the ground its target's leaf
/// sweeps; and whether the Use event has just passed.
/// </summary>
public sealed record TimelineShot(
    IReadOnlyList<ShotFigure> Figures,
    IReadOnlyList<ShotBox> Boxes,
    IReadOnlyList<ShotMark> Marks,
    IReadOnlyList<ShotLine> Lines,
    Vector3 Focus,
    float Radius)
{
    /// <summary>Metres, flat, from where the stance stands the player to what it reaches; negative without a stance.</summary>
    public float Stands { get; init; } = -1;

    /// <summary>Metres the stance's limb falls short of what it reaches; zero when it reaches it.</summary>
    public float Short { get; init; }

    public ShotArc? Sweep { get; init; }

    /// <summary>Whether the target is used from both sides of its face, so the player may come from the other.</summary>
    public bool HasOtherSide { get; init; }

    /// <summary>Whether the Use event passed a moment ago.</summary>
    public bool Used { get; init; }
}
