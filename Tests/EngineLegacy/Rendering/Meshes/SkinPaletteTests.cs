using System.Numerics;

using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Runtime.Geometry;

namespace FlickerVoid.EngineLegacy.Rendering.Tests.Meshes;

public sealed class SkinPaletteTests
{
    private readonly SkinPalette _palette = new SkinPaletteTestsBuilder().Build();

    [Fact]
    public void ReservesEachMeshsJointsOneAfterAnother()
    {
        _palette.Begin();

        SkinPose first = _palette.Reserve(entity: 4, jointCount: 3, scaled: false, changed: true);
        SkinPose second = _palette.Reserve(entity: 9, jointCount: 2, scaled: false, changed: false);

        first.Should().Be(new SkinPose(0, 3, -1, true, 0));
        second.Should().Be(new SkinPose(3, 2, -1, false, 1));
        _palette.Joints.Length.Should().Be(10, "every joint takes two float4s");
        _palette.Scales.IsEmpty.Should().BeTrue();
        _palette.TryGet(9, out SkinPose found).Should().BeTrue();
        found.Should().Be(second);
    }

    [Fact]
    public void ReservesScalesOnlyForMeshesWithScaledJoints()
    {
        _palette.Begin();

        _palette.Reserve(entity: 1, jointCount: 4, scaled: false, changed: true);
        SkinPose scaled = _palette.Reserve(entity: 2, jointCount: 3, scaled: true, changed: true);

        scaled.ScaleOffset.Should().Be(0);
        _palette.Scales.Length.Should().Be(3);
        _palette.GetScales(scaled).Length.Should().Be(3);
    }

    [Fact]
    public void ReservesMorphWeightsOnlyForMeshesWithMorphs()
    {
        _palette.Begin();

        SkinPose rigid = _palette.Reserve(entity: 1, jointCount: 2, scaled: false, changed: true);
        SkinPose smiling = _palette.Reserve(entity: 2, jointCount: 2, scaled: false, changed: true, morphCount: 3);
        SkinPose blinking = _palette.Reserve(entity: 3, jointCount: 2, scaled: false, changed: true, morphCount: 2);
        _palette.GetMorphs(blinking)[1] = 0.5f;

        rigid.MorphOffset.Should().Be(-1);
        _palette.GetMorphs(rigid).IsEmpty.Should().BeTrue();
        smiling.MorphOffset.Should().Be(0);
        blinking.MorphOffset.Should().Be(3);
        blinking.MorphCount.Should().Be(2);
        _palette.Morphs.ToArray().Should().Equal(0, 0, 0, 0, 0.5f);
        _palette.Begin();
        _palette.Morphs.IsEmpty.Should().BeTrue();
    }

    [Fact]
    public void CountsTheBytesOfTheJointsScalesAndMorphWeightsItHolds()
    {
        _palette.Begin();

        _palette.Reserve(entity: 1, jointCount: 3, scaled: true, changed: true, morphCount: 2);
        _palette.Reserve(entity: 2, jointCount: 2, scaled: false, changed: false);

        _palette.Bytes.Should().Be((5 * 32) + (3 * 16) + (2 * 4), "a joint is two float4s, a scale one and a weight a float");
        _palette.Begin();
        _palette.Bytes.Should().Be(0);
    }

    [Fact]
    public void KeepsWhatWasFilledWhenItGrows()
    {
        _palette.Begin();
        SkinPose first = _palette.Reserve(entity: 1, jointCount: 1, scaled: false, changed: true);
        _palette.GetJoints(first)[0] = new Vector4(1, 2, 3, 4);

        _palette.Reserve(entity: 2, jointCount: 1000, scaled: false, changed: true);

        _palette.GetJoints(first)[0].Should().Be(new Vector4(1, 2, 3, 4));
    }

    [Fact]
    public void GivesEachPoseTheBoxSetForItsSkinAndNoneWhereNoneWasSet()
    {
        _palette.Begin();
        SkinPose boxed = _palette.Reserve(entity: 3, jointCount: 2, scaled: false, changed: true);
        _palette.Reserve(entity: 5, jointCount: 2, scaled: false, changed: true);
        Bounds reach = new(new Vector3(-1, 0, -1), new Vector3(1, 2, 1));

        _palette.SetBounds(boxed, reach);

        _palette.TryGetBounds(3, out Bounds found).Should().BeTrue();
        found.Should().Be(reach);
        _palette.TryGetBounds(5, out _).Should().BeFalse("a skin without a box is never culled");
        _palette.TryGetBounds(7, out _).Should().BeFalse();
        _palette.Begin();
        _palette.TryGetBounds(3, out _).Should().BeFalse();
    }

    [Fact]
    public void StartsEachFrameWithNoMeshPosed()
    {
        _palette.Begin();
        _palette.Reserve(entity: 1, jointCount: 2, scaled: true, changed: true);
        int frame = _palette.Frame;

        _palette.Begin();

        _palette.Frame.Should().Be(frame + 1);
        _palette.Count.Should().Be(0);
        _palette.Joints.IsEmpty.Should().BeTrue();
        _palette.Scales.IsEmpty.Should().BeTrue();
        _palette.TryGet(1, out _).Should().BeFalse();
    }

    [Fact]
    public void TellsWhichSkinsTheLastDrawnFramesViewsSaw()
    {
        _palette.Begin();
        _palette.WasSeen(4).Should().BeTrue("nothing drawn yet puts it off screen");
        _palette.MarkDrawn();
        _palette.MarkSeen(4);

        _palette.Begin();

        _palette.WasSeen(4).Should().BeTrue();
        _palette.WasSeen(9).Should().BeFalse();

        _palette.Begin();

        _palette.WasSeen(9).Should().BeTrue("the frame between drew no view");
    }
}
