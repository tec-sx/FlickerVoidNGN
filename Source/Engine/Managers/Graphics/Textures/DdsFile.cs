using System;
using System.Buffers.Binary;

using Straylight.Engine.Managers.Graphics.Devices;

namespace Straylight.Engine.Managers.Graphics.Textures;

/// <summary>
/// Reads the DDS files the content build writes: a DX10 header holding one 2D texture, then every mip level's tightly packed rows,
/// the full size first, which go to the GPU as they are.
/// </summary>
public static class DdsFile
{
    public const int HeaderSize = 4 + 124 + 20;

    public const string Extension = ".dds";

    private const uint Magic = 0x20534444;
    private const uint MainHeaderSize = 124;
    private const uint Dx10FourCc = 0x30315844;
    private const uint FourCcFlag = 0x4;
    private const uint Texture2D = 3;
    private const int PixelFormatOffset = 4 + 72;
    private const int Dx10Offset = 4 + 124;

    /// <summary>The texture a file holds, and where its data starts; false with the reason when it is no DDS file the engine reads.</summary>
    public static bool TryRead(ReadOnlySpan<byte> file, out TextureDescription description, out string? problem)
    {
        description = new TextureDescription();
        if (file.Length < HeaderSize || ReadUInt(file, 0) != Magic || ReadUInt(file, 4) != MainHeaderSize)
        {
            problem = "not a DDS file";
            return false;
        }

        bool hasDx10 = (ReadUInt(file, PixelFormatOffset + 4) & FourCcFlag) != 0 && ReadUInt(file, PixelFormatOffset + 8) == Dx10FourCc;
        if (!hasDx10 || ReadUInt(file, Dx10Offset + 4) != Texture2D || ReadUInt(file, Dx10Offset + 12) != 1)
        {
            problem = "only DDS files with a DX10 header holding one 2D texture are read";
            return false;
        }

        PixelFormat format = (PixelFormat)ReadUInt(file, Dx10Offset);
        if (!IsTextureFormat(format))
        {
            problem = "its format, " + ReadUInt(file, Dx10Offset) + ", is not one the engine draws";
            return false;
        }

        // Every number is checked before anything is made of it: a damaged header must be refused here, not by the GPU's driver.
        uint height = ReadUInt(file, 12);
        uint width = ReadUInt(file, 16);
        uint levels = ReadUInt(file, 28);
        if (width < 1 || width > GraphicsLimits.MaxTextureSize || height < 1 || height > GraphicsLimits.MaxTextureSize)
        {
            problem = "it is " + width + " by " + height + " pixels; a texture is 1 to " + GraphicsLimits.MaxTextureSize + " each way";
            return false;
        }

        if (levels < 1)
        {
            levels = 1;
        }

        int fullChain = TextureDescription.CountMipLevels((int)width, (int)height);
        if (levels > fullChain)
        {
            problem = "it claims " + levels + " mip levels; its size has " + fullChain + " levels at most";
            return false;
        }

        description = new TextureDescription((int)width, (int)height, format, TextureUsage.ShaderRead, (int)levels);
        long size = 0;
        for (int level = 0; level < description.MipLevels; level++)
        {
            int levelWidth = Math.Max(1, description.Width >> level);
            int levelHeight = Math.Max(1, description.Height >> level);
            long rowSize = format.GetRowSize(levelWidth);
            long rowCount = format.GetRowCount(levelHeight);
            size += rowSize * rowCount;
        }

        if (file.Length - HeaderSize < size)
        {
            description = new TextureDescription();
            problem = "it ends before its last mip level";
            return false;
        }

        problem = null;
        return true;
    }

    /// <summary>Writes a file as the content build does: the header, then <paramref name="data"/>, every level packed.</summary>
    public static byte[] Write(in TextureDescription description, ReadOnlySpan<byte> data)
    {
        byte[] file = new byte[HeaderSize + data.Length];
        Span<byte> header = file;
        WriteUInt(header, 0, Magic);
        WriteUInt(header, 4, MainHeaderSize);
        WriteUInt(header, 8, 0x1007 | 0x20000);
        WriteUInt(header, 12, (uint)description.Height);
        WriteUInt(header, 16, (uint)description.Width);
        WriteUInt(header, 28, (uint)description.MipLevels);
        WriteUInt(header, PixelFormatOffset, 32);
        WriteUInt(header, PixelFormatOffset + 4, FourCcFlag);
        WriteUInt(header, PixelFormatOffset + 8, Dx10FourCc);
        WriteUInt(header, 4 + 104, 0x1000);
        WriteUInt(header, Dx10Offset, (uint)description.Format);
        WriteUInt(header, Dx10Offset + 4, Texture2D);
        WriteUInt(header, Dx10Offset + 12, 1);
        Span<byte> body = header.Slice(HeaderSize);
        data.CopyTo(body);
        return file;
    }

    private static bool IsTextureFormat(PixelFormat format)
    {
        switch (format)
        {
            case PixelFormat.Rgba32Float:
            case PixelFormat.Rgba16Float:
            case PixelFormat.Rg11B10Float:
            case PixelFormat.Rgba8UNorm:
            case PixelFormat.Rgba8UNormSrgb:
            case PixelFormat.Rg16Float:
            case PixelFormat.R32Float:
            case PixelFormat.R16Float:
            case PixelFormat.R8UNorm:
            case PixelFormat.Bgra8UNorm:
            case PixelFormat.Bgra8UNormSrgb:
            case PixelFormat.Bc4UNorm:
            case PixelFormat.Bc7UNormSrgb:
                return true;
            default:
                return false;
        }
    }

    private static uint ReadUInt(ReadOnlySpan<byte> bytes, int offset)
    {
        ReadOnlySpan<byte> word = bytes.Slice(offset, 4);
        return BinaryPrimitives.ReadUInt32LittleEndian(word);
    }

    private static void WriteUInt(Span<byte> bytes, int offset, uint value)
    {
        Span<byte> word = bytes.Slice(offset, 4);
        BinaryPrimitives.WriteUInt32LittleEndian(word, value);
    }
}
