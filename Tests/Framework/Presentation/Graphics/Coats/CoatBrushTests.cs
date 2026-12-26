using System.Numerics;
using Straylight.Engine.Graphics.Scene;
using Straylight.Tests;

namespace Straylight.Framework.Graphics.Tests.Coats;

public sealed class CoatBrushTests
{
    private const float Long = CoatBrushTestsBuilder.Long;

    private static readonly Vector3 Up = Vector3.UnitY;

    private readonly CoatBrushTestsBuilder _builder = new CoatBrushTestsBuilder();

    [Fact]
    public void LaysAllInItsHardMiddleAndLessAndLessTowardItsRim()
    {
        AddFloor();
        _builder.Radius = 1;
        _builder.Falloff = 0.5f;

        _builder.Lay(Vector3.Zero, Up, Long).Should().Be(0);

        _builder.Read(Vector3.Zero, Up).Should().Be(1);
        _builder.Read(new Vector3(0.4f, 0, 0), Up).Should().Be(1);
        _builder.Read(new Vector3(0, 0, -0.93f), Up).Should().BeInRange(0.2f, 0.95f);
        _builder.Read(new Vector3(0.75f, 0, 0.8f), Up).Should().Be(0, "that is farther than a metre away");
        float before = 1;
        for (float away = 0.5f; away < 1.2f; away += 0.05f)
        {
            float here = _builder.Read(new Vector3(away, 0, 0), Up);
            here.Should().BeLessThanOrEqualTo(before);
            before = here;
        }

        before.Should().Be(0);
    }

    [Fact]
    public void ASmallBrushLaysAsMuchAsALargeOne()
    {
        // It lies between two of the corners the paint is kept at, whichever way it is moved.
        AddFloor();
        _builder.Radius = 0.2f;
        _builder.Falloff = 0.2f;

        for (int step = 0; step < 10; step++)
        {
            Vector3 place = new Vector3(step * 0.323f, 0, step * 0.317f);
            _builder.Lay(place, Up, Long);

            _builder.Read(place, Up).Should().BeGreaterThan(0.75f);
        }
    }

    [Fact]
    public void ManyShortDabsComeToWhatOneLongOneDoes()
    {
        AddFloor();
        Vector3 other = new Vector3(3, 0, 0);

        _builder.Lay(Vector3.Zero, Up, 0.2f);
        for (int i = 0; i < 20; i++)
        {
            _builder.Lay(other, Up, 0.01f);
        }

        for (float away = 0; away < 0.5f; away += 0.05f)
        {
            float once = _builder.Read(new Vector3(away, 0, 0), Up);
            float often = _builder.Read(other + new Vector3(away, 0, 0), Up);
            often.Should().BeApproximately(once, 0.02f);
        }
    }

    [Fact]
    public void TakesAwayWhatItLaidAndLeavesNoBricks()
    {
        AddFloor();
        _builder.Lay(Vector3.Zero, Up, Long);
        _builder.Coat.Count.Should().BeGreaterThan(0);
        _builder.Radius = 1;

        _builder.TakeAway(Vector3.Zero, Up, 0.05f);
        _builder.Read(Vector3.Zero, Up).Should().BeInRange(0.4f, 0.8f, "it had no time for more");
        for (int i = 0; i < 100; i++)
        {
            _builder.TakeAway(Vector3.Zero, Up, 0.05f);
        }

        _builder.Read(Vector3.Zero, Up).Should().Be(0);
        _builder.Coat.Count.Should().Be(0);
    }

    [Fact]
    public void PaintsRoundTheEndOfAThinWallAndNotItsOtherFace()
    {
        // 10 cm thick, its face along z = 0.05, and the brush by its end.
        _builder.AddBox(new Vector3(0, 1, 0), new Vector3(2, 2, 0.1f));

        _builder.Lay(new Vector3(0.9f, 1, 0.05f), Vector3.UnitZ, Long);

        _builder.Read(new Vector3(0.95f, 1, 0.05f), Vector3.UnitZ).Should().BeGreaterThan(0.8f);
        _builder.Read(new Vector3(1, 1, 0), Vector3.UnitX).Should().BeGreaterThan(0.8f);
        _builder.Read(new Vector3(0.95f, 1, -0.05f), -Vector3.UnitZ).Should().Be(0);
    }

    [Fact]
    public void ReachesNothingFarBehindWhatItIsHeldTo()
    {
        AddFloor();
        _builder.AddFlat(new Vector3(0, 0.8f, 0), new Vector3(0, 0, 4), new Vector3(4, 0, 0));
        _builder.Radius = 2;

        _builder.Lay(new Vector3(0, 0.8f, 0), Up, Long);

        _builder.Read(new Vector3(0, 0.8f, 0), Up).Should().Be(1);
        _builder.Read(Vector3.Zero, Up).Should().Be(0, "the floor below the table was not meant");
    }

    [Theory]
    [InlineData(0, 0.3f)]
    [InlineData(0.03f, 0.3f)]
    [InlineData(0.07f, 0.3f)]
    [InlineData(0, 0.2f)]
    public void PaintsNoFloorInTheRoomBehindTheWallItIsHeldTo(float shift, float thick)
    {
        // The wall's outer face lies along z = shift; the room's floor meets its inner face, and the brush is held out there by the floor.
        _builder.AddBox(new Vector3(0, 1, shift - (thick / 2)), new Vector3(6, 4, thick));
        _builder.AddFlat(new Vector3(0, 0, shift - thick - 2), new Vector3(0, 0, 2), new Vector3(3, 0, 0));
        _builder.Radius = 0.6f;
        _builder.Falloff = 0.5f;

        _builder.Lay(new Vector3(0, 0.1f, shift), Vector3.UnitZ, Long);

        _builder.Read(new Vector3(0, 0.1f, shift), Vector3.UnitZ).Should().Be(1);
        _builder.Read(new Vector3(0.25f, 0, shift), Vector3.UnitZ).Should().Be(1);
        for (float behind = 0.01f; behind < 0.4f; behind += 0.02f)
        {
            _builder.Read(new Vector3(0, 0, shift - thick - behind), Up).Should().BeLessThan(0.05f, "{0} m behind the wall is in the room", behind);
        }
    }

    [Fact]
    public void PaintsNoFloorInTheRoomBehindAHousesCorner()
    {
        // Walls 30 cm thick meet at x = 0, z = 0 and go to the left and back from there.
        _builder.AddBox(new Vector3(-3, 1, -0.15f), new Vector3(6, 4, 0.3f));
        _builder.AddBox(new Vector3(-0.15f, 1, -3.15f), new Vector3(0.3f, 4, 5.7f));
        _builder.AddFlat(new Vector3(-2.3f, 0, -2.3f), new Vector3(0, 0, 2), new Vector3(2, 0, 0));
        _builder.Radius = 0.6f;
        _builder.Falloff = 0.5f;

        _builder.Lay(new Vector3(-0.1f, 0, 0), Vector3.UnitZ, Long);

        _builder.Read(new Vector3(-0.05f, 0, 0), Vector3.UnitZ).Should().Be(1);
        _builder.Read(new Vector3(0, 0, -0.2f), Vector3.UnitX).Should().BeGreaterThan(0.9f, "it goes round the corner");
        for (float inside = 0.05f; inside < 0.5f; inside += 0.05f)
        {
            _builder.Read(new Vector3(-0.3f - inside, 0, -0.3f - inside), Up).Should().Be(0);
        }
    }

    [Theory]
    [InlineData(0, 0.3f)]
    [InlineData(0.05f, 0.3f)]
    [InlineData(0.02f, 0.2f)]
    public void PaintsNothingBeyondAWallThatStandsBesideIt(float shift, float thick)
    {
        // The wall stands on the floor, which goes on under it and into the next room; the brush is by its foot.
        AddFloor();
        _builder.AddBox(new Vector3(shift - (thick / 2), 1.5f, 0), new Vector3(thick, 3, 8));
        _builder.Radius = 0.6f;
        _builder.Falloff = 0.5f;

        _builder.Lay(new Vector3(shift + 0.1f, 0, 0), Up, Long);

        _builder.Read(new Vector3(shift + 0.1f, 0, 0), Up).Should().Be(1);
        _builder.Read(new Vector3(shift, 0.2f, 0), Vector3.UnitX).Should().BeGreaterThan(0.9f, "that is the wall's near face");
        for (float beyond = 0.02f; beyond < 0.4f; beyond += 0.02f)
        {
            _builder.Read(new Vector3(shift - thick, beyond, 0), -Vector3.UnitX).Should().BeLessThan(0.05f, "that is its other face");
            _builder.Read(new Vector3(shift - thick - beyond, 0, 0), Up).Should().BeLessThan(0.05f, "that is the next room");
        }
    }

    [Fact]
    public void PaintsThroughADoorAsFarAsItIsWide()
    {
        // The wall is 20 cm thick and has an opening of 90 cm; the brush is on the floor before it.
        AddFloor();
        _builder.AddBox(new Vector3(0, 1.5f, 2.45f), new Vector3(0.2f, 3, 4));
        _builder.AddBox(new Vector3(0, 1.5f, -2.45f), new Vector3(0.2f, 3, 4));
        _builder.Radius = 0.8f;
        _builder.Falloff = 0.3f;

        _builder.Lay(new Vector3(0.3f, 0, 0), Up, Long);

        _builder.Read(new Vector3(-0.2f, 0, 0), Up).Should().BeGreaterThan(0.9f);
        _builder.Read(new Vector3(-0.6f, 0, 0), Up).Should().Be(0, "that is farther than it reaches");
    }

    [Fact]
    public void PaintsWhatIsSeenThroughAnOpening()
    {
        // A window of 80 cm in a wall, with its glass 20 cm back.
        _builder.AddBox(new Vector3(-1.4f, 0, -0.15f), new Vector3(2, 4, 0.3f));
        _builder.AddBox(new Vector3(1.4f, 0, -0.15f), new Vector3(2, 4, 0.3f));
        _builder.AddFlat(new Vector3(0, 0, -0.2f), new Vector3(0.4f, 0, 0), new Vector3(0, 2, 0));
        _builder.Radius = 0.6f;
        _builder.Falloff = 0.5f;

        _builder.Lay(new Vector3(-0.5f, 0, 0), Vector3.UnitZ, Long);

        _builder.Read(new Vector3(-0.4f, 0, -0.1f), Vector3.UnitX).Should().BeGreaterThan(0.9f, "that is the opening's side");
        _builder.Read(new Vector3(-0.35f, 0, -0.2f), Vector3.UnitZ).Should().BeGreaterThan(0.9f, "that is the glass");
    }

    [Fact]
    public void PaintsAWallBehindASignWhereItIsHeldToIt()
    {
        // The sign hangs 20 cm before the wall, and one looks in behind it from the side.
        _builder.AddFlat(Vector3.Zero, new Vector3(3, 0, 0), new Vector3(0, 2, 0));
        _builder.AddBox(new Vector3(0, 0, 0.25f), new Vector3(1.4f, 1, 0.1f));
        _builder.Radius = 0.4f;

        _builder.Lay(new Vector3(0.2f, 0, 0), Vector3.UnitZ, Long);

        _builder.Read(new Vector3(0.2f, 0, 0), Vector3.UnitZ).Should().Be(1);
    }

    [Fact]
    public void WipesNothingBehindTheWallItIsHeldTo()
    {
        AddFloor();
        _builder.AddBox(new Vector3(0, 1, 0.15f), new Vector3(6, 4, 0.3f));
        _builder.Radius = 0.6f;
        _builder.Lay(new Vector3(0, 0, -0.2f), Up, Long);
        float before = _builder.Read(new Vector3(0, 0, -0.1f), Up);

        _builder.TakeAway(new Vector3(0, 0.1f, 0.3f), Vector3.UnitZ, Long);

        before.Should().BeGreaterThan(0.5f);
        _builder.Read(new Vector3(0, 0, -0.1f), Up).Should().Be(before);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(20)]
    [InlineData(45)]
    [InlineData(80)]
    public void HasNoSeamsRoundAColumn(float degrees)
    {
        const float Radius = 0.4f;
        _builder.AddColumn(Radius, 3);
        Vector3 facing = CoatBrushTestsBuilder.Around(degrees * MathF.PI / 180);

        _builder.Lay((facing * Radius) + (Up * 1.5f), facing, 0.15f);

        for (float height = 1.05f; height < 2; height += 0.1f)
        {
            float steepest = _builder.FindSteepest(
                along => (CoatBrushTestsBuilder.Around(along / Radius) * Radius) + (Up * height),
                along => CoatBrushTestsBuilder.Around(along / Radius),
                Radius * MathF.Tau);
            steepest.Should().BeLessThan(0.06f, "from all to nothing takes 30 cm and more, at a height of {0}", height);
        }
    }

    [Fact]
    public void MakesBricksOnlyWhereTheSurfaceIs()
    {
        AddFloor();
        _builder.AddFlat(new Vector3(-4, 2, 0), new Vector3(0, 0, 4), new Vector3(0, -2, 0));
        _builder.Radius = 2;

        _builder.Lay(Vector3.Zero, Up, Long);

        // The floor lies in one layer of bricks, and a circle of 2 m touches at most 6 by 6 of them.
        _builder.Coat.Count.Should().BeInRange(20, 36);
        for (int brick = 0; brick < _builder.Coat.Count; brick++)
        {
            int side;
            int deep;
            Coat.ReadKey(_builder.Coat.GetKey(brick), out side, out _, out _, out deep);
            side.Should().Be(2);
            deep.Should().Be(0);
        }
    }

    [Fact]
    public void LeavesTheOtherLayersAsTheyAre()
    {
        AddFloor();
        _builder.Lay(Vector3.Zero, Up, 0.1f, 3);
        float before = _builder.Read(new Vector3(0.1f, 0, 0.1f), Up, 3);

        _builder.Lay(Vector3.Zero, Up, Long, 2);
        _builder.TakeAway(Vector3.Zero, Up, Long);

        _builder.Read(new Vector3(0.1f, 0, 0.1f), Up, 3).Should().Be(before);
        _builder.Read(Vector3.Zero, Up, 2).Should().Be(1);
    }

    [Fact]
    public void TellsWhereAFifthLayerFindsNoRoom()
    {
        AddFloor();
        _builder.Radius = 0.3f;
        for (int layer = 1; layer <= 4; layer++)
        {
            _builder.Lay(new Vector3(0.4f, 0, 0.4f), Up, Long, layer).Should().Be(0);
        }

        _builder.Radius = 1;
        int refused = _builder.Lay(new Vector3(0.4f, 0, 0.4f), Up, Long, 5);

        refused.Should().Be(1);
        _builder.Read(new Vector3(0.4f, 0, 0.4f), Up, 5).Should().Be(0);
        _builder.Read(new Vector3(0.4f, 0, 0.4f), Up, 1).Should().Be(1);
        _builder.Read(new Vector3(-0.3f, 0, 0.4f), Up, 5).Should().BeGreaterThan(0.2f, "beside it there is room");
    }

    [Fact]
    public void SmoothingEvensOutAnEdgeAndMovesNoPaintAway()
    {
        AddFloor();
        _builder.Radius = 0.8f;
        _builder.Falloff = 0;
        _builder.Lay(Vector3.Zero, Up, Long);
        float hard = FindSteepestAcross();
        float before = SumAcross();
        _builder.Radius = 2;

        for (int i = 0; i < 20; i++)
        {
            _builder.Smooth(Vector3.Zero, Up, 0.05f);
        }

        FindSteepestAcross().Should().BeLessThan(hard / 2);
        SumAcross().Should().BeApproximately(before, before * 0.12f);
        _builder.Read(Vector3.Zero, Up).Should().BeGreaterThan(0.95f);
    }

    [Fact]
    public void PaintMadeLaterMeetsWhatWasThere()
    {
        // The floor ends just before the border of two bricks where the first is painted, and is then made longer.
        _builder.AddFlat(new Vector3(-0.38f, 0, 0), new Vector3(0, 0, 2), new Vector3(0.33f, 0, 0));
        _builder.Radius = 1;
        _builder.Lay(new Vector3(-0.1f, 0, 0), Up, Long);
        _builder.Surface.Clear();
        AddFloor();

        _builder.Radius = 0.2f;
        _builder.Lay(new Vector3(0.5f, 0, 0), Up, 0.02f);

        float steepest = _builder.FindSteepest(along => new Vector3(along - 0.7f, 0, 0.02f), along => Up, 2);
        steepest.Should().BeLessThan(0.15f, "all of it goes over a cell of 10 cm at the least");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void WhateverIsPaintedRunsOnFromBrickToBrick(int seed)
    {
        // A floor and a box on it, painted, wiped and smoothed anywhere with any brush.
        AddFloor();
        Vector3 size = new Vector3(1.7f, 1.3f, 0.9f);
        _builder.AddBox(new Vector3(0, size.Y / 2, 0), size);
        Random random = new Random(seed);
        for (int dab = 0; dab < 300; dab++)
        {
            Vector3 place = new Vector3(random.NextSingle() - 0.5f, random.NextSingle() - 0.5f, random.NextSingle() - 0.5f) * 5;
            Vector3 normal = Up;
            place.Y = 0;
            if (dab % 3 > 0)
            {
                int axis = random.Next(3);
                float sign = random.Next(2) == 0 ? 1 : -1;
                normal = Vector3.Zero;
                normal[axis] = sign;
                place = (new Vector3(random.NextSingle(), random.NextSingle(), random.NextSingle()) - new Vector3(0.5f)) * size;
                place[axis] = sign * size[axis] / 2;
                place.Y += size.Y / 2;
            }

            int layer = random.Next(1, 4);
            _builder.Radius = 0.05f + (random.NextSingle() * 1.5f);
            _builder.Falloff = random.NextSingle();
            _builder.Strength = random.NextSingle();
            _builder.Use(random.Next(3), place, normal, random.NextSingle() * 0.5f, layer).Should().Be(0);
        }

        _builder.Coat.Count.Should().BeGreaterThan(20);
        _builder.CheckBorders();
    }

    [Fact]
    public void PaintsTheOutsideOfAThingThatIsMirroredTurnedAndStretched()
    {
        Matrix4x4 world = Matrix4x4.CreateScale(-2, 1, 0.5f) * Matrix4x4.CreateRotationY(0.6f) * Matrix4x4.CreateTranslation(7, 1, -3);
        _builder.World = world;
        _builder.AddBox(Vector3.Zero, Vector3.One);

        _builder.Lay(Vector3.UnitX * 0.5f, Vector3.UnitX, Long);

        _builder.Read(Vector3.UnitX * 0.5f, Vector3.UnitX).Should().Be(1);
        _builder.Read(Vector3.UnitX * -0.5f, -Vector3.UnitX).Should().Be(0);
        for (int brick = 0; brick < _builder.Coat.Count; brick++)
        {
            int side;
            Coat.ReadKey(_builder.Coat.GetKey(brick), out side, out _, out _, out _);
            side.Should().NotBe(1, "that is the side that faces the other way");
        }
    }

    [Fact]
    public void ADabAllocatesNothing()
    {
        AddFloor();
        _builder.Radius = 1;
        _builder.Lay(Vector3.Zero, Up, 0.1f);
        _builder.Smooth(Vector3.Zero, Up, 0.1f);
        Action dab = () =>
        {
            _builder.Lay(Vector3.Zero, Up, 0.01f);
            _builder.Smooth(Vector3.Zero, Up, 0.01f);
        };

        Allocations.Least(dab).Should().Be(0);
    }

    // 8 m wide, at a height between two of the corners the paint is kept at.
    private void AddFloor()
    {
        _builder.AddFlat(Vector3.Zero, new Vector3(0, 0, 4), new Vector3(4, 0, 0));
    }

    private float FindSteepestAcross()
    {
        return _builder.FindSteepest(along => new Vector3(along - 2, 0, 0.03f), along => Up, 4);
    }

    private float SumAcross()
    {
        float sum = 0;
        for (float x = -2; x < 2; x += 0.05f)
        {
            for (float z = -2; z < 2; z += 0.05f)
            {
                sum += _builder.Read(new Vector3(x, 0, z), Up);
            }
        }

        return sum;
    }
}
