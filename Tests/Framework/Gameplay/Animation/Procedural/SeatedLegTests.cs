using System.Numerics;
using Straylight.Framework.Animation.Procedural;

namespace Straylight.Framework.Animation.Tests.Procedural;

public class SeatedLegTests
{
    [Theory]
    [InlineData(0.43f, 0.42f, 0.42f)]
    [InlineData(0.43f, 0.42f, 0.30f)]
    [InlineData(0.24f, 0.23f, 0.40f)]
    public void ASeatedLegStandsOnTheGroundOrHangsAndNeitherIsLongerThanItIs(float thigh, float calf, float height)
    {
        SeatedLeg leg = SeatedLeg.Find(thigh, calf, height, 0);

        leg.Knee.Length().Should().BeApproximately(thigh, 0.001f);
        Vector2.Distance(leg.Knee, leg.Foot).Should().BeApproximately(calf, 0.001f);
        leg.Knee.Y.Should().BeGreaterThan(-0.08f, "a thigh lies on the seat");
        leg.Foot.Y.Should().BeGreaterThanOrEqualTo(-height - 0.001f, "no foot is in the ground");
        leg.Foot.X.Should().BeGreaterThan(leg.Knee.X * 0.6f);
    }

    [Fact]
    public void AGrownLegStandsFlatOnTheGroundBeforeAChair()
    {
        // A seat 46.5 cm high, the hip joint 9 cm over it and the ankle 8 cm over the ground.
        SeatedLeg leg = SeatedLeg.Find(0.43f, 0.42f, 0.475f, 0);

        leg.Foot.Y.Should().BeApproximately(-0.475f, 0.001f);
        leg.Knee.Y.Should().BeInRange(-0.08f, 0);
    }

    [Theory]
    [InlineData(0.7f, -0.1f)]
    [InlineData(1.4f, -0.3f)]
    [InlineData(0.2f, -2)]
    public void AFootThatRestsSomewhereComesThereOrAsFarAheadAtItsHeightAsTheLegIsLong(float ahead, float height)
    {
        SeatedLeg leg = SeatedLeg.To(0.43f, 0.42f, new Vector2(ahead, height));

        leg.Foot.Length().Should().BeLessThan(0.82f, "the knee stays bent");
        leg.Foot.Y.Should().BeApproximately(MathF.Max(height, -0.816f), 0.001f);
        leg.Foot.X.Should().BeInRange(0, ahead + 0.001f);
        leg.Knee.Length().Should().BeApproximately(0.43f, 0.001f);
        Vector2.Distance(leg.Knee, leg.Foot).Should().BeApproximately(0.42f, 0.001f);
    }
}
