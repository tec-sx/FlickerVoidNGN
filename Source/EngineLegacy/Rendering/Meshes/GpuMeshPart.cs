using System.Numerics;

using FlickerVoid.EngineLegacy.Graphics.Buffers;
using FlickerVoid.EngineLegacy.Graphics.Textures;
using FlickerVoid.EngineLegacy.Runtime.Geometry;

namespace FlickerVoid.EngineLegacy.Rendering.Meshes;

/// <summary>
/// A mesh part uploaded to the GPU, with its joints and weights when it is skinned, and the box around its vertices in the model's
/// space; the texture belongs to the part unless it is the shared white one.
/// </summary>
internal sealed record GpuMeshPart(IBuffer Vertices, int VertexCount, IBuffer Indices, int IndexCount, GpuSkin? Skin, ITexture? Texture, Vector4 BaseColor, Bounds Bounds) : IDisposable
{
    public void Dispose()
    {
        Texture?.Dispose();
        Skin?.Buffer.Dispose();
        Indices.Dispose();
        Vertices.Dispose();
    }
}

