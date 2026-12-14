using System.Numerics;

using FlickerVoid.EngineLegacy.Interaction.Interactables;

namespace FlickerVoid.EngineLegacy.Creations;

/// <summary>Where a creation's door part is used and what its leaf sweeps, from its joint and its mesh, in the part's own space.</summary>
public static class DoorUses
{
    /// <summary>
    /// The door's use point and, for a leaf hinged about an upright axis, its sweep: the hinge is the joint's pivot at the leaf's
    /// foot, the free edge the far end of the leaf's longer flat side, and it opens the way its joint's open limit turns it; any
    /// other door is reached at its handle or its middle and sweeps nothing.
    /// </summary>
    public static void Describe(SolidPart door, PartJoint joint, Vector3? handle, out UsePoint use, out UseSweep? sweep)
    {
        sweep = null;
        Vector3 axis = joint.Axis;
        if (axis.LengthSquared() > 0)
        {
            axis = Vector3.Normalize(axis);
        }

        if (joint.Kind != JointKind.Hinge || MathF.Abs(axis.Y) < 0.99f || door.Mesh.Points.Count == 0)
        {
            Vector3 middle = handle ?? door.GetMiddle();
            use = new UsePoint { Offset = middle, Kind = InteractableKinds.Door };
            return;
        }

        Matrix4x4 place = door.Place.ToMatrix();
        Matrix4x4.Invert(place, out Matrix4x4 toPart);
        Vector3 pivot = Vector3.Transform(joint.Pivot, toPart);
        Vector3 low = door.Mesh.Points[0];
        Vector3 high = low;
        foreach (Vector3 point in door.Mesh.Points)
        {
            low = Vector3.Min(low, point);
            high = Vector3.Max(high, point);
        }

        Vector3 hinge = new(pivot.X, low.Y, pivot.Z);
        Vector3 free;
        if (high.X - low.X >= high.Z - low.Z)
        {
            float x = Farther(low.X, high.X, pivot.X);
            free = new Vector3(x, low.Y, (low.Z + high.Z) / 2);
        }
        else
        {
            float z = Farther(low.Z, high.Z, pivot.Z);
            free = new Vector3((low.X + high.X) / 2, low.Y, z);
        }

        float open = joint.GetOpenPosition() * MathF.Sign(axis.Y);
        DoorUse.Describe(hinge, free, high.Y - low.Y, handle, open, out use, out UseSweep swept);
        sweep = swept;
    }

    private static float Farther(float low, float high, float from)
    {
        if (MathF.Abs(high - from) >= MathF.Abs(low - from))
        {
            return high;
        }

        return low;
    }
}
