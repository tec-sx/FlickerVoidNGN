using System.Numerics;

namespace FlickerVoid.EditorLegacy.Core.Setups.Timelines;

/// <summary>
/// A place marked in the Timelines view's preview, in the world, with the way it faces (flat; zero for none); chosen when the
/// selected clip names it.
/// </summary>
public sealed record ShotMark(string Label, Vector3 Position, ShotMarkKind Kind, bool IsChosen)
{
    public Vector3 Facing { get; init; }
}
