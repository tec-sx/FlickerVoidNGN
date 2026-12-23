using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Textures;

namespace Straylight.Samples.Showcase;

/// <summary>A drawn picture as a PNG file.</summary>
public static class PictureFile
{
    private const int TexelBytes = 4;
    private const int PixelBytes = 3;
    private const uint Polynomial = 0xEDB88320;

    private static readonly byte[] Signature = new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 };

    public static void Write(GraphicsDevice device, GpuTexture picture, string path)
    {
        byte[] rows = Read(device, picture);
        byte[] head = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(head, picture.Description.Width);
        BinaryPrimitives.WriteInt32BigEndian(head.AsSpan(4), picture.Description.Height);
        head[8] = 8;
        head[9] = 2;
        MemoryStream packed = new MemoryStream();
        using (ZLibStream zlib = new ZLibStream(packed, CompressionLevel.Optimal, true))
        {
            zlib.Write(rows);
        }

        using FileStream file = File.Create(path);
        file.Write(Signature);
        WriteChunk(file, "IHDR"u8, head);
        WriteChunk(file, "IDAT"u8, packed.ToArray());
        WriteChunk(file, "IEND"u8, ReadOnlySpan<byte>.Empty);
    }

    // The rows as a PNG has them: a byte that says "unfiltered", then red, green and blue a pixel.
    private static byte[] Read(GraphicsDevice device, GpuTexture picture)
    {
        TextureDescription description = picture.Description;
        int pitch = description.Format.GetCopyRowPitch(description.Width);
        BufferDescription buffer = new BufferDescription((long)pitch * description.Height, BufferUsage.CopyDestination, MemoryLocation.Readback);
        using GpuBuffer back = device.CreateBuffer(in buffer);
        using CommandList commands = device.CreateCommandList();
        commands.Begin();
        commands.Barrier(picture, ResourceState.CopySource);
        commands.CopyTextureToBuffer(picture, back, 0, 0);
        commands.End();
        device.Submit(commands);
        device.WaitIdle();

        bool blueFirst = description.Format == PixelFormat.Bgra8UNorm || description.Format == PixelFormat.Bgra8UNormSrgb;
        int red = 0;
        int blue = 2;
        if (blueFirst)
        {
            red = 2;
            blue = 0;
        }

        byte[] texels = new byte[description.Width * TexelBytes];
        byte[] rows = new byte[((description.Width * PixelBytes) + 1) * description.Height];
        int at = 0;
        for (int y = 0; y < description.Height; y++)
        {
            Span<byte> row = texels;
            back.Read(row, (long)y * pitch);
            at++;
            for (int x = 0; x < texels.Length; x += TexelBytes)
            {
                rows[at] = texels[x + red];
                rows[at + 1] = texels[x + 1];
                rows[at + 2] = texels[x + blue];
                at += PixelBytes;
            }
        }

        return rows;
    }

    private static void WriteChunk(FileStream file, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
        file.Write(number);
        file.Write(type);
        file.Write(data);
        uint check = AddCheck(uint.MaxValue, type);
        check = AddCheck(check, data);
        BinaryPrimitives.WriteUInt32BigEndian(number, ~check);
        file.Write(number);
    }

    private static uint AddCheck(uint check, ReadOnlySpan<byte> data)
    {
        for (int i = 0; i < data.Length; i++)
        {
            check ^= data[i];
            for (int bit = 0; bit < 8; bit++)
            {
                uint odd = check & 1;
                check >>= 1;
                if (odd != 0)
                {
                    check ^= Polynomial;
                }
            }
        }

        return check;
    }
}
