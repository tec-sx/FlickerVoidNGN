using System;
using System.Numerics;

namespace Straylight.Framework.Presentation.Direction.Tests;

public sealed class DampingTests
{
    [Fact]
    public void ASettleIsTheTimeToComeNinetyFivePercentOfTheWay()
    {
        Damping.Factor(0.5f, 0.5f).Should().BeApproximately(0.9502f, 1e-4f);
        Damping.Toward(0, 10, 0.5f, 0.5f).Should().BeApproximately(9.502f, 1e-3f);
    }

    [Fact]
    public void TheWayGoneIsTheSameInOneLongFrameAsInManyShortOnes()
    {
        float once = Damping.Toward(0, 10, 1, 0.8f);
        float steps = 0;
        for (int i = 0; i < 50; i++)
        {
            steps = Damping.Toward(steps, 10, 0.02f, 0.8f);
        }

        steps.Should().BeApproximately(once, 1e-4f);
    }

    [Fact]
    public void ASettleOfNothingIsThereAtOnceAndNoTimeGoesNowhere()
    {
        Damping.Toward(new Vector3(1, 2, 3), new Vector3(4, 5, 6), 0.01f, 0).Should().Be(new Vector3(4, 5, 6));
        Damping.Toward(1, 4, 0, 0.5f).Should().Be(1);
    }

    [Fact]
    public void AnAngleGoesTheShortWayRoundAndStaysWhole()
    {
        Damping.TowardAngle(350, 10, 1, 0).Should().BeApproximately(370, 1e-4f, "twenty degrees on, not three hundred and forty back");
        Damping.TowardAngle(-170, 170, 1, 0).Should().BeApproximately(-190, 1e-4f);
    }

    [Fact]
    public void ATurnEasesBySlerpingTheShortWay()
    {
        Quaternion quarter = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);

        Quaternion half = Damping.Toward(Quaternion.Identity, quarter, 0.5f, 0.5f);

        float angle = 2 * MathF.Acos(Math.Clamp(half.W, -1, 1));
        angle.Should().BeApproximately(0.9502f * MathF.PI / 2, 1e-3f);
    }
}
