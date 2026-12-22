using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Geometry;

/// <summary>
/// A draw's record in the frame buffer, which Draw.hlsl reads by the draw's number: where its mesh stands this frame and the
/// frame before, its positions then and now, its looks, its outline's colour (none when transparent), its flags, its indices for
/// rays to find a hit triangle's corners, the centre of its box with how wholly it takes that depth for the depth tone, for a
/// batch's part its copies' smallest and largest size as two halves, for a gathering of instanced skins its part's skin, its
/// first copy and its morph moves (None for none), then its attributes stream, its part's first vertex and its part's first index
/// in the mesh's indices, which rays add to the triangle they hit. 240 bytes.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct GpuDraw
{
    public const int Size = 240;

    public Matrix4x4 World;
    public Matrix4x4 PreviousWorld;
    public Vector4 BaseColor;
    public Vector4 OutlineColor;
    public uint Vertices;
    public uint PreviousVertices;
    public uint Texture;
    public uint Sampler;
    public uint Material;
    public uint Flags;
    public uint Indices;
    public uint Scales;
    public Vector3 Center;
    public float Wholeness;
    public uint Skin;
    public uint SkinShape;
    public uint BlendsOffset;
    public uint FirstCopy;
    public uint Morphs;
    public uint Attributes;
    public uint FirstVertex;
    public uint FirstIndex;
}
