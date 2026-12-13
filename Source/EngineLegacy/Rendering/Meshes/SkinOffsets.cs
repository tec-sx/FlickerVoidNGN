namespace FlickerVoid.EngineLegacy.Rendering.Meshes;

/// <summary>
/// Where a pose's joints, its scales and its morph weights start in a joint buffer, in bytes; the scales and weights
/// <see cref="JointBuffers.None"/> for none.
/// </summary>
internal readonly record struct SkinOffsets(uint Joints, uint Scales, uint Morphs);
