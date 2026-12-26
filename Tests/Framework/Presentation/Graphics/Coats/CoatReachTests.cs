using System.Numerics;
using Straylight.Framework.Graphics.Coats;
using Straylight.Tests;

namespace Straylight.Framework.Graphics.Tests.Coats;

public sealed class CoatReachTests
{
    private const float Never = float.PositiveInfinity;

    private readonly CoatReachTestsBuilder _builder = new CoatReachTestsBuilder();

    [Fact]
    public void InTheOpenItGetsStraightToAllAboutAndNoFartherThanItIs()
    {
        _builder.Build();

        Check(new Vector3(0, 0, -5), 0);
        Check(new Vector3(4, 4, 0), 0);
        Check(new Vector3(-6, 0, 0), 0);
        Check(new Vector3(10, 0, 0), Never);
        Check(new Vector3(7, 7, 0), Never);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(0.3f, false)]
    [InlineData(-0.015f, true)]
    public void ItDoesNotGoThroughAWallWhicheverWayItFaces(float shift, bool isTurned)
    {
        // With a shift of 0 the wall goes right through the corners.
        Vector3 across = new Vector3(40, 0, 0);
        Vector3 up = new Vector3(0, 40, 0);
        _builder.Centre = new Vector3(0, 0, shift);
        _builder.AddQuad(new Vector3(-20, -20, shift), isTurned ? up : across, isTurned ? across : up);
        _builder.Build();

        for (int x = -4; x <= 4; x++)
        {
            Check(new Vector3(x, 2, 0), 0);
            Check(new Vector3(x, 2, 3), 0);
            Check(new Vector3(x, 2, -2), Never);
            Check(new Vector3(x, 2, -4), Never);
        }
    }

    [Fact]
    public void ItDoesNotGoThroughAWallThatStandsBesideIt()
    {
        // The wall is a plane at x = 1.5, square to what the brush is held to.
        _builder.AddFloor();
        _builder.AddQuad(new Vector3(1.5f, -20, -20), new Vector3(0, 40, 0), new Vector3(0, 0, 40));
        _builder.Build();

        Check(new Vector3(-4, 0, 0), 0);
        Check(new Vector3(2, 0, 1), 0);
        Check(new Vector3(3, 0, 1), Never);
        Check(new Vector3(4, 2, 3), Never);
    }

    [Fact]
    public void WhatLiesBehindTheEndOfAWallIsAsFarOffAsTheWayRoundIt()
    {
        // The wall it is held to ends 3 to the right of it, so the first way past it is at 4.
        _builder.AddQuad(new Vector3(-20, -20, 0), new Vector3(23, 0, 0), new Vector3(0, 40, 0));
        _builder.Build();

        Check(new Vector3(4, 0, -3), 0);
        Check(new Vector3(3, 0, -3), 0);
        Check(new Vector3(2, 0, -3), 2);
        Check(new Vector3(1, 0, -3), 4);
        Check(new Vector3(0, 0, -3), Never);
    }

    [Fact]
    public void ItGoesOverAWallThatIsLowerThanItReaches()
    {
        // It stands on the floor at x = 1.5 and is 2.5 high; behind it the way leads down again.
        _builder.AddFloor();
        _builder.AddQuad(new Vector3(1.5f, -20, -1), new Vector3(0, 40, 0), new Vector3(0, 0, 3.5f));
        _builder.Build();

        Check(new Vector3(3, 0, 3), 0);
        Check(new Vector3(3, 0, 2), 0);
        Check(new Vector3(3, 0, 1), 2);
        Check(new Vector3(3, 0, 0), 4);
    }

    [Fact]
    public void ItGoesAlongANarrowPassage()
    {
        // A pipe along x that is 1.2 wide and holds a single row of corners, with the brush on its bottom.
        _builder.Centre = new Vector3(0.3f, 0, -0.6f);
        _builder.AddQuad(new Vector3(-20, -0.6f, -0.6f), new Vector3(40, 0, 0), new Vector3(0, 1.2f, 0));
        _builder.AddQuad(new Vector3(-20, -0.6f, 0.6f), new Vector3(40, 0, 0), new Vector3(0, 1.2f, 0));
        _builder.AddQuad(new Vector3(-20, -0.6f, -0.6f), new Vector3(40, 0, 0), new Vector3(0, 0, 1.2f));
        _builder.AddQuad(new Vector3(-20, 0.6f, -0.6f), new Vector3(40, 0, 0), new Vector3(0, 0, 1.2f));
        _builder.Build();

        Check(new Vector3(5, 0, 0), 0);
        Check(new Vector3(-5, 0, 0), 0);
        Check(new Vector3(3, 0, 2), Never);
        Check(new Vector3(-3, -3, 0), Never);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void NothingSlipsThroughBetweenTrianglesThatMeet(int seed)
    {
        // A wall turned anyhow, all of it slivers and large pieces about one place.
        Random random = new Random(seed);
        _builder.Normal = Vector3.Normalize(MakePlace(random));
        _builder.Centre = new Vector3(30, 10, -20);
        Vector3 across = Vector3.Normalize(Vector3.Cross(_builder.Normal, new Vector3(0.3f, 0.5f, 0.8f)));
        Vector3 up = Vector3.Cross(_builder.Normal, across);
        Vector3 middle = _builder.Centre + (across * 2.1f) - (up * 1.3f);
        float[] angles = new float[80];
        for (int index = 0; index < angles.Length; index++)
        {
            angles[index] = index % 4 == 0 ? index * MathF.Tau / angles.Length : random.NextSingle() * MathF.Tau;
        }

        Array.Sort(angles);
        for (int index = 0; index < angles.Length; index++)
        {
            float next = index + 1 < angles.Length ? angles[index + 1] : angles[0] + MathF.Tau;
            Vector3 first = middle + (((across * MathF.Cos(angles[index])) + (up * MathF.Sin(angles[index]))) * 40);
            Vector3 second = middle + (((across * MathF.Cos(next)) + (up * MathF.Sin(next))) * 40);
            _builder.AddTriangle(middle, first, second);
        }

        _builder.Build();
        for (int index = 0; index < 1000; index++)
        {
            Vector3 corner = CoatReachTestsBuilder.Floor(_builder.Centre + (MakePlace(random) * _builder.Radius * 1.8f));
            float over = Vector3.Dot(corner - _builder.Centre, _builder.Normal);
            if (over < -1.8f)
            {
                Check(corner, Never);
            }
            else if (over > -0.5f && _builder.IsWorkedOn(corner))
            {
                Check(corner, 0);
            }
        }
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 1)]
    [InlineData(6, 1)]
    [InlineData(20, 1)]
    [InlineData(29.4f, 1)]
    [InlineData(29.6f, 2)]
    [InlineData(60, 2)]
    [InlineData(200, 7)]
    public void UnevenGroundGetsNoHoles(float radius, float size)
    {
        // Slopes of every kind up to 60 degrees with stones as high as a cell, or as a step of a wide brush. What the shader reads off the
        // corners all over the ground, where the brush works, is all there or as good as that: a dip between four corners may take a little.
        Random random = new Random(4);
        int found = 0;
        int whole = 0;
        for (int run = 0; run < 12; run++)
        {
            _builder.Corners.Clear();
            _builder.Radius = radius;
            _builder.Centre = new Vector3(random.NextSingle(), random.NextSingle(), 0) * 30 * size;
            float slope = run * 1.7f / 12;
            float turn = random.NextSingle() * MathF.Tau;
            Func<float, float, float> height = (x, y) =>
                (((x * MathF.Cos(turn)) + (y * MathF.Sin(turn))) * slope) + (0.5f * size * MathF.Sin(x * 0.9f / size) * MathF.Cos(y * 0.8f / size));
            _builder.LayGround(height, 0.7f * size);
            _builder.Build();
            for (int index = 0; index < 1500; index++)
            {
                Vector3 place = _builder.PickPlace(random);
                Vector3 lowest = CoatReachTestsBuilder.Floor(place);
                Vector3 within = place - lowest;
                float all = 0;
                float read = 0;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 beside = new Vector3(corner & 1, (corner >> 1) & 1, corner >> 2);
                    Vector3 shares = Vector3.Abs(Vector3.One - beside - within);
                    float share = shares.X * shares.Y * shares.Z;
                    if (_builder.IsWorkedOn(lowest + beside))
                    {
                        all += share;
                        read += _builder.Reach.GetDetour(lowest + beside) == 0 ? share : 0;
                    }
                }

                if (all > 0.5f)
                {
                    (read / all).Should().BeGreaterThan(0.75f, "it is about {0} for a brush at {1} held to {2}", place, _builder.Centre, _builder.Normal);
                    whole += read > all * 0.999f ? 1 : 0;
                    found++;
                }
            }
        }

        found.Should().BeGreaterThan(100);
        whole.Should().BeGreaterThan(found * 199 / 200);
    }

    [Theory]
    [InlineData(2.3f)]
    [InlineData(4)]
    [InlineData(7)]
    public void ItFindsWhatAPlainSearchFinds(float radius)
    {
        // Steep hills with two walls anywhere among them. Where something only just meets a step the two may differ, so the plain search is
        // done twice: with only what surely stands in the way, and with all that may.
        Random random = new Random(7);
        int detours = 0;
        for (int run = 0; run < 6; run++)
        {
            _builder.Corners.Clear();
            _builder.Radius = radius;
            _builder.Centre = new Vector3(random.NextSingle(), random.NextSingle(), 0) * 20;
            _builder.LayGround((x, y) => 3 * MathF.Sin(x * 0.7f) * MathF.Cos(y * 0.6f), 1.7f);
            for (int wall = 0; wall < 2; wall++)
            {
                Vector3 corner = _builder.Centre + (MakePlace(random) * 8);
                _builder.AddQuad(corner, MakePlace(random) * 16, MakePlace(random) * 16);
            }

            _builder.Build();
            Dictionary<Vector3, float> least = _builder.Search(0);
            Dictionary<Vector3, float> most = _builder.Search(0.03f);
            foreach (Vector3 corner in least.Keys)
            {
                float detour = _builder.Reach.GetDetour(corner);
                detour.Should().BeInRange(least[corner], most.GetValueOrDefault(corner, Never), "it is about {0} in run {1}", corner, run);
                detours += detour > 0 && detour < Never ? 1 : 0;
            }
        }

        detours.Should().BeGreaterThan(radius > 4 ? 20 : 0);
    }

    [Fact]
    public void AWideBrushDoesNotGoThroughAWallEither()
    {
        _builder.Radius = 200;
        _builder.AddQuad(new Vector3(-300, -300, 0), new Vector3(600, 0, 0), new Vector3(0, 600, 0));
        _builder.AddQuad(new Vector3(50, -300, -40), new Vector3(0, 600, 0), new Vector3(0, 0, 80));
        _builder.Build();

        Check(new Vector3(-170, 30, 0), 0);
        Check(new Vector3(40, -30, 1), 0);
        Check(new Vector3(65, -30, 1), Never);
        Check(new Vector3(170, 30, 0), Never);
    }

    [Fact]
    public void WhereItCannotSetOutItGetsEverywhere()
    {
        // Half a cell off the floor there is a gap between two plates that holds no corner.
        _builder.AddFloor();
        _builder.AddQuad(new Vector3(-20, -20, 0.4f), new Vector3(40, 0, 0), new Vector3(0, 40, 0));
        _builder.AddQuad(new Vector3(-20, -20, 0.6f), new Vector3(40, 0, 0), new Vector3(0, 40, 0));
        _builder.Build();

        Check(new Vector3(0, 0, 0), 0);
        Check(new Vector3(2, 0, -3), 0);
    }

    [Fact]
    public void ItStartsAnewForEachBrushAndAllocatesNothing()
    {
        _builder.AddFloor();
        _builder.Build();

        Allocations.Least(() => _builder.Build()).Should().Be(0);
        Check(new Vector3(0, 0, -3), Never);
        _builder.Corners.Clear();
        _builder.Build();
        Check(new Vector3(0, 0, -3), 0);
    }

    private static Vector3 MakePlace(Random random)
    {
        return new Vector3(random.NextSingle() - 0.5f, random.NextSingle() - 0.5f, random.NextSingle() - 0.5f);
    }

    private void Check(Vector3 corner, float detour)
    {
        _builder.Reach.GetDetour(corner).Should().Be(detour, "it is about {0} for a brush at {1} held to {2}", corner, _builder.Centre, _builder.Normal);
    }
}
