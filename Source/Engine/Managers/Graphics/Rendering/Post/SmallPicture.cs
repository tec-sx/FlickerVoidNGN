using System;
using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Rendering.Post;

/// <summary>
/// A small picture of what a view drew, such as a save's: rows from the top of red, green and blue bytes, each pixel the mean of
/// sixteen spread over what it stands for, so thin things don't break up.
/// </summary>
public sealed class SmallPicture
{
    private const int Samples = 4;

    public SmallPicture(int width, int height, byte[] pixels)
    {
        Width = width;
        Height = height;
        Pixels = pixels;
    }

    public int Width { get; }

    public int Height { get; }

    public byte[] Pixels { get; }

    /// <summary>Grades the pass's last scene again at the size it had, waits for the GPU and shrinks it.</summary>
    internal static SmallPicture Take(GraphicsDevice device, PostProcessPass post, in TextureDescription drawn, int width, int height)
    {
        using GpuTexture target = device.CreateTexture(in drawn);
        int pitch = drawn.Format.GetCopyRowPitch(drawn.Width);
        BufferDescription description = new BufferDescription((long)pitch * drawn.Height, BufferUsage.CopyDestination, MemoryLocation.Readback);
        using GpuBuffer readback = device.CreateBuffer(in description);
        using CommandList commands = device.CreateCommandList();
        commands.Begin();
        post.DrawAgain(commands, target);
        commands.Barrier(target, ResourceState.CopySource);
        commands.CopyTextureToBuffer(target, readback, 0, 0);
        commands.End();
        device.Submit(commands);
        device.WaitIdle();
        byte[] pixels = Shrink(readback, pitch, in drawn, width, height);
        return new SmallPicture(width, height, pixels);
    }

    private static byte[] Shrink(GpuBuffer readback, int pitch, in TextureDescription drawn, int width, int height)
    {
        int first = 0;
        int step = 1;
        if (drawn.Format == PixelFormat.Bgra8UNorm || drawn.Format == PixelFormat.Bgra8UNormSrgb)
        {
            first = 2;
            step = -1;
        }

        byte[] row = new byte[drawn.Width * 4];
        int[] sums = new int[width * 3];
        byte[] pixels = new byte[width * height * 3];
        for (int y = 0; y < height; y++)
        {
            Array.Clear(sums);
            for (int down = 0; down < Samples; down++)
            {
                int from = Place((y * Samples) + down, height, drawn.Height);
                readback.Read(row, (long)from * pitch);
                for (int across = 0; across < width * Samples; across++)
                {
                    int at = (Place(across, width, drawn.Width) * 4) + first;
                    int sum = across / Samples * 3;
                    sums[sum] += row[at];
                    sums[sum + 1] += row[at + step];
                    sums[sum + 2] += row[at + step + step];
                }
            }

            int start = y * width * 3;
            for (int i = 0; i < sums.Length; i++)
            {
                pixels[start + i] = (byte)((sums[i] + (Samples * Samples / 2)) / (Samples * Samples));
            }
        }

        return pixels;
    }

    // The drawn pixel in the middle of a sample's share of the picture.
    private static int Place(int sample, int size, int drawnSize)
    {
        long middle = ((sample * 2L) + 1) * drawnSize;
        return (int)(middle / (size * Samples * 2L));
    }
}
