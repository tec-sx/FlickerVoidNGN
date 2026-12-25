using System;
using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Behaviour;

/// <summary>
/// One of an agent's values, under a key its tree declares: sixteen bytes, its kind and twelve bytes of value (a number, a tag, an
/// entity or a point). Tasks read and write them; a tree's target key names whom its conditions are about.
/// </summary>
public readonly struct BehaviourValue : IEquatable<BehaviourValue>
{
    public static readonly BehaviourValue None;

    public readonly BehaviourValueKindType Kind;
    private readonly int _x;
    private readonly int _y;
    private readonly int _z;

    private BehaviourValue(BehaviourValueKindType kind, int x, int y, int z)
    {
        Kind = kind;
        _x = x;
        _y = y;
        _z = z;
    }

    /// <summary>0 unless the value is a number.</summary>
    public float AsNumber
    {
        get
        {
            if (Kind != BehaviourValueKindType.Number)
            {
                return 0;
            }

            return BitConverter.Int32BitsToSingle(_x);
        }
    }

    public Tag AsTag
    {
        get
        {
            if (Kind != BehaviourValueKindType.Tag)
            {
                return Tag.None;
            }

            return new Tag(_x);
        }
    }

    public Entity AsEntity
    {
        get
        {
            if (Kind != BehaviourValueKindType.Entity)
            {
                return Entity.None;
            }

            uint value = (uint)_x;
            return new Entity((int)(value & Entity.MaxIndex), (int)(value >> 24));
        }
    }

    public Vector3 AsPoint
    {
        get
        {
            if (Kind != BehaviourValueKindType.Point)
            {
                return Vector3.Zero;
            }

            return new Vector3(BitConverter.Int32BitsToSingle(_x), BitConverter.Int32BitsToSingle(_y), BitConverter.Int32BitsToSingle(_z));
        }
    }

    public static BehaviourValue From(float number)
    {
        return new BehaviourValue(BehaviourValueKindType.Number, BitConverter.SingleToInt32Bits(number), 0, 0);
    }

    public static BehaviourValue From(Tag tag)
    {
        return new BehaviourValue(BehaviourValueKindType.Tag, tag.Index, 0, 0);
    }

    public static BehaviourValue From(Entity entity)
    {
        return new BehaviourValue(BehaviourValueKindType.Entity, (int)entity.Value, 0, 0);
    }

    public static BehaviourValue From(Vector3 point)
    {
        int x = BitConverter.SingleToInt32Bits(point.X);
        int y = BitConverter.SingleToInt32Bits(point.Y);
        int z = BitConverter.SingleToInt32Bits(point.Z);
        return new BehaviourValue(BehaviourValueKindType.Point, x, y, z);
    }

    public static bool operator ==(BehaviourValue left, BehaviourValue right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(BehaviourValue left, BehaviourValue right)
    {
        return !left.Equals(right);
    }

    public bool Equals(BehaviourValue other)
    {
        return Kind == other.Kind && _x == other._x && _y == other._y && _z == other._z;
    }

    public override bool Equals(object? obj)
    {
        return obj is BehaviourValue && Equals((BehaviourValue)obj);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(Kind, _x, _y, _z);
    }
}
