using System.Numerics;

using FlickerVoid.Engine.Ui.Drawing;

namespace FlickerVoid.Engine.Ui.Tests.Drawing;

public sealed class DrawListTests
{
    private readonly DrawList _list = new();

    [Fact]
    public void StartsWithTheWindowsPlacementAndNoQuads()
    {
        _list.Placements.ToArray().Should().Equal(UiPlacement.Identity);
        _list.Quads.Length.Should().Be(0);
    }

    [Fact]
    public void CountsAChangedPlacementAndNotAnEqualOne()
    {
        int needle = _list.AddPlacement(UiPlacement.Identity);
        int version = _list.PlacementVersion;

        _list.SetPlacement(needle, UiPlacement.Identity);
        int unchanged = _list.PlacementVersion;
        _list.SetPlacement(needle, UiPlacement.At(new Vector2(4, 0)));

        unchanged.Should().Be(version);
        _list.PlacementVersion.Should().Be(version + 1);
        _list.GetPlacement(needle).Should().Be(UiPlacement.At(new Vector2(4, 0)));
    }

    [Fact]
    public void LeavesTheQuadsAloneWhenAPlacementChanges()
    {
        _list.Add(UiQuad.Box(new UiRect(0, 0, 10, 10), UiColor.White));
        int quads = _list.QuadVersion;

        _list.SetPlacement(0, UiPlacement.At(Vector2.One));

        _list.QuadVersion.Should().Be(quads);
    }

    [Fact]
    public void AllocatesNothingWhenOnlyPlacementsChange()
    {
        int needle = _list.AddPlacement(UiPlacement.Identity);
        _list.Add(UiQuad.Box(new UiRect(0, 0, 8, 40), UiColor.White, needle));
        _list.SetPlacement(needle, UiPlacement.At(Vector2.One));

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int frame = 0; frame < 100; frame++)
        {
            Matrix3x2 turn = Matrix3x2.CreateRotation(frame * 0.01f);
            _list.SetPlacement(needle, new UiPlacement(turn));
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        allocated.Should().Be(0);
    }

    [Fact]
    public void RefusesAQuadOfAPlacementItDoesNotHave()
    {
        UiQuad quad = UiQuad.Box(new UiRect(0, 0, 10, 10), UiColor.White, placement: 3);

        Action add = () => _list.Add(quad);

        add.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ClearKeepsOnlyTheWindowsPlacement()
    {
        _list.AddPlacement(UiPlacement.At(Vector2.One));
        _list.Add(UiQuad.Box(new UiRect(0, 0, 10, 10), UiColor.White, 1));

        _list.Clear();

        _list.Placements.Length.Should().Be(1);
        _list.Quads.Length.Should().Be(0);
    }

    [Fact]
    public void PacksQuadsAndPlacementsAsTheShaderReadsThem()
    {
        System.Runtime.CompilerServices.Unsafe.SizeOf<UiQuad>().Should().Be(UiQuad.Size);
        System.Runtime.CompilerServices.Unsafe.SizeOf<UiPlacement>().Should().Be(UiPlacement.Size);
    }
}
