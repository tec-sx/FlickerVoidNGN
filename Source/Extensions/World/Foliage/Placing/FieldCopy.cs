using System;
using System.Runtime.InteropServices;

namespace Straylight.Extensions.Foliage.Placing;

/// <summary>A painted plant as a <see cref="FoliageField"/> and its file keep it, in twelve bytes: its place in its cell, its height, its turn and size, and which plant of the palette it is.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct FieldCopy
{
    private const float PlacesAMetre = 65536 / FoliageCell.Size;
    private const byte VariantMask = 3;
    private const byte OnBody = 4;
    private const byte ByHand = 8;

    /// <summary>The place in its cell, less than a millimetre from one to the next.</summary>
    public ushort X;
    public ushort Z;

    /// <summary>Its height in the world, where it stands on something other than the terrain.</summary>
    public float Height;

    /// <summary>Its turn, 256 to the circle, and its scale, from 0.25 at 0 to 4 at 255, each step 1 percent.</summary>
    public byte Turn;
    public byte Scale;

    /// <summary>The plant's number in the field's palette.</summary>
    public byte Entry;
    private byte _flags;

    /// <summary>Which of the plant's individuals it is.</summary>
    public readonly int Variant
    {
        get
        {
            return _flags & VariantMask;
        }
    }

    /// <summary>It stands on a rock or a roof at its own height, not on the terrain wherever that lies.</summary>
    public readonly bool IsOnBody
    {
        get
        {
            return (_flags & OnBody) != 0;
        }
    }

    /// <summary>It was set there by hand, so nothing round it keeps it away.</summary>
    public readonly bool IsByHand
    {
        get
        {
            return (_flags & ByHand) != 0;
        }
    }

    /// <summary>The place as one number, by which a cell's copies are ordered and no two are alike.</summary>
    internal readonly uint Place
    {
        get
        {
            return (uint)X << 16 | Z;
        }
    }

    public readonly float GetX(int column)
    {
        return column * FoliageCell.Size + X / PlacesAMetre;
    }

    public readonly float GetZ(int row)
    {
        return row * FoliageCell.Size + Z / PlacesAMetre;
    }

    public readonly float GetTurn()
    {
        return Turn * (MathF.Tau / 256);
    }

    public readonly float GetScale()
    {
        return 0.25f * MathF.Pow(16, Scale / 255f);
    }

    /// <summary>A copy in the cell its place is in.</summary>
    public static FieldCopy Make(float x, float height, float z, float turn, float scale, int entry, int variant, bool onBody, bool byHand)
    {
        FieldCopy copy = new FieldCopy();
        copy.X = ToPlace(x);
        copy.Z = ToPlace(z);
        copy.Height = height;
        copy.Turn = (byte)((int)MathF.Round(turn * (256 / MathF.Tau)) & 255);
        float size = MathF.Log(Math.Clamp(scale, 0.25f, 4) * 4, 16);
        copy.Scale = (byte)MathF.Round(size * 255);
        copy.Entry = (byte)entry;
        copy._flags = (byte)(variant & VariantMask);
        if (onBody)
        {
            copy._flags |= OnBody;
        }

        if (byHand)
        {
            copy._flags |= ByHand;
        }

        return copy;
    }

    internal static ushort ToPlace(float along)
    {
        float inside = along - MathF.Floor(along / FoliageCell.Size) * FoliageCell.Size;
        return (ushort)Math.Clamp((int)(inside * PlacesAMetre), 0, 65535);
    }
}
