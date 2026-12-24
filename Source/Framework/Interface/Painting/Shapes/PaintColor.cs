using System;
using System.Numerics;

namespace Straylight.Framework.Painting.Shapes;

/// <summary>A colour as screens show it, red, green, blue and how solid it is, a byte each, red in the lowest.</summary>
public readonly struct PaintColor : IEquatable<PaintColor>
{
    public static readonly PaintColor White = new PaintColor(0xFFFFFFFF);
    public static readonly PaintColor Black = new PaintColor(0xFF000000);
    public static readonly PaintColor Clear = new PaintColor(0);

    public readonly uint Packed;

    public PaintColor(uint packed)
    {
        Packed = packed;
    }

    public PaintColor(byte red, byte green, byte blue, byte alpha)
    {
        Packed = red | ((uint)green << 8) | ((uint)blue << 16) | ((uint)alpha << 24);
    }

    public byte Red
    {
        get
        {
            return (byte)Packed;
        }
    }

    public byte Green
    {
        get
        {
            return (byte)(Packed >> 8);
        }
    }

    public byte Blue
    {
        get
        {
            return (byte)(Packed >> 16);
        }
    }

    public byte Alpha
    {
        get
        {
            return (byte)(Packed >> 24);
        }
    }

    public static bool operator ==(PaintColor left, PaintColor right)
    {
        return left.Packed == right.Packed;
    }

    public static bool operator !=(PaintColor left, PaintColor right)
    {
        return left.Packed != right.Packed;
    }

    /// <summary>The colour with its solidity times a factor of 0 to 1.</summary>
    public PaintColor Fade(float factor)
    {
        float alpha = MathF.Round(Alpha * Math.Clamp(factor, 0, 1));
        return new PaintColor((Packed & 0x00FFFFFF) | ((uint)alpha << 24));
    }

    /// <summary>The colour between two, each part on its own; one that is clear lends the other none of its hue.</summary>
    public static PaintColor Mix(PaintColor from, PaintColor to, float amount)
    {
        Vector4 left = from.ToVector();
        Vector4 right = to.ToVector();
        if (from.Alpha == 0)
        {
            left = new Vector4(right.X, right.Y, right.Z, 0);
        }
        else if (to.Alpha == 0)
        {
            right = new Vector4(left.X, left.Y, left.Z, 0);
        }

        Vector4 mixed = Vector4.Lerp(left, right, amount) + new Vector4(0.5f);
        return new PaintColor((byte)mixed.X, (byte)mixed.Y, (byte)mixed.Z, (byte)mixed.W);
    }

    /// <summary>The parts from 0 to 255.</summary>
    public Vector4 ToVector()
    {
        return new Vector4(Red, Green, Blue, Alpha);
    }

    public bool Equals(PaintColor other)
    {
        return Packed == other.Packed;
    }

    public override bool Equals(object? other)
    {
        if (other is PaintColor)
        {
            return Equals((PaintColor)other);
        }

        return false;
    }

    public override int GetHashCode()
    {
        return (int)Packed;
    }
}
