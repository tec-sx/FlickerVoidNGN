using System.Numerics;
using Straylight.Extensions.Foliage.Growing;
using Straylight.Extensions.Foliage.Plants;

namespace Straylight.Extensions.Foliage.Tests.Growing;

public sealed class PlantGrowerTests
{
    private readonly PlantSkeleton _skeleton = new PlantSkeleton();

    public static TheoryData<PlantHabitType> Woody
    {
        get
        {
            TheoryData<PlantHabitType> habits = new TheoryData<PlantHabitType>();
            foreach (PlantHabitType habit in Enum.GetValues<PlantHabitType>())
            {
                if (!PlantHabits.Make(habit).IsTuft)
                {
                    habits.Add(habit);
                }
            }

            return habits;
        }
    }

    [Theory]
    [MemberData(nameof(Woody))]
    public void APlantGrowsAsHighAsItsFileSays(PlantHabitType habit)
    {
        PlantFile file = PlantHabits.Make(habit);

        for (int variant = 0; variant < 4; variant++)
        {
            PlantGrower.Grow(file, variant, _skeleton);

            float top = 0;
            for (int i = 0; i < _skeleton.RingCount; i++)
            {
                top = MathF.Max(top, _skeleton.RingPosition[i].Y);
                float.IsFinite(_skeleton.RingPosition[i].LengthSquared()).Should().BeTrue();
            }

            top.Should().BeInRange(0.5f * file.Height, 1.06f * file.Height);
            _skeleton.ClumpCount.Should().Be(file.Leaves.Clumps);
        }
    }

    [Fact]
    public void TheSameSeedGrowsTheSamePlantAndAnotherOneAnother()
    {
        PlantFile file = PlantHabits.Make(PlantHabitType.Round);
        PlantGrower.Grow(file, 0, _skeleton);
        Vector3[] first = _skeleton.RingPosition.AsSpan(0, _skeleton.RingCount).ToArray();

        PlantGrower.Grow(file, 1, _skeleton);
        Vector3 other = _skeleton.RingPosition[first.Length / 2];
        PlantGrower.Grow(file, 0, _skeleton);

        _skeleton.RingPosition.AsSpan(0, _skeleton.RingCount).ToArray().Should().Equal(first);
        other.Should().NotBe(first[first.Length / 2]);
    }

    [Fact]
    public void AChangeToTheTwigsLeavesTheTrunk()
    {
        PlantFile file = PlantHabits.Make(PlantHabitType.Dead);
        file.Orders[1].Length = 0.01f;
        file.Orders[2].Length = 0.01f;
        file.Orders[3].Length = 0.01f;
        PlantGrower.Grow(file, 0, _skeleton);
        Vector3 before = Vector3.Normalize(_skeleton.RingPosition[5]);

        file.Orders[3].Count = 5;
        file.Orders[2].Gnarl = 0.5f;
        PlantGrower.Grow(file, 0, _skeleton);

        Vector3.Distance(Vector3.Normalize(_skeleton.RingPosition[5]), before).Should().BeLessThan(1e-3f);
    }

    [Fact]
    public void AWallsPlantKeepsToItsPlane()
    {
        PlantGrower.Grow(PlantHabits.Make(PlantHabitType.Ivy), 0, _skeleton);

        for (int i = 0; i < _skeleton.RingCount; i++)
        {
            MathF.Abs(_skeleton.RingPosition[i].Z).Should().BeLessThan(0.02f);
        }

        for (int i = 0; i < _skeleton.ClumpCount; i++)
        {
            _skeleton.ClumpCenter[i].Z.Should().BeInRange(0.02f, 0.13f);
            _skeleton.ClumpNormal[i].Z.Should().BePositive();
        }
    }

    [Fact]
    public void TheCrownIsLitAsItsMassesAndDarkBelow()
    {
        PlantFile file = PlantHabits.Make(PlantHabitType.Round);
        PlantGrower.Grow(file, 0, _skeleton);

        _skeleton.MassCount.Should().Be(file.Leaves.Masses + 1);
        float high = 0;
        float low = 0;
        for (int i = 0; i < _skeleton.ClumpCount; i++)
        {
            _skeleton.ClumpNormal[i].Length().Should().BeApproximately(1, 1e-3f);
            if (_skeleton.ClumpNormal[i].Y > 0.7f)
            {
                high = MathF.Max(high, _skeleton.ClumpShade[i]);
            }

            if (_skeleton.ClumpNormal[i].Y < 0)
            {
                low = MathF.Max(low, _skeleton.ClumpShade[i]);
            }
        }

        high.Should().BeGreaterThan(low + 0.1f);
    }

    [Fact]
    public void GrowingAgainAllocatesNothing()
    {
        PlantFile file = PlantHabits.Make(PlantHabitType.Round);
        PlantGrower.Grow(file, 0, _skeleton);
        PlantGrower.Grow(file, 0, _skeleton);
        long before = GC.GetAllocatedBytesForCurrentThread();

        PlantGrower.Grow(file, 0, _skeleton);

        (GC.GetAllocatedBytesForCurrentThread() - before).Should().Be(0);
    }
}
