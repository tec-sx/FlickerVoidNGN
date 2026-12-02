namespace FlickerVoid.Engine.Rendering.Meshes;

/// <summary>A model's parts on the GPU.</summary>
internal sealed record GpuModel(IReadOnlyList<GpuMeshPart> Parts)
{
    /// <summary>Whether any part is skinned, so a pose moves it.</summary>
    public bool IsSkinned => JointCount > 0;

    /// <summary>How many of the rig's joints a pose needs for every skinned part; 0 for a rigid model.</summary>
    public int JointCount { get; } = CountJoints(Parts);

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
}
