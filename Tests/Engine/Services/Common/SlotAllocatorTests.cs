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

#if DEBUG
    [Fact]
    public void RefusesASlotFreedTwiceInDevelopmentBuilds()
    {
        SlotAllocator slots = new SlotAllocator(1, 8);
        int first = slots.Allocate();
        slots.Allocate();
        slots.Free(first);

        Action again = () => slots.Free(first);

        again.Should().Throw<InvalidOperationException>().WithMessage("Slot 1 is freed twice.");
        slots.Allocate().Should().Be(first);
        slots.Allocate().Should().Be(3, "the slot was not given to two owners");
    }

    [Fact]
    public void RefusesASlotNeverGivenOutInDevelopmentBuilds()
    {
        SlotAllocator slots = new SlotAllocator(1, 8);
        slots.Allocate();

        Action never = () => slots.Free(5);
        Action kept = () => slots.Free(0);

        never.Should().Throw<InvalidOperationException>().WithMessage("Slot 5 was never given out.");
        kept.Should().Throw<InvalidOperationException>().WithMessage("Slot 0 was never given out.");
    }

    [Fact]
    public void TakesAFreedSlotBackOnceItWasGivenOutAgain()
    {
        SlotAllocator slots = new SlotAllocator(1, 8);
        int first = slots.Allocate();
        slots.Free(first);
        int again = slots.Allocate();

        Action free = () => slots.Free(again);

        free.Should().NotThrow();
    }
#endif
}
