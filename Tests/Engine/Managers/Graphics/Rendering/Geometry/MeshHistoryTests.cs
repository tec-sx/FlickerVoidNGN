using System.Numerics;
using Straylight.Engine.Managers.Graphics.Rendering.Geometry;

namespace Straylight.Engine.Managers.Graphics.Tests.Rendering.Geometry;

public sealed class MeshHistoryTests
{
    private readonly MeshHistory _history = new MeshHistory();

    [Fact]
    public void TellsWhereAMeshStoodTheFrameBefore()
    {
        Matrix4x4 place = Matrix4x4.CreateTranslation(1, 2, 3);
        _history.Begin(2);
        _history.Keep(1, 7, place, 2);

        _history.Begin(2);
        bool known = _history.TryGetBefore(1, 7, out Matrix4x4 world, out int level);

        known.Should().BeTrue();
        world.Should().Be(place);
        level.Should().Be(2);
    }

    [Fact]
    public void FindsAMeshWhoseRowMovedByItsId()
    {
        Matrix4x4 place = Matrix4x4.CreateTranslation(1, 2, 3);
        _history.Begin(3);
        _history.Keep(0, 5, Matrix4x4.Identity, 0);
        _history.Keep(1, 6, Matrix4x4.Identity, 0);
        _history.Keep(2, 7, place, 1);

        _history.Begin(2);
        bool known = _history.TryGetBefore(0, 7, out Matrix4x4 world, out int _);
        bool stayed = _history.TryGetBefore(1, 6, out Matrix4x4 _, out int _);
        bool added = _history.TryGetBefore(1, 8, out Matrix4x4 _, out int _);

        known.Should().BeTrue("the last row took the place of the one removed");
        world.Should().Be(place);
        stayed.Should().BeTrue();
        added.Should().BeFalse("no mesh of that id was drawn");
    }

    [Fact]
    public void ForgetsAMeshAFrameDidNotDraw()
    {
        _history.Begin(1);
        _history.Keep(0, 7, Matrix4x4.Identity, 0);
        _history.Begin(1);

        _history.Begin(1);

        _history.TryGetBefore(0, 7, out Matrix4x4 _, out int _).Should().BeFalse();
    }

    [Fact]
    public void TellsWhereAPoseLayOnlyInThePalettesFrameBefore()
    {
        _history.Begin(2);
        _history.Keep(0, 7, Matrix4x4.Identity, 0);
        _history.KeepPose(0, 10, 100, 200, 300);
        _history.Keep(1, 8, Matrix4x4.Identity, 0);

        _history.Begin(2);
        bool posed = _history.TryGetPoseBefore(0, 7, 11, out uint joints, out uint scales, out uint morphs);
        bool later = _history.TryGetPoseBefore(0, 7, 12, out uint _, out uint _, out uint _);
        bool unposed = _history.TryGetPoseBefore(1, 8, 11, out uint _, out uint _, out uint _);

        posed.Should().BeTrue();
        joints.Should().Be(100);
        scales.Should().Be(200);
        morphs.Should().Be(300);
        later.Should().BeFalse();
        unposed.Should().BeFalse();
    }
}
