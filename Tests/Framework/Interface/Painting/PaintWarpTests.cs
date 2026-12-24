using System.Numerics;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Painting.Tests;

/// <summary>What glitches and ripples do to the shapes in them, by where the shapes are seen.</summary>
public sealed class PaintWarpTests
{
    private const int Side = 100;
    private static readonly PaintColor Grey = new PaintColor(100, 100, 100, 255);

    [Fact]
    public void AGlitchSlipsSlicesNoFartherThanItSaysAndOtherOnesLater()
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        AddGlitched(builder, new PaintGlitch { Slip = 10, Slice = 4 }, PaintList.None);

        int[] first = FindStarts(builder.Draw(Side, Side));
        builder.List.Seconds = 1;
        int[] later = FindStarts(builder.Draw(Side, Side, new PaintArea(0, 0, Side, Side)));

        first.Skip(30).Take(40).Should().OnlyContain(start => start >= 20 && start <= 40);
        first.Skip(30).Take(40).Distinct().Count().Should().BeGreaterThan(2);
        first.Skip(30).Take(40).Count(start => start == 30).Should().BeGreaterThan(10, "most slices stay");
        later.Should().NotEqual(first);
        builder.Surface.Redrew.Should().BeFalse("only the time went on");
    }

    [Fact]
    public void AGlitchPartsTheColours()
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        AddGlitched(builder, new PaintGlitch { Split = 8, Slice = 4 }, PaintList.None);

        uint[] pixels = builder.Draw(Side, Side);

        uint before = pixels[(50 * Side) + 29];
        uint after = pixels[(50 * Side) + 70];
        (before & 255).Should().Be(100, "red lies to the left");
        ((before >> 16) & 255).Should().Be(0);
        (after & 255).Should().Be(0);
        ((after >> 16) & 255).Should().Be(100, "and blue to the right");
        (pixels[(50 * Side) + 50] & 0xffffff).Should().Be(0x646464);
    }

    [Fact]
    public void WhatCutsAGlitchOffFromAroundItStays()
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        int clip = builder.List.AddClip(Matrix3x2.Identity, new Vector2(30, 0), new Vector2(40, 100), default, PaintList.None, true);
        AddGlitched(builder, new PaintGlitch { Slip = 10, Slice = 4 }, clip);

        uint[] pixels = builder.Draw(Side, Side);

        for (int y = 0; y < Side; y++)
        {
            pixels[(y * Side) + 29].Should().Be(0);
            pixels[(y * Side) + 70].Should().Be(0);
        }
    }

    [Fact]
    public void ARippleRunsOutOnceAndLeavesEverythingAsItWas()
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        int group = builder.AddPlainGroup();
        PaintRipple ripple = new PaintRipple { Middle = new Vector2(50, 50), Push = 4, Reach = 50, Seconds = 1, Color = PaintColor.White };
        int warp = builder.List.AddRipple(Matrix3x2.Identity, ripple, PaintList.None, PaintList.None);
        builder.List.SetWarp(group, warp);
        builder.List.AddBox(group, new PaintBox(new Vector2(10, 10), new Vector2(80, 80), Grey));

        uint[] still = builder.Draw(Side, Side);
        builder.List.Seconds = 0.5f;
        uint[] running = builder.Draw(Side, Side, new PaintArea(0, 0, Side, Side));
        builder.List.Seconds = 2;
        uint[] over = builder.Draw(Side, Side, new PaintArea(0, 0, Side, Side));

        over.Should().Equal(still);
        (running[(50 * Side) + 72] & 255).Should().BeGreaterThan(120, "its crest is lit");
        (running[(50 * Side) + 85] & 255).Should().Be(100, "it isn't there yet");
    }

    private static void AddGlitched(PaintSurfaceTestsBuilder builder, PaintGlitch glitch, int clip)
    {
        int group = builder.List.AddGroup(Matrix3x2.Identity, 1, clip, true);
        int warp = builder.List.AddGlitch(Matrix3x2.Identity, new Vector2(30, 30), glitch, clip, PaintList.None);
        builder.List.SetWarp(group, warp);
        builder.List.AddBox(group, new PaintBox(new Vector2(30, 30), new Vector2(40, 40), Grey));
    }

    private static int[] FindStarts(uint[] pixels)
    {
        int[] starts = new int[Side];
        for (int y = 0; y < Side; y++)
        {
            starts[y] = -1;
            for (int x = Side - 1; x >= 0; x--)
            {
                if (pixels[(y * Side) + x] != 0)
                {
                    starts[y] = x;
                }
            }
        }

        return starts;
    }
}
