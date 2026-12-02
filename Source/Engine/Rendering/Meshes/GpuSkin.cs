using FlickerVoid.Engine.Graphics.Buffers;

namespace FlickerVoid.Engine.Rendering.Meshes;

/// <summary>
/// A skinned part's joints and weights on the GPU: how many joints a vertex takes, how they blend, where the blend bytes of a
/// mixed part start, and how many of the rig's joints a pose needs for it.
/// </summary>
internal sealed record GpuSkin(IBuffer Buffer, int Influences, SkinMethod Method, uint BlendsOffset, int JointCount);
