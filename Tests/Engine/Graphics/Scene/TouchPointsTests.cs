using System.Numerics;
using Straylight.Engine.Graphics.Scene;

namespace Straylight.Engine.Graphics.Tests.Scene;

public sealed class TouchPointsTests
{
    [Fact]
    public void ATouchKeepsWhatItWasGivenAndTheTableGrows()
    {
        TouchPoints touches = new TouchPoints();
        for (int i = 0; i < 100; i++)
        {
            touches.Add(new Vector3(i, 0, 0), i * 0.1f, new Vector3(0, i, 0));
        }

        touches.Count.Should().Be(100);
        touches.Position[99].Should().Be(new Vector3(99, 0, 0));
        touches.Radius[99].Should().Be(99 * 0.1f);
        touches.Velocity[99].Should().Be(new Vector3(0, 99, 0));
    }

    [Fact]
    public void ACopyHoldsTheSameAndClearingLeavesNone()
    {
        TouchPoints touches = new TouchPoints();
        touches.Add(Vector3.One, 0.3f, Vector3.UnitX);
        TouchPoints copy = new TouchPoints();

        copy.CopyFrom(touches);
        touches.Clear();

        touches.Count.Should().Be(0);
        copy.Count.Should().Be(1);
        copy.Position[0].Should().Be(Vector3.One);
        copy.Velocity[0].Should().Be(Vector3.UnitX);
    }

    [Fact]
    public void ARowWithANumberThatIsNoneIsNotWhole()
    {
        TouchPoints touches = new TouchPoints();
        touches.Add(Vector3.One, 0.3f, Vector3.UnitX);
        touches.Add(Vector3.One, float.NaN, Vector3.UnitX);
        touches.Add(new Vector3(float.PositiveInfinity), 1, Vector3.UnitX);

        touches.IsWhole(0).Should().BeTrue();
        touches.IsWhole(1).Should().BeFalse();
        touches.IsWhole(2).Should().BeFalse();
    }
}
