namespace FlickerVoid.Engine.Rendering.Meshes;

/// <summary>
/// Where a posed mesh's joints sit in the frame's <see cref="SkinPalette"/>, in joints: its first joint, how many, its first
/// scale or -1 when its joints don't scale, and whether the pose changed since the frame before.
/// </summary>
public readonly record struct SkinPose(int JointOffset, int JointCount, int ScaleOffset, bool Changed);
