using FlickerVoid.EngineLegacy.Runtime.Geometry;

namespace FlickerVoid.EngineLegacy.Rendering.Meshes;

/// <summary>A model's parts on the GPU, with its levels of detail and the box round them all in its own space.</summary>
internal sealed record GpuModel(IReadOnlyList<GpuMeshPart> Parts)
{
    /// <summary>Whether any part is skinned, so a pose moves it.</summary>
    public bool IsSkinned => JointCount > 0;

    /// <summary>How many of the rig's joints a pose needs for every skinned part; 0 for a rigid model.</summary>
    public int JointCount { get; } = CountJoints(Parts);

    /// <summary>How many of the rig's morph weights a pose needs for every part; 0 for a model without morphs.</summary>
    public int MorphCount { get; } = CountMorphs(Parts);

    /// <summary>The parts each level of detail draws (<see cref="MeshLods"/>); one level of every part unless parts are named for levels.</summary>
    public MeshLevels Levels { get; init; } = MeshLevels.Whole(Parts.Count);

    /// <summary>The box round every part, in the model's space, which a mesh's size on screen is measured by.</summary>
    public Bounds Bounds { get; } = Enclose(Parts);

    private static int CountJoints(IReadOnlyList<GpuMeshPart> parts)
    {
        int count = 0;
        foreach (GpuMeshPart part in parts)
        {
            if (part.Skin is { } skin)
            {
                count = Math.Max(count, skin.JointCount);
            }
        }

        return count;
    }

    private static int CountMorphs(IReadOnlyList<GpuMeshPart> parts)
    {
        int count = 0;
        foreach (GpuMeshPart part in parts)
        {
            if (part.Skin is { } skin)
            {
                count = Math.Max(count, skin.MorphCount);
            }
        }

        return count;
    }

    private static Bounds Enclose(IReadOnlyList<GpuMeshPart> parts)
    {
        Bounds bounds = Bounds.Empty;
        foreach (GpuMeshPart part in parts)
        {
            bounds = bounds.Include(part.Bounds);
        }

        return bounds;
    }
}
