using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Meshes;

/// <summary>What a vertex has besides its position, in a stream of their own beside the positions: its normal and texture coordinates, 20 bytes.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct VertexAttributes
{
    public const int Size = 20;

    public Vector3 Normal;
    public Vector2 Uv;

    public VertexAttributes(Vector3 normal, Vector2 uv)
    {
        Normal = normal;
        Uv = uv;
    }
}
