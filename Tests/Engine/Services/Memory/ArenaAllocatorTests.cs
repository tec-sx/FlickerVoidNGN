using Straylight.Engine.Services.Memory;

namespace Straylight.Engine.Services.Tests.Memory;

public class ArenaAllocatorTests
{
    private readonly MemoryManagerTestsBuilder _builder = new MemoryManagerTestsBuilder();

    [Fact]
    public void FillsFrontToBackAndEmptiesAtOnce()
    {
        using MemoryManager memory = _builder.WithFrameArena(4096).Build();
        ArenaAllocator frame = memory.Frame;

        Span<int> first = frame.Allocate<int>(10);
        Span<int> second = frame.Allocate<int>(10);
        long used = frame.Used;
        frame.Reset();

        first.Length.Should().Be(10);
        second.Length.Should().Be(10);
        used.Should().Be(48 + 40, "the second allocation starts on the next 16-byte line");
        frame.Used.Should().Be(0);
        frame.Peak.Should().Be(88);
        frame.Capacity.Should().Be(4096);
    }

    [Fact]
    public unsafe void AlignsEveryAllocationForVectors()
    {
        using MemoryManager memory = _builder.Build();
        ArenaAllocator frame = memory.Frame;

        frame.Allocate<byte>(3);
        Span<float> floats = frame.Allocate<float>(8);

        fixed (float* pointer = floats)
        {
            ((long)pointer % 16).Should().Be(0);
        }
    }

    [Fact]
    public void KeepsGivingPastItsCapacityAndGrowsForTheNextFrame()
    {
        using MemoryManager memory = _builder.WithFrameArena(1024).Build();
        ArenaAllocator frame = memory.Frame;

        Span<byte> large = frame.Allocate<byte>(3000);
        large.Fill(1);
        frame.Reset();

        large.Length.Should().Be(3000);
        frame.Capacity.Should().BeGreaterThanOrEqualTo(3000);
    }

    [Fact]
    public void ClearsWhenAsked()
    {
        using MemoryManager memory = _builder.Build();
        ArenaAllocator frame = memory.Frame;
        Span<int> dirty = frame.Allocate<int>(64);
        dirty.Fill(9);
        frame.Reset();

        Span<int> clean = frame.AllocateCleared<int>(64);

        clean.IndexOfAnyExcept(0).Should().Be(-1);
    }

    [Fact]
    public void AllocatesNothingTheCollectorSees()
    {
        using MemoryManager memory = _builder.Build();
        ArenaAllocator frame = memory.Frame;
        frame.Allocate<float>(16);

        long before = GC.GetAllocatedBytesForCurrentThread();
        Span<float> values = frame.Allocate<float>(256);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        values.Length.Should().Be(256);
        allocated.Should().Be(0);
    }

    [Fact]
    public void ACountBelowNoneLeavesTheArenaAsItWas()
    {
        using MemoryManager memory = _builder.WithFrameArena(4096).Build();
        ArenaAllocator frame = memory.Frame;
        frame.Allocate<long>(8);
        long used = frame.Used;

        Action negative = () => frame.Allocate<long>(-4);

        negative.Should().Throw<ArgumentOutOfRangeException>();
        frame.Used.Should().Be(used);
    }

#if DEBUG
    [Fact]
    public void RefusesAnotherThreadInDevelopmentBuilds()
    {
        using MemoryManager memory = _builder.WithFrameArena(4096).Build();
        ArenaAllocator frame = memory.Frame;
        Exception? thrown = null;

        Thread other = new Thread(() => thrown = Record.Exception(() => frame.Allocate<int>(4)));
        other.Start();
        other.Join();

        thrown.Should().BeOfType<InvalidOperationException>();
        frame.Used.Should().Be(0);
    }
#endif
}
