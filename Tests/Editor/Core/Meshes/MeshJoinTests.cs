using System.Collections.Generic;

using Straylight.Editor.Core.Meshes;

namespace Straylight.Editor.Core.Tests.Meshes;

public sealed class MeshJoinTests
{
    [Fact]
    public void TwoFacesThatMeetHaveOneRimInTheirWinding()
    {
        SolidMesh box = MeshJoinTestsBuilder.Box();
        HashSet<int> faces = MeshJoinTestsBuilder.Set(0, 2);

        int[]? rim = MeshJoin.GetRim(box, faces);

        rim.Should().NotBeNull();
        rim!.Should().BeEquivalentTo(new int[] { 1, 2, 3, 5, 6, 7 }, "the shared edge's ends go on round the rim");
    }

    [Fact]
    public void ABandRoundTheBoxHasTwoRimsSoItDoesNotJoin()
    {
        SolidMesh box = MeshJoinTestsBuilder.Box();
        HashSet<int> sides = MeshJoinTestsBuilder.Set(0, 1, 4, 5);

        int[]? rim = MeshJoin.GetRim(box, sides);

        rim.Should().BeNull();
    }

    [Fact]
    public void RegionsGroupFacesThatMeetAndJoinMakesOneFaceOfEach()
    {
        SolidMesh box = MeshJoinTestsBuilder.Box();
        HashSet<int> faces = MeshJoinTestsBuilder.Set(0, 2, 1);
        List<int> joined = new List<int>();

        List<List<int>> regions = MeshJoin.GetRegions(box, faces);
        SolidMesh? result = MeshJoin.Join(box, regions, joined);

        regions.Should().HaveCount(1);
        regions[0].Should().Equal(0, 1, 2);
        result!.Faces.Should().HaveCount(4);
        result.Points.Should().HaveCount(8, "a point inside would go, but every point is on the rim");
        joined.Should().HaveCount(1);
        result.IsClosed.Should().BeTrue();
    }
}
