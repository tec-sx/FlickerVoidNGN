using System;
using System.Numerics;
using System.Runtime.InteropServices;

using Straylight.Editor.Core.Water;
using Straylight.Editor.Tests.Viewports;

namespace Straylight.Editor.Tests.Core.Water;

[Collection(GameCollection.Name)]
public sealed class HollowFillTests : IDisposable
{
    private readonly ViewportViewModelLandscapeTestsBuilder _builder = new ViewportViewModelLandscapeTestsBuilder();
    private readonly HollowFill _fill = new HollowFill();

    [Fact]
    public void AHollowIsFilledToItsShoreAtTheLevel()
    {
        _builder.BuildWithGround();
        _builder.Shape(ViewportViewModelLandscapeTestsBuilder.Bowl);

        bool filled = _fill.Fill(_builder.Table, new Vector2(0, 0), -2);

        // The bowl sinks a metre each four, to -5 in its middle: at -2 it is 12 m round.
        filled.Should().BeTrue();
        ReadOnlySpan<Vector2> outline = CollectionsMarshal.AsSpan(_fill.Outline);
        HollowFill.MeasureArea(outline).Should().BeInRange(MathF.PI * 12 * 12, MathF.PI * 13.2f * 13.2f, "it goes a little into the bank");
        outline.Length.Should().BeInRange(6, 64);
        foreach (Vector2 corner in outline)
        {
            corner.Length().Should().BeInRange(11.5f, 13.6f);
        }

        HollowFill.FindDeepest(_builder.Table, outline).Y.Should().BeApproximately(-5, 0.3f);
    }

    [Fact]
    public void WaterThatWouldRunOffTheGroundFillsNothing()
    {
        _builder.BuildWithGround();
        _builder.Shape(ViewportViewModelLandscapeTestsBuilder.Bowl);

        bool over = _fill.Fill(_builder.Table, new Vector2(0, 0), 0.5f);
        bool dry = _fill.Fill(_builder.Table, new Vector2(60, 60), -1);

        over.Should().BeFalse("the ground round the bowl is at 0");
        dry.Should().BeFalse();
        _fill.Outline.Should().BeEmpty();
    }

    [Fact]
    public void TheShoreGoesRoundAnIslandAndFollowsALongHollow()
    {
        _builder.BuildWithGround();
        _builder.Shape(Trench);

        bool filled = _fill.Fill(_builder.Table, new Vector2(8, 30), -1);

        filled.Should().BeTrue();
        ReadOnlySpan<Vector2> outline = CollectionsMarshal.AsSpan(_fill.Outline);
        HollowFill.MeasureArea(outline).Should().BeInRange(20 * 80, 24 * 84, "the island in it is not cut out: the ground hides the water there");
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

    // 20 by 80 metres, 3 deep, with an island in its middle.
    private static float Trench(float x, float z)
    {
        bool isIsland = MathF.Abs(x) < 3 && MathF.Abs(z) < 3;
        if (MathF.Abs(x) < 10 && MathF.Abs(z) < 40 && !isIsland)
        {
            return -3;
        }

        return 0;
    }
}
