using Straylight.Engine.Services.Memory;

namespace Straylight.Engine.Services.Tests.Memory;

public class MemoryManagerTests
{
    private readonly MemoryManagerTestsBuilder _builder = new MemoryManagerTestsBuilder();

    [Fact]
    public void CountsNativeBuffersByTag()
    {
        using MemoryManager memory = _builder.Build();
        MemoryStatistics statistics = new MemoryStatistics();

        NativeBuffer<float> buffer = memory.Allocate<float>(100, MemoryTagType.Meshes);
        memory.GetStatistics(ref statistics);
        long held = statistics.GetNativeBytes(MemoryTagType.Meshes);
        int count = statistics.GetNativeCount(MemoryTagType.Meshes);
        memory.Free(ref buffer);
        memory.GetStatistics(ref statistics);

        held.Should().Be(400);
        count.Should().Be(1);
        statistics.GetNativeBytes(MemoryTagType.Meshes).Should().Be(0);
        buffer.IsEmpty.Should().BeTrue();
    }

    [Fact]
    public void ABufferStartsCleared()
    {
        using MemoryManager memory = _builder.Build();

        NativeBuffer<int> buffer = memory.Allocate<int>(1000, MemoryTagType.Other);
        Span<int> values = buffer.AsSpan();
        bool cleared = values.IndexOfAnyExcept(0) < 0;
        buffer[10] = 7;

        cleared.Should().BeTrue();
        values[10].Should().Be(7);
        buffer.Length.Should().Be(1000);
        memory.Free(ref buffer);
    }

    [Fact]
    public unsafe void EveryBufferStartsOnACacheLineWhateverItsSize()
    {
        using MemoryManager memory = _builder.Build();
        List<NativeBuffer<byte>> buffers = new List<NativeBuffer<byte>>();

        for (int size = 0; size < 200; size++)
        {
            buffers.Add(memory.Allocate<byte>(size, MemoryTagType.Other));
            buffers.Add(memory.AllocateUncleared<byte>(size, MemoryTagType.Other));
        }

        for (int index = 0; index < buffers.Count; index++)
        {
            NativeBuffer<byte> buffer = buffers[index];
            ((nuint)buffer.Pointer % 64).Should().Be(0);
            buffer.AsSpan().Fill(0xFF);
        }

        for (int index = 0; index < buffers.Count; index++)
        {
            NativeBuffer<byte> buffer = buffers[index];
            memory.Free(ref buffer);
        }
    }

    [Fact]
    public void RefusesABufferOfLessThanNothing()
    {
        using MemoryManager memory = _builder.Build();

        Action take = () => memory.Allocate<int>(-1, MemoryTagType.Other);

        take.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void CountsWhatTheMainThreadAllocatedInAFrame()
    {
        using MemoryManager memory = _builder.Build();
        memory.EndFrame();

        byte[] garbage = new byte[10000];
        memory.EndFrame();

        garbage.Length.Should().Be(10000);
        memory.FrameAllocatedBytes.Should().BeGreaterThanOrEqualTo(10000);
    }

    [Fact]
    public void LogsBuffersNeverGivenBack()
    {
        MemoryManager memory = _builder.Build();
        memory.Allocate<byte>(64, MemoryTagType.Textures);

        memory.Dispose();

        _builder.Output.Count.Should().Be(1);
        _builder.Output.GetText(0).ToString().Should().Be("1 native buffers of Textures were never given back (64 bytes).");
    }

#if DEBUG
    [Fact]
    public void RefusesACopyOfABufferFreedBeforeInDevelopmentBuilds()
    {
        using MemoryManager memory = _builder.Build();
        NativeBuffer<float> buffer = memory.Allocate<float>(100, MemoryTagType.Meshes);
        NativeBuffer<float> copy = buffer;
        memory.Free(ref buffer);
        MemoryStatistics statistics = new MemoryStatistics();

        Action again = () => memory.Free(ref copy);

        again.Should().Throw<InvalidOperationException>().WithMessage("A native buffer is freed twice, or was not from this Memory Manager.");
        memory.GetStatistics(ref statistics);
        statistics.GetNativeBytes(MemoryTagType.Meshes).Should().Be(0, "the count is not taken down twice");
    }
#endif
}
