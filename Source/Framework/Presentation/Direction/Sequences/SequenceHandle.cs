using System;

namespace Straylight.Framework.Presentation.Direction.Sequences;

/// <summary>A play of a sequence: its slot and the generation that slot had, so a handle to a play that ended is stale.</summary>
public readonly struct SequenceHandle : IEquatable<SequenceHandle>
{
    public static readonly SequenceHandle None;

    public readonly int Slot;
    public readonly uint Generation;

    public SequenceHandle(int slot, uint generation)
    {
        Slot = slot;
        Generation = generation;
    }

    public bool IsNone
    {
        get
        {
            return Generation == 0;
        }
    }

    public static bool operator ==(SequenceHandle left, SequenceHandle right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(SequenceHandle left, SequenceHandle right)
    {
        return !left.Equals(right);
    }

    public bool Equals(SequenceHandle other)
    {
        return Slot == other.Slot && Generation == other.Generation;
    }

    public override bool Equals(object? obj)
    {
        return obj is SequenceHandle && Equals((SequenceHandle)obj);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(Slot, Generation);
    }
}
