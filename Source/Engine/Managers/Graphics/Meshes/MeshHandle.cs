using System;

using Straylight.Engine.Services.Common;

namespace Straylight.Engine.Managers.Graphics.Meshes;

/// <summary>Names a mesh in the <see cref="MeshTable"/>: four bytes, a row and its generation. The zero value is none.</summary>
public readonly struct MeshHandle : IEquatable<MeshHandle>
{
    public static readonly MeshHandle None;

    public readonly Handle Value;

    public MeshHandle(Handle value)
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

    public static bool operator ==(MeshHandle left, MeshHandle right)
    {
        return left.Value == right.Value;
    }

    public static bool operator !=(MeshHandle left, MeshHandle right)
    {
        return left.Value != right.Value;
    }

    public bool Equals(MeshHandle other)
    {
        return Value == other.Value;
    }

    public override bool Equals(object? obj)
    {
        if (obj is MeshHandle)
        {
            MeshHandle other = (MeshHandle)obj;
            return Equals(other);
        }

        return false;
    }

    public override int GetHashCode()
    {
        return Value.GetHashCode();
    }
}
