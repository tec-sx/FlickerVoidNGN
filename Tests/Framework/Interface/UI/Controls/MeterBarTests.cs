using System;
using AwesomeAssertions;
using Straylight.Framework.Interface.UI.Controls;

namespace Straylight.Framework.Interface.UI.Tests.Controls;

/// <summary>A meter bar fills its share of its length over its background, whole or in segments, lying or standing.</summary>
public sealed class MeterBarTests
{
    [Fact]
    public void FillsItsShareFromTheLeftOverItsBackground()
    {
        using MeterBarTestsBuilder builder = new MeterBarTestsBuilder();
        builder.Build();

        MeterBarTestsBuilder.IsRed(builder.At(8, 4)).Should().BeTrue();
        MeterBarTestsBuilder.IsRed(builder.At(30, 4)).Should().BeTrue();
        MeterBarTestsBuilder.IsBlue(builder.At(34, 4)).Should().BeTrue();
        MeterBarTestsBuilder.IsBlue(builder.At(60, 4)).Should().BeTrue();
    }

    [Fact]
    public void FollowsItsValue()
    {
        using MeterBarTestsBuilder builder = new MeterBarTestsBuilder();
        builder.Build();

        builder.Model.Value = 1;
        builder.Draw();

        MeterBarTestsBuilder.IsRed(builder.At(60, 4)).Should().BeTrue();
    }

    [Fact]
    public void ASegmentedBarLeavesGapsBetweenItsSegments()
    {
        using MeterBarTestsBuilder builder = new MeterBarTestsBuilder();
        builder.Build();
        uint clear = builder.At(40, 40);

        MeterBarTestsBuilder.IsRed(builder.At(5, 20)).Should().BeTrue();
        MeterBarTestsBuilder.IsRed(builder.At(23, 20)).Should().BeTrue("two of four segments are full");
        builder.At(15, 20).Should().Be(clear, "the gap shows what is under the bar");
        MeterBarTestsBuilder.IsBlue(builder.At(40, 20)).Should().BeTrue();
        MeterBarTestsBuilder.IsBlue(builder.At(57, 20)).Should().BeTrue();
    }

    [Fact]
    public void AStandingBarFillsFromTheBottom()
    {
        using MeterBarTestsBuilder builder = new MeterBarTestsBuilder();
        builder.Build();

        MeterBarTestsBuilder.IsRed(builder.At(8, 60)).Should().BeTrue();
        MeterBarTestsBuilder.IsBlue(builder.At(8, 40)).Should().BeTrue();
    }

    [Fact]
    public void MovingItMakesNoGarbage()
    {
        using MeterBarTestsBuilder builder = new MeterBarTestsBuilder();
        builder.Build();
        MeterBar bar = builder.First;
        builder.Move(bar, 20);

        long before = GC.GetAllocatedBytesForCurrentThread();
        builder.Move(bar, 100);
        long made = GC.GetAllocatedBytesForCurrentThread() - before;

        made.Should().Be(0);
    }
}
