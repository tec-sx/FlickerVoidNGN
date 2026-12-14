using System.Numerics;

namespace FlickerVoid.EngineLegacy.Interaction.Interactables;

/// <summary>Where a hinged leaf is used and what it sweeps, from the foot of its hinge, the foot of its free edge and its height.</summary>
public static class DoorUse
{
    /// <summary>How far in from the free edge a leaf without a handle is touched, in metres.</summary>
    public const float HandleInset = 0.1f;

    /// <summary>
    /// A door's use point and sweep: touched at its handle, or <see cref="HandleInset"/> in from its free edge at half its height, and
    /// anywhere up the leaf; facing across the leaf and used from both sides; sweeping the side <paramref name="openDegrees"/> turns
    /// the leaf to about +Y.
    /// </summary>
    public static void Describe(Vector3 hinge, Vector3 free, float height, Vector3? handle, float openDegrees, out UsePoint use, out UseSweep sweep)
    {
        Vector3 along = free - hinge;
        along.Y = 0;
        float radius = along.Length();
        Vector3 toFree = Vector3.UnitX;
        if (radius > 1e-6f)
        {
            toFree = along / radius;
        }

        Vector3 offset = hinge + (toFree * MathF.Max(radius - HandleInset, 0)) + (Vector3.UnitY * (height / 2));
        if (handle is { } held)
        {
            offset = held;
        }

        // Turning about +Y by a small positive angle moves the free edge this way.
        Vector3 face = new(toFree.Z, 0, -toFree.X);
        float up = offset.Y - hinge.Y;
        float above = height - up;
        float span = MathF.Max(MathF.Min(up, above), 0);
        use = new UsePoint { Offset = offset, Face = face, TwoSided = true, Span = span, Kind = InteractableKinds.Door };
        sweep = new UseSweep { Pivot = hinge, Radius = radius, Front = openDegrees > 0 };
    }
}
