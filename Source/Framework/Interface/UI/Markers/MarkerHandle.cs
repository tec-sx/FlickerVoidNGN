using System;

namespace Straylight.Framework.Interface.UI.Markers;

/// <summary>A marker as <see cref="WorldMarkers"/> gave it out: its room and the room's use, so a handle of a removed marker stays gone.</summary>
public readonly struct MarkerHandle : IEquatable<MarkerHandle>
{
    public static readonly MarkerHandle None;

    public readonly int Index;
    public readonly int Generation;

    internal MarkerHandle(int index, int generation)
    {
        Index = index;
        Generation = generation;
    }

    /// <summary>Whether it names no marker: a room's first use is 1.</summary>
    public bool IsNone
    {
        get
        {
            return Generation == 0;
        }
    }

    public bool Equals(MarkerHandle other)
    {
        return Index == other.Index && Generation == other.Generation;
    }

    public override bool Equals(object? obj)
    {
        return obj is MarkerHandle && Equals((MarkerHandle)obj);
    }

    public override int GetHashCode()
    {
        return (Index * 397) ^ Generation;
    }

    public static bool operator ==(MarkerHandle left, MarkerHandle right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(MarkerHandle left, MarkerHandle right)
    {
        return !left.Equals(right);
    }
}
