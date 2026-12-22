using System;

namespace Straylight.Framework.Presentation.Direction.Moods;

/// <summary>A layer laid over the mood: its slot and the generation that slot had, so a handle to a removed layer is stale.</summary>
public readonly struct MoodLayerHandle : IEquatable<MoodLayerHandle>
{
    public static readonly MoodLayerHandle None;

    public readonly int Slot;
    public readonly uint Generation;

    public MoodLayerHandle(int slot, uint generation)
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

    public static bool operator ==(MoodLayerHandle left, MoodLayerHandle right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(MoodLayerHandle left, MoodLayerHandle right)
    {
        return !left.Equals(right);
    }

    public bool Equals(MoodLayerHandle other)
    {
        return Slot == other.Slot && Generation == other.Generation;
    }

    public override bool Equals(object? obj)
    {
        return obj is MoodLayerHandle && Equals((MoodLayerHandle)obj);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(Slot, Generation);
    }
}
