using System;

namespace Straylight.Framework.Presentation.Graphics;

/// <summary>An instance batch: its slot in the low 24 bits and the slot's generation in the high 8; zero for none.</summary>
public readonly struct BatchHandle : IEquatable<BatchHandle>
{
    public static readonly BatchHandle None;

    public readonly uint Value;

    public BatchHandle(int slot, int generation)
    {
        Value = (uint)slot | ((uint)generation << 24);
    }

    public int Slot
    {
        get
        {
            return (int)(Value & 0xFFFFFF);
        }
    }

    public int Generation
    {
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

    public static bool operator ==(BatchHandle left, BatchHandle right)
    {
        return left.Value == right.Value;
    }

    public static bool operator !=(BatchHandle left, BatchHandle right)
    {
        return left.Value != right.Value;
    }

    public bool Equals(BatchHandle other)
    {
        return Value == other.Value;
    }

    public override bool Equals(object? obj)
    {
        return obj is BatchHandle other && Value == other.Value;
    }

    public override int GetHashCode()
    {
        return (int)Value;
    }
}
