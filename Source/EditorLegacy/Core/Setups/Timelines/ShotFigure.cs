using System.Numerics;

using FlickerVoid.EditorLegacy.Core.Setups.Live;

namespace FlickerVoid.EditorLegacy.Core.Setups.Timelines;

/// <summary>
/// A character drawn in the Timelines view's preview: its binding, the level's entity it is shown with, its joints in the world, the
/// way it faces and its joints' names; a ghost is its pose a moment before.
/// </summary>
public sealed record ShotFigure(string Binding, string Name, LivePose Pose, bool IsGhost, Vector3 Forward, IReadOnlyList<string> JointNames)
{
    /// <summary>Metres from its feet to its highest joint, which its bones and head are drawn in proportion to.</summary>
    public float Height { get; init; }

    /// <summary>The limbs its character file names, which it reaches with.</summary>
    public IReadOnlyList<string> Limbs { get; init; } = [];
}
