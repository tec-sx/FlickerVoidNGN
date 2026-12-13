using Straylight.Engine.Services.Memory;

namespace Straylight.Engine.Services.Tests.Memory;

public class PoolTests
{
    [Fact]
    public void RentsWhatWasGivenBackAfterResettingIt()
    {
        Pool<List<int>> pool = new Pool<List<int>>(() => new List<int>(), list => list.Clear());
        List<int> first = pool.Rent();
        first.Add(3);

        pool.Return(first);
        List<int> second = pool.Rent();

        second.Should().BeSameAs(first);
        second.Should().BeEmpty();
        pool.Created.Should().Be(1);
    }

    [Fact]
    public void MakesNewObjectsWhenEmpty()
    {
        Pool<object> pool = new Pool<object>(() => new object(), null);

        object first = pool.Rent();
        object second = pool.Rent();
        pool.Return(first);

        second.Should().NotBeSameAs(first);
        pool.Created.Should().Be(2);
        pool.Free.Should().Be(1);
    }
}
