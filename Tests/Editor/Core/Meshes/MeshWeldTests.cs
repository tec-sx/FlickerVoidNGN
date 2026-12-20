using Straylight.Editor.Core.Meshes;
using Straylight.Framework.Presentation.Solids;

namespace Straylight.Editor.Core.Tests.Meshes;

public sealed class MeshWeldTests
{
    private readonly SolidMesh _box = MeshTestsBuilder.Box();

    [Fact]
    public void ALoopCutCloseToTheEdgeWeldsOntoThePointsThereAndTheBoxIsBack()
    {
        MeshResult? cut = MeshLoopCut.Cut(_box, SolidEdge.Of(0, 1), 1, 0.96f);

        MeshResult? result = MeshWeld.NewPointsToNearest(cut!, _box.Points.Count, 0.05f);

        result.Should().NotBeNull();
        result!.Solid.Points.Count.Should().Be(8);
        result.Solid.Faces.Count.Should().Be(6, "the thin strip the cut made is gone");
    }

    [Fact]
    public void ALoopCutFarFromThePointsKeepsAllItsPoints()
    {
        MeshResult? cut = MeshLoopCut.Cut(_box, SolidEdge.Of(0, 1), 1, 0);

        MeshResult? result = MeshWeld.NewPointsToNearest(cut!, _box.Points.Count, 0.05f);

        result.Should().BeSameAs(cut, "nothing is near enough to weld");
    }
}
