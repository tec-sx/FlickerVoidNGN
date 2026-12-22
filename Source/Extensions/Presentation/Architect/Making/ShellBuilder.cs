using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Framework.Presentation.Solids;

namespace Straylight.Extensions.Presentation.Architect.Making;

/// <summary>
/// Gathers closed shells, each a prism, into one solid: a wall made of blocks, a floor. Every shell is closed on its own, so the solid
/// is closed however many it holds. Kept and cleared between parts, so making them allocates only as the lists grow.
/// </summary>
public sealed class ShellBuilder
{
    private readonly List<Vector3> _points = new List<Vector3>();
    private readonly List<int> _corners = new List<int>();
    private readonly List<int> _sizes = new List<int>();
    private int _shells;

    public int ShellCount
    {
        get
        {
            return _shells;
        }
    }

    public void Clear()
    {
        _points.Clear();
        _corners.Clear();
        _sizes.Clear();
        _shells = 0;
    }

    /// <summary>
    /// A prism: the loop of points and the same loop moved by <paramref name="extrude"/>, its faces turned outwards whichever way the
    /// loop runs. A loop of fewer than three points or a move of no length adds nothing.
    /// </summary>
    public void AddPrism(ReadOnlySpan<Vector3> loop, Vector3 extrude)
    {
        int count = loop.Length;
        if (count < 3 || extrude.LengthSquared() < 1e-12f)
        {
            return;
        }

        Vector3 normal = Newell(loop);
        bool forward = Vector3.Dot(normal, extrude) > 0;
        int first = _points.Count;
        for (int i = 0; i < count; i++)
        {
            int at = i;
            if (!forward)
            {
                at = count - 1 - i;
            }

            _points.Add(loop[at]);
        }

        for (int i = 0; i < count; i++)
        {
            Vector3 point = _points[first + i];
            _points.Add(point + extrude);
        }

        // The top runs as the loop, turned so it goes round the move counter-clockwise; the bottom runs back.
        for (int i = 0; i < count; i++)
        {
            _corners.Add(first + count + i);
        }

        _sizes.Add(count);
        for (int i = count - 1; i >= 0; i--)
        {
            _corners.Add(first + i);
        }

        _sizes.Add(count);
        for (int i = 0; i < count; i++)
        {
            int next = i + 1;
            if (next == count)
            {
                next = 0;
            }

            _corners.Add(first + i);
            _corners.Add(first + next);
            _corners.Add(first + count + next);
            _corners.Add(first + count + i);
            _sizes.Add(4);
        }

        _shells++;
    }

    /// <summary>The shells gathered as one solid; null with none, or with what is wrong in <see cref="Problem"/> when they make no solid.</summary>
    public Solid? Build()
    {
        Problem = string.Empty;
        if (_shells == 0)
        {
            return null;
        }

        Vector3[] points = _points.ToArray();
        int[] corners = _corners.ToArray();
        int[] sizes = _sizes.ToArray();
        Solid? solid;
        string problem;
        if (!Solid.TryCreate(points, corners, sizes, out solid, out problem))
        {
            Problem = problem;
            return null;
        }

        return solid;
    }

    /// <summary>Why the last <see cref="Build"/> made no solid of the shells it had; empty when it made one or had none.</summary>
    public string Problem { get; private set; } = string.Empty;

    private static Vector3 Newell(ReadOnlySpan<Vector3> loop)
    {
        Vector3 normal = Vector3.Zero;
        for (int i = 0; i < loop.Length; i++)
        {
            Vector3 current = loop[i];
            Vector3 next = loop[(i + 1) % loop.Length];
            normal.X += (current.Y - next.Y) * (current.Z + next.Z);
            normal.Y += (current.Z - next.Z) * (current.X + next.X);
            normal.Z += (current.X - next.X) * (current.Y + next.Y);
        }

        return normal;
    }
}
