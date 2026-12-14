using System.Numerics;

using FlickerVoid.EngineLegacy.Rendering.Cameras;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Runtime.Geometry;

namespace FlickerVoid.EngineLegacy.Rendering.Tests.Meshes;

public sealed class MeshLodsTests
{
    [Theory]
    [InlineData("Body_LOD2", 2, "Body")]
    [InlineData("Body_lod1", 1, "Body")]
    [InlineData("Body", 0, "Body")]
    [InlineData("Body_LOD", 0, "Body_LOD")]
    public void ReadsAPartsLevelFromTheEndOfItsNodesName(string node, int level, string name)
    {
        int read = MeshLods.ReadLevel([node], out string named);

        read.Should().Be(level);
        named.Should().Be(name);
    }

    [Fact]
    public void ReadsTheLevelOfANodeAPartHangsUnder()
    {
        int read = MeshLods.ReadLevel(["Mesh", "Body_LOD1", "Root"], out string named);

        read.Should().Be(1);
        named.Should().Be("Body");
    }

    [Fact]
    public void DrawsEachNamesHighestPartNotAboveTheLevel()
    {
        string[][] parts = [["Body"], ["Body_LOD1"], ["Body_LOD2"], ["Head"], ["Body_LOD1"]];

        MeshLevels levels = MeshLods.Plan(parts);

        levels.Count.Should().Be(3);
        levels.PartsAt(0).ToArray().Should().Equal(0, 3);
        levels.PartsAt(1).ToArray().Should().Equal([1, 3, 4], "both parts of the first level, such as two materials of one node, draw together");
        levels.PartsAt(2).ToArray().Should().Equal(2, 3);
    }

    [Fact]
    public void GivesAModelWithoutLevelsOneLevelOfEveryPart()
    {
        string[][] parts = [["Body"], [], ["Hat"]];

        MeshLevels levels = MeshLods.Plan(parts);

        levels.Count.Should().Be(1);
        levels.PartsAt(0).ToArray().Should().Equal(0, 1, 2);
    }

    [Theory]
    [InlineData(0.9f, 0)]
    [InlineData(0.4f, 1)]
    [InlineData(0.2f, 2)]
    [InlineData(0.1f, 3)]
    [InlineData(0.01f, 3)]
    public void PicksACoarserLevelAsTheMeshGetsSmallerOnScreen(float size, int level)
    {
        int picked = MeshLods.Pick(size, current: -1, count: 4);

        picked.Should().Be(level);
    }

    [Theory]
    [InlineData(0, 0.48f, 0)]
    [InlineData(1, 0.52f, 1)]
    [InlineData(0, 0.44f, 1)]
    [InlineData(1, 0.56f, 0)]
    public void KeepsItsLevelWithinTheMarginRoundAThreshold(int current, float size, int level)
    {
        int picked = MeshLods.Pick(size, current, count: 2);

        picked.Should().Be(level, "half the view's height parts the first two levels, with a tenth of it either side kept");
    }

    [Theory]
    [InlineData(0, 8, 8)]
    [InlineData(1, 8, 4)]
    [InlineData(2, 8, 2)]
    [InlineData(3, 8, 1)]
    [InlineData(5, 8, 1)]
    [InlineData(1, 2, 2)]
    public void LowersTheMostWeightsAVertexBlendsAtFarLevels(int level, int setting, int weights)
    {
        int most = MeshLods.MaxWeights(level, setting);

        most.Should().Be(weights);
    }

    [Fact]
    public void MeasuresABoxsSizeOnScreenAsAShareOfTheViewsHeight()
    {
        Bounds box = new(new Vector3(-0.3f, -0.4f, 0), new Vector3(0.3f, 0.4f, 0));
        Matrix4x4 view = Matrix4x4.CreateLookAt(new Vector3(0, 0, 5), Vector3.Zero, Vector3.UnitY);
        CameraView orthographic = new(view, Matrix4x4.CreateOrthographic(2, 2, 0.1f, 100));
        CameraView perspective = new(view, Matrix4x4.CreatePerspectiveFieldOfView(MathF.PI / 2, 1, 0.1f, 100));

        float flat = MeshLods.SizeOnScreen(box, orthographic);
        float deep = MeshLods.SizeOnScreen(box, perspective);

        flat.Should().BeApproximately(0.5f, 1e-5f, "the box is a unit across, half the view's height");
        deep.Should().BeApproximately(0.1f, 1e-5f, "five units away, a quarter turn's view is ten high");
    }
}
