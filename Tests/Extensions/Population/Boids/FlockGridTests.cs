using System.Numerics;

namespace Straylight.Extensions.Boids.Tests;

public sealed class FlockGridTests
{
    [Fact]
    public void EveryBoidKeepsItsPlaceUnderItsOwnNumber()
    {
        FlockGridTestsBuilder builder = new FlockGridTestsBuilder().WithPlaces(100, new Vector3(10));

        FlockGrid grid;
        BoidRows sorted = builder.Build(out grid);

        float[] numbers = new float[100];
        Array.Copy(sorted.Scale, numbers, 100);
        Array.Sort(numbers);
        for (int i = 0; i < 100; i++)
        {
            numbers[i].Should().Be(i);
        }
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(0.1f)]
    [InlineData(4f)]
    [InlineData(50f)]
    public void WhoABoidCanSeeIsFoundOnceInTheRowsRoundIt(float sight)
    {
        FlockGridTestsBuilder builder = new FlockGridTestsBuilder().WithPlaces(300, new Vector3(20, 3, 12)).WithSight(sight);
        FlockGrid grid;
        BoidRows sorted = builder.Build(out grid);
        FlockGrid.Row[] rows = new FlockGrid.Row[FlockGrid.MostRows];

        for (int i = 0; i < sorted.Count; i++)
        {
            Vector3 place = new Vector3(sorted.X[i], sorted.Y[i], sorted.Z[i]);
            int count = grid.FindRows(place.X, place.Y, place.Z, rows);
            int[] found = new int[sorted.Count];
            for (int row = 0; row < count; row++)
            {
                for (int other = rows[row].First; other < rows[row].End; other++)
                {
                    found[other]++;
                }
            }

            for (int other = 0; other < sorted.Count; other++)
            {
                found[other].Should().BeLessThanOrEqualTo(1);
                Vector3 there = new Vector3(sorted.X[other], sorted.Y[other], sorted.Z[other]);
                if (Vector3.Distance(place, there) < sight)
                {
                    found[other].Should().Be(1);
                }
            }
        }
    }

    [Fact]
    public void BoidsAllInOnePlaceShareACell()
    {
        FlockGridTestsBuilder builder = new FlockGridTestsBuilder().WithPlace(Vector3.One).WithPlace(Vector3.One);

        FlockGrid grid;
        builder.Build(out grid);

        FlockGrid.Row[] rows = new FlockGrid.Row[FlockGrid.MostRows];
        grid.FindRows(1, 1, 1, rows).Should().Be(1);
        rows[0].End.Should().Be(2);
    }
}
