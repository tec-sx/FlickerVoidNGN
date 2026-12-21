using System;

using Straylight.Engine.Services.Common;

namespace Straylight.Engine.Managers.Graphics.Materials;

/// <summary>Names a material in the <see cref="MaterialTable"/>: four bytes, a row and its generation. The zero value is none.</summary>
public readonly struct MaterialHandle : IEquatable<MaterialHandle>
{
    public static readonly MaterialHandle None;

    public readonly Handle Value;

    public MaterialHandle(Handle value)
    {
        Value = value;
    }

    public bool IsNone
    {
        get
        {
            return Value.IsNone;
        }
    }

    public static bool operator ==(MaterialHandle left, MaterialHandle right)
    {
        return left.Value == right.Value;
    }

    public static bool operator !=(MaterialHandle left, MaterialHandle right)
    {
        return left.Value != right.Value;
    }

    public bool Equals(MaterialHandle other)
    {
        return Value == other.Value;
    }

    public override bool Equals(object? obj)
    {
        if (obj is MaterialHandle)
        {
            MaterialHandle other = (MaterialHandle)obj;
            return Equals(other);
        }

        return false;
    }

    public override int GetHashCode()
    {
        return Value.GetHashCode();
    }
}
