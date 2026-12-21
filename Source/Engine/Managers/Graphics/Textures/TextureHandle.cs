using System;

using Straylight.Engine.Services.Common;

namespace Straylight.Engine.Managers.Graphics.Textures;

/// <summary>Names a texture in the <see cref="TextureTable"/>: four bytes, a row and its generation. The zero value is none.</summary>
public readonly struct TextureHandle : IEquatable<TextureHandle>
{
    public static readonly TextureHandle None;

    public readonly Handle Value;

    public TextureHandle(Handle value)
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

    public static bool operator ==(TextureHandle left, TextureHandle right)
    {
        return left.Value == right.Value;
    }

    public static bool operator !=(TextureHandle left, TextureHandle right)
    {
        return left.Value != right.Value;
    }

    public bool Equals(TextureHandle other)
    {
        return Value == other.Value;
    }

    public override bool Equals(object? obj)
    {
        if (obj is TextureHandle)
        {
            TextureHandle other = (TextureHandle)obj;
            return Equals(other);
        }

        return false;
    }

    public override int GetHashCode()
    {
        return Value.GetHashCode();
    }
}
