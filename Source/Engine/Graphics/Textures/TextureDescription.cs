using System;

namespace Straylight.Engine.Graphics.Textures;

/// <summary>Size, format and use of a 2D texture.</summary>
public struct TextureDescription
{
    public int Width;
    public int Height;
    public PixelFormat Format;
    public TextureUsage Usage;

    /// <summary>Levels in the mip chain, the full size first; <see cref="CountMipLevels"/> gives a full chain.</summary>
    public int MipLevels;

    /// <summary>Shown in debuggers and validation messages.</summary>
    public string? Name;

    /// <summary>The samples a pixel: 4 for a multisampled target (<see cref="Devices.GraphicsFeatures.FourSamples"/>), else one.</summary>
    public int Samples;

    public TextureDescription(int width, int height, PixelFormat format, TextureUsage usage, int mipLevels = 1)
    {
        Width = width;
        Height = height;
        Format = format;
        Usage = usage;
        MipLevels = mipLevels;
    }

    /// <summary>The levels of a full mip chain, halving down to 1x1.</summary>
    public static int CountMipLevels(int width, int height)
    {
        int largest = Math.Max(width, height);
        return (int)Math.Log2(largest) + 1;
    }

    /// <summary>Bytes in one mip level's tightly packed rows.</summary>
    public readonly int GetLevelSize(int mipLevel)
    {
        int width = Math.Max(1, Width >> mipLevel);
        int height = Math.Max(1, Height >> mipLevel);
        int rowSize = Format.GetRowSize(width);
        int rowCount = Format.GetRowCount(height);
        return rowSize * rowCount;
    }

    /// <summary>Bytes in every mip level's tightly packed rows, the full size first.</summary>
    public readonly int GetDataSize()
    {
        int size = 0;
        for (int level = 0; level < MipLevels; level++)
        {
            size += GetLevelSize(level);
        }

        return size;
    }

    /// <summary>This description sized to one mip level, with only that level.</summary>
    public readonly TextureDescription GetMipDescription(int mipLevel)
    {
        TextureDescription level = this;
        level.Width = Math.Max(1, Width >> mipLevel);
        level.Height = Math.Max(1, Height >> mipLevel);
        level.MipLevels = 1;
        return level;
    }
}
