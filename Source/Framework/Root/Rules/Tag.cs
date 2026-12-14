using System;

namespace Straylight.Framework.Rules;

/// <summary>
/// A tag: four bytes, its number in the <see cref="TagRegistry"/>, zero for none. A tag has a place in a tree written with dots
/// ("Kind.Resident" is under "Kind"); names are for files and tools only, never compared while the game runs.
/// </summary>
public readonly struct Tag : IEquatable<Tag>
{
    public static readonly Tag None;

    public readonly int Index;

    public Tag(int index)
    {
        Index = index;
    }

    public bool IsNone
    {
        get
        {
            return Index == 0;
        }
    }

    public static bool operator ==(Tag left, Tag right)
    {
        return left.Index == right.Index;
    }

    public static bool operator !=(Tag left, Tag right)
    {
        return left.Index != right.Index;
    }

    public bool Equals(Tag other)
    {
        return Index == other.Index;
    }

    public override bool Equals(object? obj)
    {
        return obj is Tag other && Index == other.Index;
    }

    public override int GetHashCode()
    {
        return Index;
    }
}
