using System.Numerics;
using Straylight.Extensions.Foliage.Growing;
using Straylight.Extensions.Foliage.Plants;

namespace Straylight.Extensions.Foliage.Tests.Growing;

public sealed class PlantMesherTests
{
    private readonly PlantSkeleton _skeleton = new PlantSkeleton();
    private readonly PlantMesh _mesh = new PlantMesh();

    [Theory]
    [MemberData(nameof(PlantGrowerTests.Woody), MemberType = typeof(PlantGrowerTests))]
    public void EachLevelHasFarFewerTrianglesThanTheOneBefore(PlantHabitType habit)
    {
        PlantFile file = PlantHabits.Make(habit);
        PlantGrower.Grow(file, 0, _skeleton);

        PlantMesher.Build(file, _skeleton, default, _mesh);

        _mesh.LevelCount.Should().Be(PlantMesher.Levels);
        _mesh.Sway.Length.Should().Be(_mesh.VertexCount);
        for (int level = 1; level < PlantMesher.Levels; level++)
        {
            _mesh.CountTriangles(level).Should().BeLessThan(_mesh.CountTriangles(level - 1) * 7 / 10);
            _mesh.CountTriangles(level).Should().BePositive();
        }

        TestContext.Current.SendDiagnosticMessage(habit + ": " + _mesh.CountTriangles(0) + ", " + _mesh.CountTriangles(1) + ", " + _mesh.CountTriangles(2) + ", " + _mesh.CountTriangles(3));
    }

    [Fact]
    public void WoodAndSolidsFaceOutward()
    {
        PlantFile file = PlantHabits.Make(PlantHabitType.Dead);
        PlantGrower.Grow(file, 0, _skeleton);
        PlantMesher.Build(file, _skeleton, default, _mesh);
        // A few of the thinnest twigs fold over themselves where they bend.
        CountInsideOut().Should().BeLessThan(_mesh.CountTriangles(0) / 50);

        file = PlantHabits.Make(PlantHabitType.Round);
        PlantGrower.Grow(file, 0, _skeleton);
        PlantMesher.BuildShadow(file, _skeleton, 0, _mesh);
        CountInsideOut().Should().BeLessThan(_mesh.CountTriangles(0) / 50);
        _mesh.CountTriangles(0).Should().BeLessThan(1500);

        PlantMesher.BuildStump(file, _skeleton, default, _mesh);
        CountInsideOut().Should().Be(0);
        MathF.Abs(Top() - file.Stump).Should().BeLessThan(0.05f);
    }

    [Fact]
    public void ShadowsLoseTheirSolidsStepByStepAndGainTwigsAtTheLast()
    {
        PlantFile file = PlantHabits.Make(PlantHabitType.Round);
        PlantGrower.Grow(file, 0, _skeleton);
        PlantMesher.BuildShadow(file, _skeleton, 0, _mesh);
        int whole = _mesh.CountTriangles(0);
        int solids = (int)MathF.Ceiling(_skeleton.ClumpCount * file.ShadowDensity) * 8;

        PlantMesher.BuildShadow(file, _skeleton, 1, _mesh);
        int half = _mesh.CountTriangles(0);
        PlantMesher.BuildShadow(file, _skeleton, 2, _mesh);

        half.Should().BeInRange(whole - solids / 2 - 8, whole - solids / 2 + 8);
        _mesh.PartCount.Should().Be(1);
        _mesh.CountTriangles(0).Should().BeGreaterThan(whole - solids);
    }

    [Theory]
    [InlineData(PlantHabitType.Round, 0)]
    [InlineData(PlantHabitType.Round, 2)]
    [InlineData(PlantHabitType.Slender, 0)]
    [InlineData(PlantHabitType.Weeping, 0)]
    public void TheWoodOfAShadowLiesInsideAFlaredTrunk(PlantHabitType habit, int step)
    {
        PlantFile file = PlantHabits.Make(habit);
        file.Flare = 0.8f;
        PlantGrower.Grow(file, 0, _skeleton);

        PlantMesher.BuildShadow(file, _skeleton, step, _mesh);

        // The first rings of the first part are the trunk's; its foot stands where the drawn one does.
        float below = 0.3f * _skeleton.BranchLength[0];
        int looked = 0;
        for (int triangle = 0; triangle < _mesh.CountTriangles(0); triangle++)
        {
            Vector3 a = _mesh.Positions[(int)_mesh.Indices[triangle * 3]];
            Vector3 b = _mesh.Positions[(int)_mesh.Indices[(triangle * 3) + 1]];
            Vector3 c = _mesh.Positions[(int)_mesh.Indices[(triangle * 3) + 2]];
            if (MathF.Min(a.Y, MathF.Min(b.Y, c.Y)) > below || _mesh.Indices[triangle * 3] > 40)
            {
                continue;
            }

            for (int i = 0; i <= 8; i++)
            {
                MeasureOut(Vector3.Lerp(a, c, i / 8f)).Should().BeLessThan(0.001f);
                MeasureOut(Vector3.Lerp(a, b, i / 8f)).Should().BeLessThan(0.001f);
                looked++;
            }
        }

        looked.Should().BePositive();
        _mesh.CountTriangles(0).Should().BeLessThan(1800);
    }

    [Fact]
    public void ABlossomIsAPartOfItsOwnAtEveryLevel()
    {
        PlantFile file = PlantHabits.Make(PlantHabitType.Round);
        file.Leaves.Blossom = 0.4f;
        PlantGrower.Grow(file, 0, _skeleton);

        PlantMesher.Build(file, _skeleton, default, _mesh);

        _mesh.Looks.ToArray().Should().Equal(0, 1, 2, 0, 1, 2, 0, 1, 2, 0, 1, 2);
    }

    [Theory]
    [InlineData(PlantHabitType.Grass)]
    [InlineData(PlantHabitType.Reed)]
    [InlineData(PlantHabitType.Flower)]
    public void ATuftStandsOnItsRootWithNormalsNearUpright(PlantHabitType habit)
    {
        PlantFile file = PlantHabits.Make(habit);

        float reach = TuftBuilder.Build(file, 0, default, _mesh);

        reach.Should().BeInRange(0.1f, file.Height + file.Tuft.Width);
        _mesh.LevelCount.Should().Be(TuftBuilder.Levels);
        _mesh.CountTriangles(1).Should().BeLessThan(_mesh.CountTriangles(0));
        _mesh.CountTriangles(2).Should().BeLessThanOrEqualTo(_mesh.CountTriangles(1));
        for (int i = 0; i < _mesh.VertexCount; i++)
        {
            _mesh.Attributes[i].Normal.Y.Should().BeGreaterThan(0.9f);
            _mesh.Positions[i].Y.Should().BeInRange(-0.05f * file.Height, 1.25f * file.Height);
        }
    }

    // How far a place is outside the trunk as it is drawn, whose sides are flat.
    private float MeasureOut(Vector3 place)
    {
        float least = float.MaxValue;
        for (int i = 0; i <= 1000; i++)
        {
            Vector3 middle;
            float radius;
            _skeleton.Follow(0, i / 1000f, out middle, out _, out radius);
            least = MathF.Min(least, Vector3.Distance(place, middle) - (radius * MathF.Cos(MathF.PI / 8)));
        }

        return least;
    }

    private float Top()
    {
        float top = 0;
        for (int i = 0; i < _mesh.VertexCount; i++)
        {
            top = MathF.Max(top, _mesh.Positions[i].Y);
        }

        return top;
    }

    // Triangles of the first part whose front, clockwise, looks against their corners' normals.
    private int CountInsideOut()
    {
        int count = 0;
        int end = _mesh.CountTriangles(0);
        for (int triangle = 0; triangle < end; triangle++)
        {
            int a = (int)_mesh.Indices[triangle * 3];
            int b = (int)_mesh.Indices[(triangle * 3) + 1];
            int c = (int)_mesh.Indices[(triangle * 3) + 2];
            Vector3 front = -Vector3.Cross(_mesh.Positions[b] - _mesh.Positions[a], _mesh.Positions[c] - _mesh.Positions[a]);
            Vector3 normal = _mesh.Attributes[a].Normal + _mesh.Attributes[b].Normal + _mesh.Attributes[c].Normal;
            if (front.LengthSquared() > 1e-12f && Vector3.Dot(Vector3.Normalize(front), normal) < -0.2f)
            {
                count++;
            }
        }

        return count;
    }
}
