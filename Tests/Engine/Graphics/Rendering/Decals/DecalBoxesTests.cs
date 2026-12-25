using System.Numerics;
using Straylight.Engine.Graphics.Rendering.Decals;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Tests.Rendering.Decals;

public sealed class DecalBoxesTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(1000)]
    public void SaysWhetherABoxOfItsCarrierMeetsOneAsAskingEachDoes(int count)
    {
        Random random = new Random(count);
        Bounds[] boxes = new Bounds[count];
        int[] carriers = new int[count];
        for (int i = 0; i < count; i++)
        {
            boxes[i] = Box(random, 60, 3);
            carriers[i] = random.Next(3);
        }

        DecalBoxes decals = new DecalBoxes();
        decals.Fill(boxes, carriers);

        int met = 0;
        for (int i = 0; i < 2000; i++)
        {
            Bounds asked = Box(random, 60, 12);
            int carrier = random.Next(4);
            bool expected = false;
            for (int j = 0; j < count; j++)
            {
                expected |= carriers[j] == carrier && Overlaps(in boxes[j], in asked);
            }

            decals.Meets(in asked, carrier).Should().Be(expected);
            met += expected ? 1 : 0;
        }

        if (count == 1000)
        {
            met.Should().BeInRange(200, 1800, "the boxes asked for are met now and then");
        }
    }

    [Fact]
    public void ForgetsTheBoxesOfTheFrameBefore()
    {
        DecalBoxes decals = new DecalBoxes();
        Bounds near = new Bounds(-Vector3.One, Vector3.One);
        decals.Fill(new Bounds[] { near, near, near }, new int[] { 0, 0, 0 });
        bool before = decals.Meets(in near, 0);

        decals.Fill(ReadOnlySpan<Bounds>.Empty, ReadOnlySpan<int>.Empty);

        before.Should().BeTrue();
        decals.Meets(in near, 0).Should().BeFalse();
    }

    [Fact]
    public void FillsAndAsksWithoutAllocatingOnceItHasRoom()
    {
        Random random = new Random(5);
        Bounds[] boxes = new Bounds[500];
        int[] carriers = new int[500];
        for (int i = 0; i < boxes.Length; i++)
        {
            boxes[i] = Box(random, 60, 3);
        }

        DecalBoxes decals = new DecalBoxes();
        decals.Fill(boxes, carriers);
        Bounds asked = Box(random, 60, 6);

        long allocated = Allocations.Least(() =>
        {
            decals.Fill(boxes, carriers);
            decals.Meets(in asked, 0);
        });

        allocated.Should().Be(0);
    }

    private static Bounds Box(Random random, float room, float most)
    {
        Vector3 middle = new Vector3(random.NextSingle(), random.NextSingle(), random.NextSingle()) * room - new Vector3(room / 2);
        Vector3 half = new Vector3(random.NextSingle(), random.NextSingle(), random.NextSingle()) * most / 2;
        return new Bounds(middle - half, middle + half);
    }

    private static bool Overlaps(in Bounds one, in Bounds other)
    {
        return one.Min.X <= other.Max.X && one.Max.X >= other.Min.X && one.Min.Y <= other.Max.Y && one.Max.Y >= other.Min.Y
            && one.Min.Z <= other.Max.Z && one.Max.Z >= other.Min.Z;
    }
}
