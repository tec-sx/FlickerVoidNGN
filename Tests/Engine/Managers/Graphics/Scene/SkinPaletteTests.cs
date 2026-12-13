using System;
using System.Numerics;

using AwesomeAssertions;

using Straylight.Engine.Managers.Graphics.Scene;

namespace Straylight.Engine.Managers.Graphics.Tests.Scene;

public sealed class SkinPaletteTests
{
    [Fact]
    public void ReservesEachPoseItsJointsScalesAndMorphsAfterTheLast()
    {
        SkinPalette skins = new SkinPalette();
        skins.Begin();

        int first = skins.Reserve(3, false, true, 0);
        int second = skins.Reserve(2, true, false, 4);

        skins.Count.Should().Be(2);
        skins.JointStart[second].Should().Be(3);
        skins.GetJoints(first).Length.Should().Be(6, "a joint is two float4s");
        skins.GetJoints(second).Length.Should().Be(4);
        skins.GetScales(first).IsEmpty.Should().BeTrue();
        skins.GetScales(second).Length.Should().Be(2);
        skins.GetMorphs(first).IsEmpty.Should().BeTrue();
        skins.GetMorphs(second).Length.Should().Be(4);
        skins.Changed[first].Should().BeTrue();
        skins.Changed[second].Should().BeFalse();
        skins.JointTotal.Should().Be(5);
        skins.MorphTotal.Should().Be(4);
    }

    [Fact]
    public void ClearsTheMorphWeightsItReserves()
    {
        SkinPalette skins = new SkinPalette();
        skins.Begin();
        int pose = skins.Reserve(1, false, true, 2);
        skins.GetMorphs(pose)[1] = 0.5f;

        skins.Begin();
        int again = skins.Reserve(1, false, true, 2);

        skins.GetMorphs(again)[1].Should().Be(0);
    }

    [Fact]
    public void RemembersWhichPosesTheFrameBeforeSaw()
    {
        SkinPalette skins = new SkinPalette();
        skins.Begin();
        int seen = skins.Reserve(1, false, true, 0);
        int unseen = skins.Reserve(1, false, true, 0);
        skins.WasSeen(unseen).Should().BeTrue("no view was drawn the frame before, so nothing put it off screen");
        skins.MarkDrawn();
        skins.Seen[seen] = true;

        skins.Begin();

        skins.WasSeen(seen).Should().BeTrue();
        skins.WasSeen(unseen).Should().BeFalse("the frame's view did not see it");
        skins.WasSeen(5).Should().BeTrue("the frame before had no such pose");
        skins.Count.Should().Be(0);
        skins.Frame.Should().Be(2);
    }

    [Fact]
    public void CopiesAnotherPalettesPosesAndFrame()
    {
        SkinPalette skins = new SkinPalette();
        skins.Begin();
        int pose = skins.Reserve(1, true, true, 1);
        skins.GetJoints(pose)[1] = new Vector4(1, 2, 3, 0);
        skins.GetScales(pose)[0] = Vector4.One;
        skins.GetMorphs(pose)[0] = 0.25f;
        SkinPalette copy = new SkinPalette();

        copy.CopyFrom(skins);
        copy.Begin();
        copy.Reserve(1, false, true, 0);
        copy.CopyFrom(skins);

        copy.Count.Should().Be(1);
        copy.Frame.Should().Be(skins.Frame);
        copy.GetJoints(pose)[1].Should().Be(new Vector4(1, 2, 3, 0));
        copy.GetScales(pose)[0].Should().Be(Vector4.One);
        copy.GetMorphs(pose)[0].Should().Be(0.25f);
    }
}
