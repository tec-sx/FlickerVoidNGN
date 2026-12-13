using FlickerVoid.EngineLegacy.Graphics.Buffers;

namespace FlickerVoid.EngineLegacy.Rendering.Meshes;

/// <summary>
/// The vertex buffer each part of an animated mesh is drawn from this frame and the one it was drawn from in the frame before:
/// the skinner's posed buffers for skinned parts, the part's own for the rest; and whether skinning writes them this frame, so
/// what is built from them, such as a traced structure, follows.
/// </summary>
internal readonly record struct PosedVertices(IBuffer[] Current, IBuffer[] Previous, bool Skinned);
