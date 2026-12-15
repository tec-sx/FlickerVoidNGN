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
    public void LendsAPoseItsOwnersJointsWithoutCopyingThem()
    {
        SkinPalette skins = new SkinPalette();
        int room = skins.Joints.Length;
        Vector4[] owned = new Vector4[2000];
        Vector4[] scales = new Vector4[1000];
        owned[3] = new Vector4(1, 2, 3, 4);
        skins.Begin();

        int pose = skins.Lend(owned, 1000, scales, true, 2);
        owned[5] = new Vector4(5, 6, 7, 8);

        skins.JointCount[pose].Should().Be(1000);
        skins.JointTotal.Should().Be(1000);
        skins.ScaleTotal.Should().Be(1000);
        skins.IsLent(pose).Should().BeTrue();
        skins.ReadJoints(pose)[3].Should().Be(new Vector4(1, 2, 3, 4));
        skins.ReadJoints(pose)[5].Should().Be(new Vector4(5, 6, 7, 8), "the palette reads the owner's array where it is");
        skins.ReadScales(pose).Length.Should().Be(1000);
        skins.GetMorphs(pose).Length.Should().Be(2);
        skins.Joints.Length.Should().Be(room, "a lent pose takes no room of the palette's own");
    }

    [Fact]
    public void LaysReservedAndLentPosesOutAsOne()
    {
        SkinPalette skins = new SkinPalette();
        Vector4[] owned = new Vector4[4];
        owned[0] = Vector4.One;
        skins.Begin();

        int first = skins.Reserve(3, false, true, 0);
        int lent = skins.Lend(owned, 2, null, false, 0);
        int last = skins.Reserve(1, true, true, 0);
        skins.GetJoints(last)[0] = new Vector4(9);

        skins.JointStart[lent].Should().Be(3);
        skins.JointStart[last].Should().Be(5);
        skins.ScaleStart[lent].Should().Be(SkinPalette.None);
        skins.IsLent(first).Should().BeFalse();
        skins.ReadJoints(lent)[0].Should().Be(Vector4.One);
        skins.ReadJoints(last)[0].Should().Be(new Vector4(9));
        skins.ReadScales(lent).IsEmpty.Should().BeTrue();
        skins.Changed[lent].Should().BeFalse();
    }

    [Fact]
    public void ACopyKeepsTheLentPoses()
    {
        SkinPalette skins = new SkinPalette();
        Vector4[] owned = new Vector4[2];
        owned[1] = new Vector4(3);
        skins.Begin();
        skins.Reserve(1, false, true, 0);
        skins.Lend(owned, 1, null, true, 0);
        SkinPalette copy = new SkinPalette();

        copy.CopyFrom(skins);

        copy.IsLent(1).Should().BeTrue();
        copy.ReadJoints(1)[1].Should().Be(new Vector4(3));
        copy.IsLent(0).Should().BeFalse();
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
