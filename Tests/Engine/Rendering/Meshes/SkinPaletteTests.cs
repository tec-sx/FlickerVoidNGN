using System.Numerics;

using FlickerVoid.Engine.Rendering.Meshes;

namespace FlickerVoid.Engine.Rendering.Tests.Meshes;

public sealed class SkinPaletteTests
{
    private readonly SkinPalette _palette = new();

    [Fact]
    public void ReservesEachMeshsJointsOneAfterAnother()
    {
        _palette.Begin();

        SkinPose first = _palette.Reserve(entity: 4, jointCount: 3, scaled: false, changed: true);
        SkinPose second = _palette.Reserve(entity: 9, jointCount: 2, scaled: false, changed: false);

        first.Should().Be(new SkinPose(0, 3, -1, true));
        second.Should().Be(new SkinPose(3, 2, -1, false));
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
    public void KeepsWhatWasFilledWhenItGrows()
    {
        _palette.Begin();
        SkinPose first = _palette.Reserve(entity: 1, jointCount: 1, scaled: false, changed: true);
        _palette.GetJoints(first)[0] = new Vector4(1, 2, 3, 4);

        _palette.Reserve(entity: 2, jointCount: 1000, scaled: false, changed: true);

        _palette.GetJoints(first)[0].Should().Be(new Vector4(1, 2, 3, 4));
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
}
