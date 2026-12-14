using System;
using System.Runtime.CompilerServices;

namespace Straylight.Framework.Entities;

/// <summary>
/// An entity: four bytes, an index in the low 24 bits and the index's generation in the high 8, and nothing else. Its data lives in
/// tables that managers own. Generations start at 1, so the zero value is <see cref="None"/>, and a kept entity of a past life of its
/// index no longer matches.
/// </summary>
public readonly struct Entity : IEquatable<Entity>
{
    public const int MaxIndex = (1 << 24) - 1;

    public static readonly Entity None;

    public readonly uint Value;

    public Entity(int index, int generation)
    {
        Value = ((uint)generation << 24) | ((uint)index & MaxIndex);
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

    public static bool operator ==(Entity left, Entity right)
    {
        return left.Value == right.Value;
    }

    public static bool operator !=(Entity left, Entity right)
    {
        return left.Value != right.Value;
    }

    public bool Equals(Entity other)
    {
        return Value == other.Value;
    }

    public override bool Equals(object? obj)
    {
        return obj is Entity other && Value == other.Value;
    }

    public override int GetHashCode()
    {
        return (int)Value;
    }
}
