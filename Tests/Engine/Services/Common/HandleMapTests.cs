using Straylight.Engine.Services.Common;

namespace Straylight.Engine.Services.Tests.Common;

public class HandleMapTests
{
    [Fact]
    public void PutsNewRowsSideBySideAtTheEnd()
    {
        HandleMap map = new HandleMap(4);

        Handle first = map.Add();
        Handle second = map.Add();
        Handle third = map.Add();

        map.Count.Should().Be(3);
        map.GetSlot(first).Should().Be(0);
        map.GetSlot(second).Should().Be(1);
        map.GetSlot(third).Should().Be(2);
        map.GetHandle(2).Should().Be(third);
    }

    [Fact]
    public void RemovingMovesTheLastRowIntoTheGap()
    {
        HandleMap map = new HandleMap(4);
        Handle first = map.Add();
        Handle second = map.Add();
        Handle third = map.Add();

        bool removed = map.Remove(first, out int gap, out int moved);

        removed.Should().BeTrue();
        gap.Should().Be(0);
        moved.Should().Be(2, "the owner copies row 2 of every array into row 0");
        map.GetSlot(third).Should().Be(0);
        map.GetSlot(second).Should().Be(1);
        map.Count.Should().Be(2);
    }

    [Fact]
    public void RemovingTheLastRowMovesNothing()
    {
        HandleMap map = new HandleMap(4);
        map.Add();
        Handle last = map.Add();

        map.Remove(last, out int gap, out int moved);

        gap.Should().Be(1);
        moved.Should().Be(1);
    }

    [Fact]
    public void ARemovedHandleStopsMatching()
    {
        HandleMap map = new HandleMap(4);
        Handle handle = map.Add();

        map.Remove(handle, out _, out _);
        bool again = map.Remove(handle, out _, out _);

        map.Contains(handle).Should().BeFalse();
        map.GetSlot(handle).Should().Be(-1);
        again.Should().BeFalse();
        map.Contains(Handle.None).Should().BeFalse();
    }

    [Fact]
    public void ReusesARowNumberOnlyAfterManyOthersWereFreed()
    {
        HandleMap map = new HandleMap(16);
        Handle first = map.Add();
        map.Remove(first, out _, out _);

        Handle second = map.Add();

        second.Index.Should().NotBe(first.Index, "a number comes back only after 1024 others, so an old handle's generation is far from wrapping round");
    }

    [Fact]
    public void AReusedRowNumberGetsANewGeneration()
    {
        HandleMap map = new HandleMap(16);
        Handle[] handles = new Handle[1100];
        for (int index = 0; index < handles.Length; index++)
        {
            handles[index] = map.Add();
        }

        for (int index = 0; index < handles.Length; index++)
        {
            map.Remove(handles[index], out _, out _);
        }

        Handle reused = map.Add();

        reused.Index.Should().Be(handles[0].Index);
        reused.Generation.Should().NotBe(handles[0].Generation);
        map.Contains(handles[0]).Should().BeFalse();
        map.Contains(reused).Should().BeTrue();
    }

    [Fact]
    public void GrowsPastItsFirstCapacity()
    {
        HandleMap map = new HandleMap(2);

        for (int index = 0; index < 10; index++)
        {
            map.Add();
        }

        map.Count.Should().Be(10);
        map.Capacity.Should().BeGreaterThanOrEqualTo(10);
    }
}
