using Straylight.Engine.Services.Common;

namespace Straylight.Engine.Services.Tests.Common;

public class SlotAllocatorTests
{
    [Fact]
    public void GivesSlotsFromTheFirstUp()
    {
        SlotAllocator slots = new SlotAllocator(1, 8);

        int first = slots.Allocate();
        int second = slots.Allocate();

        first.Should().Be(1, "slot 0 is kept for a placeholder");
        second.Should().Be(2);
    }

    [Fact]
    public void GivesAFreedSlotOutAgain()
    {
        SlotAllocator slots = new SlotAllocator(1, 8);
        int first = slots.Allocate();
        slots.Allocate();

        slots.Free(first);
        int again = slots.Allocate();

        again.Should().Be(first);
        slots.Used.Should().Be(2);
    }

    [Fact]
    public void GivesAFreedSlotOutOnlyOnceMoreThanTheDelayWaitBehindIt()
    {
        SlotAllocator slots = new SlotAllocator(1, 16, 2);
        int first = slots.Allocate();
        int second = slots.Allocate();
        int third = slots.Allocate();

        slots.Free(first);
        int fresh = slots.Allocate();
        slots.Free(second);
        slots.Free(third);
        int oldest = slots.Allocate();

        fresh.Should().Be(4, "one freed slot is not more than the two that must wait");
        oldest.Should().Be(first, "with three waiting the oldest comes back first");
    }

    [Fact]
    public void GivesAFreedSlotOutEarlyWhenNoNewOneIsLeft()
    {
        SlotAllocator slots = new SlotAllocator(1, 3, Handle.ReuseAfter);
        int first = slots.Allocate();
        slots.Allocate();

        slots.Free(first);
        int again = slots.Allocate();

        again.Should().Be(first);
    }

    [Fact]
    public void ThrowsWhenEverySlotIsTaken()
    {
        SlotAllocator slots = new SlotAllocator(1, 3);
        slots.Allocate();
        slots.Allocate();

        Action allocate = () => slots.Allocate();

        allocate.Should().Throw<InvalidOperationException>();
    }
}
