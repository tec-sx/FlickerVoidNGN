using Straylight.Engine.Services.Common;

namespace Straylight.Engine.Services.Tests.Common;

public class RangeAllocatorTests
{
    [Fact]
    public void TakesOneRangeAfterAnother()
    {
        RangeAllocator ranges = new RangeAllocator(100);

        ranges.TryTake(30, 1, out long first).Should().BeTrue();
        ranges.TryTake(20, 1, out long second).Should().BeTrue();

        first.Should().Be(0);
        second.Should().Be(30);
        ranges.Free.Should().Be(50);
    }

    [Fact]
    public void StartsARangeOnItsAlignmentAndGivesWhatItSkippedToASmallerOne()
    {
        RangeAllocator ranges = new RangeAllocator(1024);

        ranges.TryTake(10, 1, out long _);
        ranges.TryTake(100, 256, out long aligned);
        ranges.TryTake(200, 1, out long before);

        aligned.Should().Be(256);
        before.Should().Be(10);
    }

    [Fact]
    public void RefusesWhatFitsInNoFreeRange()
    {
        RangeAllocator ranges = new RangeAllocator(100);
        ranges.TryTake(40, 1, out long first);
        ranges.TryTake(30, 1, out long _);
        ranges.Give(first, 40);

        bool taken = ranges.TryTake(50, 1, out long _);

        taken.Should().BeFalse("70 are free, but no more than 40 in a row");
        ranges.Free.Should().Be(70);
    }

    [Fact]
    public void TakesFromTheSmallestFreeRangeThatHasRoom()
    {
        RangeAllocator ranges = new RangeAllocator(1000);
        ranges.TryTake(100, 1, out long large);
        ranges.TryTake(10, 1, out long _);
        ranges.TryTake(20, 1, out long small);
        ranges.TryTake(10, 1, out long _);
        ranges.Give(large, 100);
        ranges.Give(small, 20);

        ranges.TryTake(15, 1, out long start);

        start.Should().Be(small);
    }

    [Fact]
    public void JoinsARangeGivenBackWithItsFreeNeighbours()
    {
        RangeAllocator ranges = new RangeAllocator(90);
        ranges.TryTake(30, 1, out long first);
        ranges.TryTake(30, 1, out long second);
        ranges.TryTake(30, 1, out long third);

        ranges.Give(first, 30);
        ranges.Give(third, 30);
        ranges.Give(second, 30);

        ranges.IsEmpty.Should().BeTrue();
        ranges.TryTake(90, 1, out long whole).Should().BeTrue();
        whole.Should().Be(0);
    }

    [Fact]
    public void NeverHandsOutARangeTwice()
    {
        const int Length = 4096;
        RangeAllocator ranges = new RangeAllocator(Length);
        Random random = new Random(11);
        bool[] taken = new bool[Length];
        List<(int Start, int Length)> held = new List<(int Start, int Length)>();
        for (int turn = 0; turn < 20000; turn++)
        {
            if (random.Next(2) == 0 && held.Count > 0)
            {
                int index = random.Next(held.Count);
                (int start, int length) = held[index];
                held.RemoveAt(index);
                Array.Fill(taken, false, start, length);
                ranges.Give(start, length);
            }
            else
            {
                int length = random.Next(1, 200);
                int alignment = 1 << random.Next(0, 7);
                if (ranges.TryTake(length, alignment, out long start))
                {
                    (start % alignment).Should().Be(0);
                    taken.AsSpan((int)start, length).Contains(true).Should().BeFalse();
                    Array.Fill(taken, true, (int)start, length);
                    held.Add(((int)start, length));
                }
            }

            ranges.Free.Should().Be(taken.AsSpan().Count(false));
        }
    }
}
