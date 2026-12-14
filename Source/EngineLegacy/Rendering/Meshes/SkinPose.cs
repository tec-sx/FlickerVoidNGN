namespace FlickerVoid.EngineLegacy.Rendering.Meshes;

/// <summary>
/// Where a posed mesh's joints sit in the frame's <see cref="SkinPalette"/>, in joints: its first joint, how many, its first
/// scale or -1 when its joints don't scale, whether the pose changed since the frame before, and its place among the frame's
/// poses; and where its morph weights sit, -1 for a mesh without morphs, and how many.
/// </summary>
public readonly record struct SkinPose(int JointOffset, int JointCount, int ScaleOffset, bool Changed, int Index)
{
    public int MorphOffset { get; init; } = -1;

    public int MorphCount { get; init; }
}
