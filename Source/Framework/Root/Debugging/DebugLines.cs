using System;
using System.Numerics;

namespace Straylight.Framework.Debugging;

/// <summary>
/// The lines any system draws over the world for one frame, to show what it works with. Only who shows them turns it
/// <see cref="On"/>; a system asks that before it works out what to draw, and what is added while it is off is dropped.
/// </summary>
public sealed class DebugLines
{
    private const int CircleSides = 32;

    private DebugLine[] _lines = new DebugLine[256];
    private int _count;

    public bool On { get; set; }

    /// <summary>The lines added since the frame began.</summary>
    public ReadOnlySpan<DebugLine> Lines
    {
        get
        {
            return new ReadOnlySpan<DebugLine>(_lines, 0, _count);
        }
    }

    public void AddLine(Vector3 from, Vector3 to, uint color)
    {
        if (!On)
        {
            return;
        }

        if (_count == _lines.Length)
        {
            Array.Resize(ref _lines, _count * 2);
        }

        _lines[_count] = new DebugLine(from, to, color);
        _count++;
    }

    /// <summary>A level circle.</summary>
    public void AddCircle(Vector3 centre, float radius, uint color)
    {
        AddArc(centre, radius, 0, MathF.Tau, color);
    }

    /// <summary>A level arc of so many radians about the heading, which is measured from +Z towards +X, as things face.</summary>
    public void AddArc(Vector3 centre, float radius, float heading, float angle, uint color)
    {
        if (!On || radius <= 0)
        {
            return;
        }

        int sides = Math.Max((int)MathF.Ceiling(CircleSides * angle / MathF.Tau), 1);
        Vector3 before = At(centre, radius, heading - (angle / 2));
        for (int i = 1; i <= sides; i++)
        {
            Vector3 next = At(centre, radius, heading - (angle / 2) + (angle * i / sides));
            AddLine(before, next, color);
            before = next;
        }
    }

    public void Clear()
    {
        _count = 0;
    }

    private static Vector3 At(Vector3 centre, float radius, float heading)
    {
        return centre + new Vector3(MathF.Sin(heading) * radius, 0, MathF.Cos(heading) * radius);
    }
}
