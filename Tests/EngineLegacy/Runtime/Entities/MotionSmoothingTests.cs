using System.Numerics;

namespace FlickerVoid.EngineLegacy.Runtime.Tests.Entities;

public sealed class MotionSmoothingTests : IDisposable
{
    private readonly MotionSmoothingTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void DrawsAMoverBetweenItsLastTwoStepsSoItMovesAtEveryFrame()
    {
        _builder.Tick(2);
        float afterTwo = _builder.ShownX;

        _builder.Tick(0.25);
        float quarter = _builder.ShownX;
        _builder.Tick(0.5);

        afterTwo.Should().Be(1, "a frame right on a step shows the step before, as the next is not known yet");
        quarter.Should().BeApproximately(1.25f, 0.001f);
        _builder.ShownX.Should().BeApproximately(1.75f, 0.001f, "each frame shows it a little further on");
    }

    [Fact]
    public void TheStepsFindItWhereTheStepBeforeLeftIt()
    {
        _builder.Tick(1);
        _builder.Tick(0.3);
        _builder.Tick(0.9);
        _builder.Tick(2.4);

        _builder.Found.Should().Equal(0, 1, 2, 3);
    }

    [Fact]
    public void AMoverPutSomewhereBetweenStepsStaysThere()
    {
        _builder.Tick(2.5);

        _builder.Place(new Vector3(10, 0, 0));
        _builder.Tick(1);

        _builder.Found[^1].Should().Be(10, "the step finds it where it was put, not where the steps had it");
        _builder.ShownX.Should().BeApproximately(10.5f, 0.001f);
    }

    [Fact]
    public void FramesBeforeTheFirstStepLeaveTheMoverWhereItStands()
    {
        _builder.Place(new Vector3(5, 0, 0));

        _builder.Tick(0.4);
        float before = _builder.ShownX;
        _builder.Tick(0.4);
        _builder.Tick(0.4);

        before.Should().Be(5, "nothing has stepped it yet");
        _builder.Found.Should().Equal(5);
    }

    [Fact]
    public void AMoverNoLongerNestedStartsWhereItWasLeft()
    {
        _builder.Tick(2.5);
        _builder.Nested();
        _builder.Tick(2);

        _builder.Unnested(new Vector3(20, 0, 0));
        _builder.Tick(0.4);
        _builder.Tick(0.4);

        _builder.Found[^1].Should().Be(20, "it does not go back to where the steps last smoothed it");
    }

    [Fact]
    public void LeavesANestedMoverToItsParent()
    {
        _builder.Nested();

        _builder.Tick(2.5);

        _builder.ShownX.Should().Be(2, "it shows where the last step left it");
    }
}
