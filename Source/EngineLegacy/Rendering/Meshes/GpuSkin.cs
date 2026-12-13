using FlickerVoid.EngineLegacy.Graphics.Buffers;

namespace FlickerVoid.EngineLegacy.Rendering.Meshes;

/// <summary>
/// A skinned part's joints and weights on the GPU: how many joints a vertex takes, how they blend, where the blend bytes of a
/// mixed part start, how many of the rig's joints a pose needs for it, and where its morphs' moves start,
/// <see cref="JointBuffers.None"/> for a part no morph moves.
/// </summary>
internal sealed record GpuSkin(IBuffer Buffer, int Influences, SkinMethod Method, uint BlendsOffset, int JointCount)
{
    public uint MorphsOffset { get; init; } = JointBuffers.None;

    /// <summary>How many of the rig's morphs the part's moves name, so a pose with fewer weights is not read past its end.</summary>
    public int MorphCount { get; init; }
}
