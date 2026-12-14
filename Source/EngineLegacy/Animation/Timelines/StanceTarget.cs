using System.Numerics;

using Arch.Core;

using FlickerVoid.EngineLegacy.Interaction.Interactables;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Animation.Timelines;

/// <summary>
/// What a stance reads of what it reaches, in the world: the point, how far above and below it may be touched as well, the way its
/// face points (flat; zero for none) and whether it is used from both sides, an exact spot to stand on, and the ground its leaf sweeps.
/// </summary>
public readonly record struct StanceTarget
{
    public Vector3 Reach { get; init; }

    public float Span { get; init; }

    public Vector3 Face { get; init; }

    public bool TwoSided { get; init; }

    public Vector3? Stand { get; init; }

    public bool HasSweep { get; init; }

    /// <summary>The foot of the swinging leaf's hinge.</summary>
    public Vector3 Pivot { get; init; }

    public float Radius { get; init; }

    /// <summary>Whether the leaf sweeps the side its face points to, or the side behind.</summary>
    public bool SweepsFront { get; init; }

    /// <summary>The target reached at <paramref name="point"/>, with its <see cref="UsePoint"/> and <see cref="UseSweep"/> turned into the world.</summary>
    public static StanceTarget From(World world, Entity target, Vector3 point)
    {
        StanceTarget found = new() { Reach = point };
        if (!world.IsAlive(target) || !world.TryGet(target, out Transform transform))
        {
            return found;
        }

        Matrix4x4 toWorld = transform.ToMatrix();
        if (world.TryGet(target, out UsePoint use))
        {
            Vector3 face = Vector3.Transform(use.Face, transform.Rotation);
            face.Y = 0;
            Vector3? stand = null;
            if (use.Stand is { } spot)
            {
                stand = Vector3.Transform(spot, toWorld);
            }

            found = found with { Span = use.Span * transform.Scale.Y, Face = face, TwoSided = use.TwoSided, Stand = stand };
        }

        if (world.TryGet(target, out UseSweep sweep))
        {
            Vector3 pivot = Vector3.Transform(sweep.Pivot, toWorld);
            float scale = MathF.Max(transform.Scale.X, transform.Scale.Z);
            found = found with { HasSweep = true, Pivot = pivot, Radius = sweep.Radius * scale, SweepsFront = sweep.Front };
        }

        return found;
    }
}
