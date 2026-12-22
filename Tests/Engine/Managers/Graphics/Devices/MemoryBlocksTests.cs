using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Resources;
using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Tests.Devices;

public sealed class MemoryBlocksTests : IDisposable
{
    private readonly GraphicsDeviceTestsBuilder _builder = new GraphicsDeviceTestsBuilder();
    private readonly GraphicsDevice _device;

    public MemoryBlocksTests()
    {
        _device = _builder.Build();

        // What opening the device used is let go.
        _device.WaitIdle();
    }

    public void Dispose()
    {
        _device.Dispose();
        _builder.Dispose();
    }

    [Fact]
    public void AThousandSmallObjectsTakeAFewBlocks()
    {
        GpuMemoryStatistics before = Read();

        GpuBuffer[] buffers = new GpuBuffer[700];
        for (int index = 0; index < buffers.Length; index++)
        {
            BufferDescription description = new BufferDescription(4096 + index, BufferUsage.ShaderRead | BufferUsage.CopyDestination);
            buffers[index] = _device.CreateBuffer(description);
        }

        GpuTexture[] textures = new GpuTexture[300];
        for (int index = 0; index < textures.Length; index++)
        {
            textures[index] = _device.CreateTexture(new TextureDescription(32, 32, PixelFormat.Rgba8UNorm, TextureUsage.ShaderRead));
        }

        GpuMemoryStatistics during = Read();
        for (int index = 0; index < buffers.Length; index++)
        {
            buffers[index].Dispose();
        }

        for (int index = 0; index < textures.Length; index++)
        {
            textures[index].Dispose();
        }

        _device.WaitIdle();
        GpuMemoryStatistics after = Read();

        during.Objects.Should().Be(before.Objects + 1000);
        during.Blocks.Should().BeLessThanOrEqualTo(before.Blocks + 1);
        after.Objects.Should().Be(before.Objects);
        after.UsedBytes.Should().Be(before.UsedBytes);
    }

    [Fact]
    public void ALargeObjectHasABlockOfItsOwnAndGivesItBack()
    {
        GpuMemoryStatistics before = Read();
        BufferDescription description = new BufferDescription(20 << 20, BufferUsage.ShaderRead);

        GpuBuffer buffer = _device.CreateBuffer(description);
        GpuMemoryStatistics during = Read();
        buffer.Dispose();
        _device.WaitIdle();
        GpuMemoryStatistics after = Read();

        during.Blocks.Should().Be(before.Blocks + 1);
        after.Blocks.Should().Be(before.Blocks);
        after.BlockBytes.Should().Be(before.BlockBytes);
    }

    [Fact]
    public void EmptyBlocksGoBackToTheDriverButOne()
    {
        GpuMemoryStatistics before = Read();
        GpuBuffer[] buffers = new GpuBuffer[24];
        for (int index = 0; index < buffers.Length; index++)
        {
            buffers[index] = _device.CreateBuffer(new BufferDescription(4 << 20, BufferUsage.ShaderRead));
        }

        GpuMemoryStatistics during = Read();
        for (int index = 0; index < buffers.Length; index++)
        {
            buffers[index].Dispose();
        }

        _device.WaitIdle();
        GpuMemoryStatistics after = Read();

        during.Blocks.Should().BeLessThanOrEqualTo(before.Blocks + 4, "96 MB are blocks of 16, 32 and 64 MB after the first");
        after.Blocks.Should().BeLessThanOrEqualTo(before.Blocks + 1);
    }

    [Fact]
    public void ObjectsOfOneBlockKeepTheirContentsApart()
    {
        const int Count = 200;
        Random random = new Random(3);
        GpuBuffer?[] uploads = new GpuBuffer?[Count];
        byte[]?[] contents = new byte[]?[Count];
        for (int turn = 0; turn < 1000; turn++)
        {
            int index = random.Next(Count);
            uploads[index]?.Dispose();
            if (turn % 50 == 0)
            {
                _device.WaitIdle();
            }

            byte[] bytes = new byte[random.Next(1, 3000)];
            random.NextBytes(bytes);
            GpuBuffer made = _device.CreateBuffer(new BufferDescription(bytes.Length, BufferUsage.CopySource, MemoryLocation.Upload));
            made.Write(bytes);
            uploads[index] = made;
            contents[index] = bytes;
        }

        CommandList commands = _device.CreateCommandList();
        GpuBuffer[] readbacks = new GpuBuffer[Count];
        commands.Begin();
        for (int index = 0; index < Count; index++)
        {
            int length = contents[index]?.Length ?? 0;
            readbacks[index] = _device.CreateBuffer(new BufferDescription(Math.Max(length, 1), BufferUsage.CopyDestination, MemoryLocation.Readback));
            if (length > 0)
            {
                commands.CopyBuffer(uploads[index]!, 0, readbacks[index], 0, length);
            }
        }

        commands.End();
        _device.Submit(commands);
        _device.WaitIdle();

        for (int index = 0; index < Count; index++)
        {
            byte[] expected = contents[index] ?? Array.Empty<byte>();
            byte[] read = new byte[expected.Length];
            readbacks[index].Read(read);
            read.AsSpan().SequenceEqual(expected).Should().BeTrue();
            readbacks[index].Dispose();
            uploads[index]?.Dispose();
        }

        commands.Dispose();
    }

    private GpuMemoryStatistics Read()
    {
        GpuMemoryStatistics statistics = new GpuMemoryStatistics();
        _device.GetMemory(ref statistics);
        return statistics;
    }
}
