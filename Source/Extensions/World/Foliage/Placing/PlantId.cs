using System;

namespace Straylight.Extensions.Foliage.Placing;

/// <summary>A plant's name: where it stands, to the millimetre, so it keeps it through every edit elsewhere and in every save.</summary>
public readonly struct PlantId : IEquatable<PlantId>
{
    public readonly ulong Value;

    public PlantId(ulong value)
    {
        Value = value;
    }

    public bool IsNone
    {
        get
        {
            return Value == 0;
        }
    }

    public static bool operator ==(PlantId left, PlantId right)
    {
        return left.Value == right.Value;
    }

    public static bool operator !=(PlantId left, PlantId right)
    {
        return left.Value != right.Value;
    }

    public static PlantId At(float x, float z)
    {
        // Half the range is added, so no place is 0 but one two thousand kilometres away.
        uint across = (uint)((long)MathF.Round(x * 1000) + int.MaxValue);
        uint down = (uint)((long)MathF.Round(z * 1000) + int.MaxValue);
        return new PlantId((ulong)across << 32 | down);
    }

    public bool Equals(PlantId other)
    {
        return Value == other.Value;
    }

    public override bool Equals(object? obj)
    {
        if (obj is PlantId)
        {
            PlantId other = (PlantId)obj;
            return Equals(other);
        }

        return false;
    }

    public override int GetHashCode()
    {
        return Value.GetHashCode();
    }
}
