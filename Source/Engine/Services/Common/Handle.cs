using System;
using System.Runtime.CompilerServices;

namespace Straylight.Engine.Services.Common;

/// <summary>
/// A safe reference in four bytes: a row number in its low 24 bits and the row's generation in the high 8. It stops matching once its
/// row is removed, as the row's generation moves on. Generations start at 1, so the zero value is <see cref="None"/>.
/// </summary>
public readonly struct Handle : IEquatable<Handle>
{
    public const int MaxIndex = (1 << 24) - 1;

    /// <summary>
    /// How many other rows a table frees before a freed row's number is given out again. A stale handle could match again only once its
    /// row was given out 255 more times, so this puts at least 255 times this many frees between them.
    /// </summary>
    public const int ReuseAfter = 1024;

    public static readonly Handle None;

    public readonly uint Value;

    public Handle(int index, int generation)
    {
        Value = ((uint)generation << 24) | ((uint)index & MaxIndex);
    }

    private Handle(uint value)
    {
        Value = value;
    }

    public int Index
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            return (int)(Value & MaxIndex);
        }
    }

    public int Generation
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            return (int)(Value >> 24);
        }
    }

    public bool IsNone
    {
        get
        {
            return Value == 0;
        }
    }

    /// <summary>A handle from its four bytes, such as one a file or the GPU held.</summary>
    public static Handle FromValue(uint value)
    {
        return new Handle(value);
    }

    public static bool operator ==(Handle left, Handle right)
    {
        return left.Value == right.Value;
    }

    public static bool operator !=(Handle left, Handle right)
    {
        return left.Value != right.Value;
    }

    public bool Equals(Handle other)
    {
        return Value == other.Value;
    }

    public override bool Equals(object? obj)
    {
        if (obj is Handle)
        {
            Handle other = (Handle)obj;
            return Value == other.Value;
        }

        return false;
    }

    public override int GetHashCode()
    {
        return (int)Value;
    }
}
