using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Geometry;

/// <summary>
/// A draw's record in the frame buffer, which Draw.hlsl reads by the draw's number: where its mesh stands this frame and the
/// frame before, its looks, its outline's colour (none when transparent), the buffer its vertices lie in and where its positions, those
/// of the frame before and its attributes start there, its painting, its material, its flags, the buffer of its indices for rays to find
/// a hit triangle's corners, for a batch's part its copies' smallest and largest size as two halves, the centre of its box with how
/// wholly it takes that depth for the depth tone, for a gathering of instanced skins where its part's skin starts among its vertices, its
/// first copy and its morph moves (None for none), then its part's first vertex in the mesh and its first index in the buffer, which
/// rays add to the triangle they hit. 240 bytes.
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
    public uint Positions;
    public uint PreviousPositions;
    public uint Attributes;
    public uint Texture;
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
    public uint FirstVertex;
    public uint FirstIndex;
}
