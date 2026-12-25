using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Editor.Core.Paint;

namespace Straylight.Editor.Core.Tests.Paint;

public sealed class BrushRingTests
{
    private readonly BrushRing _ring = new BrushRing();

    [Fact]
    public void OnAWallItIsAWholeCircle()
    {
        _ring.Begin(new Vector3(0.2f, 0.1f, 0), Vector3.UnitZ, 0.5f, 0.3f);

        AddQuad(new Vector3(-1, -1, 0), new Vector3(2, 0, 0), new Vector3(0, 2, 0), Vector3.UnitZ);

        Measure().Should().BeApproximately(MathF.Tau * 0.5f, 0.02f);
        foreach (Vector3 place in _ring.Lines)
        {
            place.Z.Should().BeApproximately(0, 1e-5f);
            Vector2.Distance(new Vector2(place.X, place.Y), new Vector2(0.2f, 0.1f)).Should().BeApproximately(0.5f, 1e-4f);
        }
    }

    [Fact]
    public void ItEndsWhereTheWallDoes()
    {
        // The brush is held to the wall's upper edge.
        _ring.Begin(new Vector3(0, 1, 0), Vector3.UnitZ, 0.5f, 0.3f);

        AddQuad(new Vector3(-1, -1, 0), new Vector3(2, 0, 0), new Vector3(0, 2, 0), Vector3.UnitZ);

        Measure().Should().BeApproximately(MathF.PI * 0.5f, 0.02f);
        foreach (Vector3 place in _ring.Lines)
        {
            place.Y.Should().BeLessThanOrEqualTo(1 + 1e-4f);
        }
    }

    [Fact]
    public void ItRunsOnRoundACorner()
    {
        // The wall ends at x = 0, where another goes back from it.
        _ring.Begin(new Vector3(-0.2f, 0, 0), Vector3.UnitZ, 0.5f, 0.5f);

        AddQuad(new Vector3(-2, -1, 0), new Vector3(2, 0, 0), new Vector3(0, 2, 0), Vector3.UnitZ);
        int onWall = _ring.Lines.Count;
        AddQuad(new Vector3(0, -1, 0), new Vector3(0, 0, -2), new Vector3(0, 2, 0), Vector3.UnitX);

        _ring.Lines.Count.Should().BeGreaterThan(onWall);
        foreach (Vector3 place in _ring.Lines)
        {
            Vector3.Distance(place, new Vector3(-0.2f, 0, 0)).Should().BeApproximately(0.5f, 1e-4f, "it reaches as deep as wide here");
        }

        // Each end of the line on the one goes on in the line on the other.
        float height = MathF.Sqrt(0.25f - 0.04f);
        CountEndsAt(new Vector3(0, height, 0)).Should().Be(2);
        CountEndsAt(new Vector3(0, -height, 0)).Should().Be(2);
    }

    [Fact]
    public void NothingIsDrawnOnWhatLiesWhollyInsideOrOutsideOrFacesAway()
    {
        _ring.Begin(Vector3.Zero, Vector3.UnitZ, 0.5f, 0.3f);

        AddQuad(new Vector3(-0.1f, -0.1f, 0), new Vector3(0.2f, 0, 0), new Vector3(0, 0.2f, 0), Vector3.UnitZ);
        AddQuad(new Vector3(-1, -1, 0.4f), new Vector3(2, 0, 0), new Vector3(0, 2, 0), Vector3.UnitZ);
        AddQuad(new Vector3(3, -1, 0), new Vector3(2, 0, 0), new Vector3(0, 2, 0), Vector3.UnitZ);
        AddQuad(new Vector3(-1, -1, 0), new Vector3(2, 0, 0), new Vector3(0, 2, 0), -Vector3.UnitZ);

        _ring.Lines.Should().BeEmpty();
    }

    [Fact]
    public void ItBeginsAnewForEachBrush()
    {
        _ring.Begin(Vector3.Zero, Vector3.UnitY, 0.5f, 0.3f);
        AddQuad(new Vector3(-1, 0, -1), new Vector3(2, 0, 0), new Vector3(0, 0, 2), Vector3.UnitY);
        int before = _ring.Lines.Count;

        _ring.Begin(Vector3.Zero, Vector3.UnitY, 0.25f, 0.3f);
        AddQuad(new Vector3(-1, 0, -1), new Vector3(2, 0, 0), new Vector3(0, 0, 2), Vector3.UnitY);

        before.Should().BeGreaterThan(64);
        Measure().Should().BeApproximately(MathF.Tau * 0.25f, 0.02f);
    }

    private void AddQuad(Vector3 corner, Vector3 across, Vector3 up, Vector3 facing)
    {
        _ring.Add(corner, corner + across, corner + across + up, facing);
        _ring.Add(corner, corner + across + up, corner + up, facing);
    }

    private float Measure()
    {
        float length = 0;
        IReadOnlyList<Vector3> lines = _ring.Lines;
        for (int line = 0; line < lines.Count; line += 2)
        {
            length += Vector3.Distance(lines[line], lines[line + 1]);
        }

        return length;
    }

    // How many lines end there that no other of the same surface goes on from.
    private int CountEndsAt(Vector3 place)
    {
        int count = 0;
        foreach (Vector3 end in _ring.Lines)
        {
            if (Vector3.Distance(end, place) < 1e-3f)
            {
                count++;
            }
        }

        return count;
    }
}
