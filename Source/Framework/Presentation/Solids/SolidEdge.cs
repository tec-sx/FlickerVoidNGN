using System;

namespace Straylight.Framework.Presentation.Solids;

/// <summary>An edge of a solid by its two points' numbers, the smaller first, so it is the same edge whichever way it is named.</summary>
public readonly struct SolidEdge : IEquatable<SolidEdge>
{
    public readonly int A;
    public readonly int B;

    public SolidEdge(int a, int b)
    {
        A = a;
        B = b;
    }

    public static SolidEdge Of(int first, int second)
    {
        if (first < second)
        {
            return new SolidEdge(first, second);
        }

        return new SolidEdge(second, first);
    }

    /// <summary>The edge as one number, for sets and maps: its first point in the high half.</summary>
    public long Key
    {
        get
        {
            return KeyOf(A, B);
        }
    }

    /// <summary>The way from one point to another as one number; the way back is another.</summary>
    public static long KeyOf(int from, int to)
    {
        return ((long)from << 32) | (uint)to;
    }

    /// <summary>The point at the other end from the one given.</summary>
    public int GetOther(int point)
    {
        if (point == A)
        {
            return B;
        }

        return A;
    }

    public bool Equals(SolidEdge other)
    {
        return A == other.A && B == other.B;
    }

    public override bool Equals(object? obj)
    {
        if (obj is SolidEdge)
        {
            SolidEdge other = (SolidEdge)obj;
            return Equals(other);
        }

        return false;
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(A, B);
    }

    public static bool operator ==(SolidEdge left, SolidEdge right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(SolidEdge left, SolidEdge right)
    {
        return !left.Equals(right);
    }

    public override string ToString()
    {
        return A + "-" + B;
    }
}
