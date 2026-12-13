using System.Numerics;

using FlickerVoid.EngineLegacy.Graphics.Buffers;
using FlickerVoid.EngineLegacy.Rendering.Extraction;
using FlickerVoid.EngineLegacy.Rendering.Instancing;
using FlickerVoid.EngineLegacy.Rendering.Materials;
using FlickerVoid.EngineLegacy.Rendering.Outlines;
using FlickerVoid.EngineLegacy.Runtime.Geometry;

namespace FlickerVoid.EngineLegacy.Rendering.Meshes;

/// <summary>
/// A part of a render mesh (by the mesh's id) to draw this frame, at its entity's world matrix, from its own vertices or the ones
/// skinning posed, with where it stood and how it was posed in the frame before, its material's parameters and its entity's
/// outline, if it has one, and its <see cref="MeshFlags"/>; the box around it in the world (for a posed part the box its skin
/// stays in, none when nothing gave one, so it is never culled), and whether the view draws it: neither shadow nor outline only,
/// and not culled. A part of an instance batch draws its
/// copies (<see cref="Instanced"/>) at the identity, and only the passes that draw copies draw it; so does a part's gathering of
/// instanced skins (<see cref="SkinnedCopies"/>), which rays leave out.
/// </summary>
internal readonly record struct MeshDraw(
    int Mesh,
    Matrix4x4 World,
    Matrix4x4 PreviousWorld,
    GpuMeshPart Part,
    IBuffer Vertices,
    IBuffer PreviousVertices,
    GpuMaterial Material,
    Outline? Outline,
    MeshFlags Flags,
    Bounds? Bounds,
    bool InView,
    InstancedDraw? Instanced = null)
{
    /// <summary>The instanced skins the draw gathers, which the vertex shaders skin; null for any other draw.</summary>
    public SkinnedCopyDraw? SkinnedCopies { get; init; }

    /// <summary>Whether a pose moves the part, so what is drawn of it, such as its shadow, is drawn anew every frame.</summary>
    public bool Posed { get; init; }

    /// <summary>Whether skinning writes the part's vertices this frame; a posed part whose pose did not change keeps them.</summary>
    public bool Skinned { get; init; }
}
