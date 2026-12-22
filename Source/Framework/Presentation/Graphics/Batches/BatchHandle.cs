using System;

namespace Straylight.Framework.Presentation.Graphics.Batches;

/// <summary>An instance batch: its slot in the low 20 bits and the slot's generation in the high 12; zero for none.</summary>
public readonly struct BatchHandle : IEquatable<BatchHandle>
{
    public const int MostSlot = (1 << SlotBits) - 1;
    public const int MostGeneration = (1 << (32 - SlotBits)) - 1;

    private const int SlotBits = 20;

    public static readonly BatchHandle None;

    public readonly uint Value;

    public BatchHandle(int slot, int generation)
    {
        Value = (uint)slot | ((uint)generation << SlotBits);
    }

    public int Slot
    {
        get
        {
            return (int)(Value & MostSlot);
        }
    }

    public int Generation
    {
        get
        {
            return (int)(Value >> SlotBits);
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
        return obj is BatchHandle && Equals((BatchHandle)obj);
    }

    public override int GetHashCode()
    {
        return (int)Value;
    }
}
