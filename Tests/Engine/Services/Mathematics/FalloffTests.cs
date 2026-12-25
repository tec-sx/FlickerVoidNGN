using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Services.Tests.Mathematics;

/// <summary>What a brush weighs from its middle to its end.</summary>
public sealed class FalloffTests
{
    [Fact]
    public void IsAllInTheHardMiddleHalfInTheMiddleOfTheSoftRimAndNothingAtTheEnd()
    {
        Falloff.GetWeight(0, 8, 0.5f).Should().Be(1);
        Falloff.GetWeight(4, 8, 0.5f).Should().Be(1);
        Falloff.GetWeight(6, 8, 0.5f).Should().BeApproximately(0.5f, 1e-6f);
        Falloff.GetWeight(8, 8, 0.5f).Should().Be(0);
    }

    [Fact]
    public void WithoutASoftRimIsHardToTheEnd()
    {
        Falloff.GetWeight(7.9f, 8, 0).Should().Be(1);
        Falloff.GetWeight(8.1f, 8, 0).Should().Be(0);
    }

    [Fact]
    public void WithoutAReachIsAllOrNothing()
    {
        Falloff.GetWeight(0, 0, 1).Should().Be(1);
        Falloff.GetWeight(0.1f, 0, 1).Should().Be(0);
    }
}
