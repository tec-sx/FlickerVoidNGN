using FlickerVoid.Engine.Graphics.Buffers;

namespace FlickerVoid.Engine.Rendering.Meshes;

/// <summary>
/// What a part's instanced skins draw with this frame: the frame's skinned copies, where the part's start and how many it has,
/// the first <paramref name="InView"/> of them being those the view sees, which shadows draw with the rest, and the most joints
/// their vertices blend.
/// </summary>
internal sealed record SkinnedCopyDraw(IBuffer Copies, int First, int Count, int InView, int MaxWeights);
