using System.Numerics;

using FlickerVoid.EngineLegacy.Rendering.Materials;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.Tools.Builder.Models;

namespace FlickerVoid.Tools.Builder.Tests.Models;

/// <summary>A flat skinned grid of quads, its left half on joint 0 and its right on joint 1, for the <see cref="MeshSimplifier"/> to simplify.</summary>
internal sealed class MeshSimplifierTestsBuilder
{
    private const int Cells = 16;

    public MeshPart MakeGrid()
    {
        int side = Cells + 1;
        MeshVertex[] vertices = new MeshVertex[side * side];
        int[] joints = new int[vertices.Length * 4];
        float[] weights = new float[vertices.Length * 4];
        for (int row = 0; row < side; row++)
        {
            for (int column = 0; column < side; column++)
            {
                int vertex = (row * side) + column;
                Vector3 position = new(column / (float)Cells, 0, row / (float)Cells);
                vertices[vertex] = new MeshVertex(position, Vector3.UnitY, new Vector2(position.X, position.Z));
                joints[vertex * 4] = column * 2 < Cells ? 0 : 1;
                weights[vertex * 4] = 1;
            }
        }

        List<uint> indices = [];
        for (int row = 0; row < Cells; row++)
        {
            for (int column = 0; column < Cells; column++)
            {
                uint corner = (uint)((row * side) + column);
                uint right = corner + 1;
                uint below = corner + (uint)side;
                indices.AddRange([corner, below, right, right, below, below + 1]);
            }
        }

        SkinData skin = SkinData.Pack(4, joints, weights);
        return new MeshPart(vertices, [.. indices], new MaterialData(Vector4.One, null)) { Skin = skin, Nodes = ["Body", "Hero"] };
    }
}
