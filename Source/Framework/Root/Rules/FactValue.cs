using System;
using System.Text.Json;
using Straylight.Framework.Reading;

namespace Straylight.Framework.Rules;

/// <summary>A fact's value: eight bytes, its kind and four bytes of value (a truth, a whole number, a number or a tag).</summary>
public readonly struct FactValue : IEquatable<FactValue>
{
    public static readonly FactValue None;

    public readonly FactKindType Kind;
    private readonly int _bits;

    private FactValue(FactKindType kind, int bits)
    {
        Kind = kind;
        _bits = bits;
    }

    public bool AsBool
    {
        get
        {
            if (Kind == FactKindType.Number)
            {
                return BitConverter.Int32BitsToSingle(_bits) != 0;
            }

            return _bits != 0;
        }
    }

    /// <summary>The whole number; a number is cut toward zero, a truth is 0 or 1.</summary>
    public int AsInt
    {
        get
        {
            if (Kind == FactKindType.Number)
            {
                return (int)BitConverter.Int32BitsToSingle(_bits);
            }

            return _bits;
        }
    }

    /// <summary>The number; a whole number or a truth as one.</summary>
    public float AsNumber
    {
        get
        {
            if (Kind == FactKindType.Number)
            {
                return BitConverter.Int32BitsToSingle(_bits);
            }

            return _bits;
        }
    }

    public Tag AsTag
    {
        get
        {
            if (Kind == FactKindType.Tag)
            {
                return new Tag(_bits);
            }

            return Tag.None;
        }
    }

    public static FactValue From(bool value)
    {
        int bits = 0;
        if (value)
        {
            bits = 1;
        }

        return new FactValue(FactKindType.Bool, bits);
    }

    public static FactValue From(int value)
    {
        return new FactValue(FactKindType.Int, value);
    }

    /// <summary>The number; one that is not finite is no value.</summary>
    public static FactValue From(float value)
    {
        if (!float.IsFinite(value))
        {
            return None;
        }

        return new FactValue(FactKindType.Number, BitConverter.SingleToInt32Bits(value));
    }

    public static FactValue From(Tag value)
    {
        return new FactValue(FactKindType.Tag, value.Index);
    }

    /// <summary>A value as files write it: true or false, a number (whole numbers stay whole), or a tag's name.</summary>
    public static FactValue Read(JsonElement data, TagRegistry tags)
    {
        switch (data.ValueKind)
        {
            case JsonValueKind.True:
                return From(true);
            case JsonValueKind.False:
                return From(false);
            case JsonValueKind.Number:
                int whole;
                if (data.TryGetInt32(out whole))
                {
                    return From(whole);
                }

                return From(data.GetSingle());
            case JsonValueKind.String:
                string name = data.GetString()!;
                return From(tags.Get(name));
            default:
                return None;
        }
    }

    /// <summary>The value of a rule's field, the fallback when left out; what is no value is told.</summary>
    public static FactValue Read(FieldReader fields, ReadOnlySpan<byte> name, TagRegistry tags, FactValue fallback)
    {
        fields.Offer(name, true);
        JsonElement data;
        if (!fields.TryGet(name, out data))
        {
            return fallback;
        }

        FactValue value = Read(data, tags);
        if (value.Kind == FactKindType.None)
        {
            fields.Tell(name, "is no truth, number or tag.");
            return fallback;
        }

        return value;
    }

    public static bool operator ==(FactValue left, FactValue right)
    {
        return left.Kind == right.Kind && left._bits == right._bits;
    }

    public static bool operator !=(FactValue left, FactValue right)
    {
        return left.Kind != right.Kind || left._bits != right._bits;
    }

    public bool Equals(FactValue other)
    {
        return Kind == other.Kind && _bits == other._bits;
    }

    public override bool Equals(object? obj)
    {
        return obj is FactValue && Equals((FactValue)obj);
    }

    public override int GetHashCode()
    {
        return _bits * 8 + (int)Kind;
    }
}
