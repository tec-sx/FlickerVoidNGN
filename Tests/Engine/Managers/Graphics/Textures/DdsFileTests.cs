using System;
using System.Buffers.Binary;
using System.Diagnostics;

using AwesomeAssertions;

using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Tests.Textures;

public sealed class DdsFileTests
{
    private const int HeightAt = 12;
    private const int WidthAt = 16;
    private const int LevelsAt = 28;

    [Fact]
    public void ReadsBackWhatItWrote()
    {
        byte[] file = MakeFile(8, 4, 4);

        TextureDescription description;
        string? problem;
        bool read = DdsFile.TryRead(file, out description, out problem);

        read.Should().BeTrue();
        problem.Should().BeNull();
        description.Width.Should().Be(8);
        description.Height.Should().Be(4);
        description.MipLevels.Should().Be(4);
    }

    [Theory]
    [InlineData(WidthAt, 0u)]
    [InlineData(HeightAt, 0u)]
    [InlineData(WidthAt, 65536u)]
    [InlineData(HeightAt, 65536u)]
    [InlineData(WidthAt, 0xFFFFFFC0u)]
    [InlineData(HeightAt, 0x80000000u)]
    public void RefusesASizeNoGpuDraws(int at, uint value)
    {
        byte[] file = MakeFile(8, 4, 1);
        Patch(file, at, value);

        TextureDescription description;
        string? problem;
        bool read = DdsFile.TryRead(file, out description, out problem);

        read.Should().BeFalse();
        problem.Should().Contain("1 to " + GraphicsLimits.MaxTextureSize);
    }

    [Fact]
    public void RefusesASizeWhoseBytesOverflow()
    {
        byte[] file = MakeFile(8, 4, 1);
        Patch(file, WidthAt, 65536u);
        Patch(file, HeightAt, 65536u);

        TextureDescription description;
        string? problem;
        bool read = DdsFile.TryRead(file, out description, out problem);

        read.Should().BeFalse("65,536 by 65,536 pixels of four bytes count to 0 in 32 bits");
    }

    [Theory]
    [InlineData(5u)]
    [InlineData(16777216u)]
    [InlineData(2000000000u)]
    [InlineData(0xFFFFFFFFu)]
    public void RefusesMoreLevelsThanItsSizeHasAtOnce(uint levels)
    {
        byte[] file = MakeFile(8, 4, 4);
        Patch(file, LevelsAt, levels);
        Stopwatch watch = Stopwatch.StartNew();

        TextureDescription description;
        string? problem;
        bool read = DdsFile.TryRead(file, out description, out problem);

        watch.Stop();
        read.Should().BeFalse();
        problem.Should().Contain("levels");
        watch.ElapsedMilliseconds.Should().BeLessThan(100, "nothing loops once for each level a damaged header claims");
    }

    [Fact]
    public void ReadsNoLevelsAsOne()
    {
        byte[] file = MakeFile(8, 4, 1);
        Patch(file, LevelsAt, 0u);

        TextureDescription description;
        string? problem;
        bool read = DdsFile.TryRead(file, out description, out problem);

        read.Should().BeTrue();
        description.MipLevels.Should().Be(1);
    }

    [Fact]
    public void RefusesAFileThatEndsBeforeItsLevels()
    {
        byte[] file = MakeFile(8, 4, 1);
        Patch(file, WidthAt, 16384u);
        Patch(file, HeightAt, 16384u);

        TextureDescription description;
        string? problem;
        bool read = DdsFile.TryRead(file, out description, out problem);

        read.Should().BeFalse();
        problem.Should().Contain("ends before");
    }

    [Fact]
    public void TakesAnyDamageToItsHeaderWithoutThrowing()
    {
        byte[] whole = MakeFile(16, 16, 5);
        Random random = new Random(20261220);
        Stopwatch watch = Stopwatch.StartNew();
        for (int round = 0; round < 2000; round++)
        {
            byte[] file = (byte[])whole.Clone();
            int changes = 1 + random.Next(4);
            for (int change = 0; change < changes; change++)
            {
                int at = random.Next(DdsFile.HeaderSize / 4) * 4;
                uint value = (uint)random.NextInt64(0, 0x100000000L);
                if (random.Next(3) == 0)
                {
                    value = (uint)random.Next(-2, 70000);
                }

                Patch(file, at, value);
            }

            TextureDescription description;
            string? problem;
            bool read = DdsFile.TryRead(file, out description, out problem);
            if (!read)
            {
                problem.Should().NotBeNullOrEmpty();
                continue;
            }

            description.Width.Should().BeInRange(1, GraphicsLimits.MaxTextureSize);
            description.Height.Should().BeInRange(1, GraphicsLimits.MaxTextureSize);
            description.MipLevels.Should().BeInRange(1, TextureDescription.CountMipLevels(description.Width, description.Height));
            description.GetDataSize().Should().BeInRange(1, file.Length - DdsFile.HeaderSize);
        }

        watch.Stop();
        watch.ElapsedMilliseconds.Should().BeLessThan(5000);
    }

    private static byte[] MakeFile(int width, int height, int levels)
    {
        TextureDescription description = new TextureDescription(width, height, PixelFormat.Rgba8UNormSrgb, TextureUsage.ShaderRead, levels);
        byte[] pixels = new byte[description.GetDataSize()];
        return DdsFile.Write(description, pixels);
    }

    private static void Patch(byte[] file, int at, uint value)
    {
        Span<byte> word = new Span<byte>(file, at, 4);
        BinaryPrimitives.WriteUInt32LittleEndian(word, value);
    }
}
