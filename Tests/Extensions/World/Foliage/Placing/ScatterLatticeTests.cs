using System.Numerics;
using Straylight.Extensions.Foliage.Placing;

namespace Straylight.Extensions.Foliage.Tests.Placing;

public sealed class ScatterLatticeTests
{
    [Fact]
    public void ASquaresPlaceIsTheSameHoweverItIsAskedForAndInsideIt()
    {
        for (int row = -20; row < 20; row++)
        {
            for (int column = -20; column < 20; column++)
            {
                LatticePlace place = ScatterLattice.At(column, row, 2, 7);

                ScatterLattice.At(column, row, 2, 7).Should().Be(place);
                ((int)MathF.Floor(place.X / 2)).Should().Be(column);
                ((int)MathF.Floor(place.Z / 2)).Should().Be(row);
                place.Threshold.Should().BeInRange(0, 1);
            }
        }
    }

    [Fact]
    public void HalfADensityIsAnEvenHalf()
    {
        for (int block = 0; block < 100; block++)
        {
            int held = 0;
            for (int i = 0; i < 16; i++)
            {
                if (ScatterLattice.At((block * 4) + (i & 3), (block * 8) + (i >> 2), 1, 3).Threshold < 0.5f)
                {
                    held++;
                }
            }

            held.Should().BeInRange(6, 10);
        }
    }

    [Fact]
    public void NeighboursKeepAFifthOfTheSpacingApart()
    {
        for (int column = 0; column < 200; column++)
        {
            LatticePlace one = ScatterLattice.At(column, 3, 1, 5);
            LatticePlace next = ScatterLattice.At(column + 1, 3, 1, 5);
            Vector2.Distance(new Vector2(one.X, one.Z), new Vector2(next.X, next.Z)).Should().BeGreaterThanOrEqualTo(0.199f);
        }
    }

    [Fact]
    public void ARuleFadesOverTheEdgesOfItsBands()
    {
        PlantRule rule = FoliageTableTestsBuilder.Rule("Oak", 1, 1);
        rule.Slope = new Vector2(0, 30);
        rule.Altitude = new Vector2(2, 10);

        rule.PassGround(5, Vector3.UnitY).Should().Be(1);
        rule.PassGround(1.5f, Vector3.UnitY).Should().BeApproximately(0.5f, 1e-3f);
        rule.PassGround(12, Vector3.UnitY).Should().Be(0);
        rule.PassGround(5, Tilted(32.5f)).Should().BeApproximately(0.5f, 1e-2f);
        rule.PassGround(5, Tilted(40)).Should().Be(0);
    }

    [Fact]
    public void APlantsNameIsItsPlaceToTheMillimetre()
    {
        PlantId.At(3.25f, -7.5f).Should().Be(PlantId.At(3.25f, -7.5f));
        PlantId.At(3.25f, -7.5f).Should().NotBe(PlantId.At(3.251f, -7.5f));
        PlantId.At(0, 0).IsNone.Should().BeFalse();
    }

    private static Vector3 Tilted(float degrees)
    {
        float turn = float.DegreesToRadians(degrees);
        return new Vector3(MathF.Sin(turn), MathF.Cos(turn), 0);
    }
}
