using System.Numerics;
using Straylight.Engine.Managers.Graphics.Rendering.Frame;

using AwesomeAssertions;


namespace Straylight.Engine.Managers.Graphics.Tests.Rendering.Frame;

public sealed class JitterSequenceTests
{
    private readonly JitterSequenceTestsBuilder _builder = new JitterSequenceTestsBuilder();

    [Fact]
    public void FollowsTheHaltonSequenceCentredOnThePixel()
    {
        Vector2[] offsets = _builder.Take(3, 8);

        offsets[0].X.Should().BeApproximately(0, 1e-6f, "the sequence starts at its second point, 1/2 across and 1/3 down");
        offsets[0].Y.Should().BeApproximately(-1f / 6, 1e-6f);
        offsets[1].X.Should().BeApproximately(-0.25f, 1e-6f);
        offsets[1].Y.Should().BeApproximately(1f / 6, 1e-6f);
        offsets[2].X.Should().BeApproximately(0.25f, 1e-6f);
        offsets[2].Y.Should().BeApproximately(-7f / 18, 1e-6f);
    }

    [Fact]
    public void StartsOverAfterItsPhases()
    {
        Vector2[] offsets = _builder.Take(19, 18);

        offsets[18].Should().Be(offsets[0]);
        for (int index = 1; index < 18; index++)
        {
            offsets[index].Should().NotBe(offsets[0]);
        }
    }

    [Fact]
    public void StaysWithinHalfAPixel()
    {
        Vector2[] offsets = _builder.Take(32, 32);

        for (int index = 0; index < offsets.Length; index++)
        {
            Vector2 offset = offsets[index];
            offset.X.Should().BeInRange(-0.5f, 0.4999f);
            offset.Y.Should().BeInRange(-0.5f, 0.4999f);
        }
    }

    [Theory]
    [InlineData(1920, 1920, 8)]
    [InlineData(1280, 1920, 18)]
    [InlineData(1707, 2560, 18)]
    [InlineData(960, 1920, 32)]
    public void CyclesEightPhasesForEveryOutputPixelARenderPixelCovers(int renderWidth, int outputWidth, int expected)
    {
        int phases = JitterSequence.Phases(renderWidth, outputWidth, false);

        phases.Should().Be(expected);
    }

    [Theory]
    [InlineData(1920, 1920, 32)]
    [InlineData(1280, 1920, 32)]
    [InlineData(640, 1920, 72)]
    public void CyclesAtLeast32PhasesForAnUpscalerThatDenoises(int renderWidth, int outputWidth, int expected)
    {
        int phases = JitterSequence.Phases(renderWidth, outputWidth, true);

        phases.Should().Be(expected, "Ray Reconstruction asks for many more phases than plain DLSS, at least 32");
    }
}
