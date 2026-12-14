using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.Tools.Builder.Models;

namespace FlickerVoid.Tools.Builder.Tests.Models;

public sealed class MeshSimplifierTests
{
    private readonly MeshSimplifierTestsBuilder _builder = new();

    [Fact]
    public void KeepsAboutTheShareOfTrianglesAskedForAndNamesTheLevel()
    {
        MeshPart grid = _builder.MakeGrid();

        MeshPart simplified = MeshSimplifier.Simplify(grid, 0.25f, 2);

        int triangles = grid.Indices.Length / 3;
        (simplified.Indices.Length / 3).Should().BeLessThanOrEqualTo(triangles / 4).And.BePositive();
        simplified.Nodes.Should().Equal("Body_LOD2", "Hero");
        simplified.Material.Should().BeSameAs(grid.Material);
    }

    [Fact]
    public void KeepsOnlyTheVerticesItsTrianglesUseWithTheirOwnSkinWeights()
    {
        MeshPart grid = _builder.MakeGrid();

        MeshPart simplified = MeshSimplifier.Simplify(grid, 0.25f, 1);

        simplified.Vertices.Length.Should().BeLessThan(grid.Vertices.Length);
        simplified.Indices.Should().OnlyContain(index => index < simplified.Vertices.Length);
        simplified.Skin!.VertexCount.Should().Be(simplified.Vertices.Length);
        for (int vertex = 0; vertex < simplified.Vertices.Length; vertex++)
        {
            int joint = simplified.Skin.Data[vertex * simplified.Skin.Stride];
            int expected = simplified.Vertices[vertex].Position.X < 0.5f ? 0 : 1;
            joint.Should().Be(expected, "a vertex keeps the joint it had");
        }
    }
}
