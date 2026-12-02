namespace FlickerVoid.Engine.Rendering.Meshes;

/// <summary>Where a pose's joints and its scales start in a joint buffer, in bytes; the scales <see cref="JointBuffers.None"/> for none.</summary>
internal readonly record struct SkinOffsets(uint Joints, uint Scales);
