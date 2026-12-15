using System;
using Straylight.Framework.Curves;

namespace Straylight.Framework.Tests.Curves;

public sealed class CurveTests
{
    [Fact]
    public void ACurveWithNoKeysIsZeroAndOneKeyHoldsItsValue()
    {
        Curve.Empty.Evaluate(3).Should().Be(0);

        Curve one = new Curve(new CurveKey[] { new CurveKey(2, 5) }, 0);

        one.Evaluate(-10).Should().Be(5);
        one.Evaluate(100).Should().Be(5);
    }

    [Fact]
    public void ALinearKeyGoesStraightToTheNextAndTheEndsHold()
    {
        Curve curve = new Curve(new CurveKey[] { new CurveKey(0, 0, CurveKeyType.Linear), new CurveKey(4, 8, CurveKeyType.Linear) }, 0);

        curve.Evaluate(1).Should().BeApproximately(2, 1e-5f);
        curve.Evaluate(3).Should().BeApproximately(6, 1e-5f);
        curve.Evaluate(-1).Should().Be(0);
        curve.Evaluate(9).Should().Be(8);
    }

    [Fact]
    public void AConstantKeyHoldsUntilTheNext()
    {
        Curve curve = new Curve(new CurveKey[] { new CurveKey(0, 1, CurveKeyType.Constant), new CurveKey(2, 3) }, 0);

        curve.Evaluate(1.99f).Should().Be(1);
        curve.Evaluate(2).Should().Be(3);
    }

    [Fact]
    public void SmoothKeysPassEveryKeyAndNeverOvershootANeighbour()
    {
        Curve curve = new Curve(new CurveKey[] { new CurveKey(0, 0), new CurveKey(1, 1), new CurveKey(2, 1.05f), new CurveKey(3, 4) }, 0);

        curve.Evaluate(1).Should().BeApproximately(1, 1e-5f);
        curve.Evaluate(2).Should().BeApproximately(1.05f, 1e-5f);
        for (float time = 1; time <= 2; time += 0.01f)
        {
            float value = curve.Evaluate(time);
            value.Should().BeInRange(1 - 1e-4f, 1.05f + 1e-4f, "a smooth curve stays between the keys it runs between where they rise and fall alike");
        }
    }

    [Fact]
    public void ASmoothKeyAtAPeakIsFlat()
    {
        Curve curve = new Curve(new CurveKey[] { new CurveKey(0, 0), new CurveKey(1, 2), new CurveKey(2, 0) }, 0);

        float before = curve.Evaluate(0.99f);
        float after = curve.Evaluate(1.01f);

        before.Should().BeLessThan(2);
        after.Should().BeLessThan(2);
        MathF.Abs(before - after).Should().BeLessThan(1e-3f);
    }

    [Fact]
    public void FreeKeysLeaveAndArriveAtTheSlopesTheyGive()
    {
        CurveKey from = new CurveKey(0, 0, CurveKeyType.Free);
        from.Out = 0;
        CurveKey to = new CurveKey(1, 1, CurveKeyType.Free);
        to.In = 0;
        Curve curve = new Curve(new CurveKey[] { from, to }, 0);

        curve.Evaluate(0.5f).Should().BeApproximately(0.5f, 1e-5f);
        curve.Evaluate(0.01f).Should().BeLessThan(0.001f, "it leaves flat");
    }

    [Fact]
    public void KeysAreSortedByTimeAndTheLaterOfTwoAtOneTimeWins()
    {
        Curve curve = new Curve(new CurveKey[] { new CurveKey(4, 8, CurveKeyType.Linear), new CurveKey(0, 0, CurveKeyType.Linear), new CurveKey(4, 2, CurveKeyType.Linear) }, 0);

        curve.Count.Should().Be(2);
        curve.Evaluate(2).Should().BeApproximately(1, 1e-5f);
        curve.End.Should().Be(4);
    }

    [Fact]
    public void AWrappedCurveRunsFromItsLastKeyRoundToItsFirst()
    {
        Curve day = new Curve(new CurveKey[] { new CurveKey(6, 0, CurveKeyType.Linear), new CurveKey(18, 12, CurveKeyType.Linear) }, 24);

        day.Evaluate(12).Should().BeApproximately(6, 1e-4f);
        day.Evaluate(0).Should().BeApproximately(6, 1e-4f, "midnight is halfway from 18:00 (12) round to 06:00 (0)");
        day.Evaluate(24 + 12).Should().BeApproximately(6, 1e-4f);
        day.Evaluate(-12).Should().BeApproximately(6, 1e-4f);
    }
}
