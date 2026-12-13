using Straylight.Engine.Managers.Sound.Mixing;

namespace Straylight.Engine.Managers.Sound.Tests;

public sealed class OneToOneQueueTests
{
    [Fact]
    public void GivesItemsInTheOrderTheyCame()
    {
        OneToOneQueue<int> queue = new OneToOneQueue<int>(4);
        queue.TryAdd(1);
        queue.TryAdd(2);
        queue.TryAdd(3);

        queue.TryTake(out int first).Should().BeTrue();
        queue.TryTake(out int second).Should().BeTrue();
        queue.TryTake(out int third).Should().BeTrue();
        queue.TryTake(out int _).Should().BeFalse();

        new int[] { first, second, third }.Should().Equal(1, 2, 3);
    }

    [Fact]
    public void RefusesAnItemWhenFull()
    {
        OneToOneQueue<int> queue = new OneToOneQueue<int>(2);
        queue.TryAdd(1).Should().BeTrue();
        queue.TryAdd(2).Should().BeTrue();

        queue.TryAdd(3).Should().BeFalse();
        queue.TryTake(out int _);
        queue.TryAdd(3).Should().BeTrue();
    }

    [Fact]
    public void RefusesACapacityThatIsNoPowerOfTwo()
    {
        Action make = () => new OneToOneQueue<int>(3);

        make.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void HandsAMillionItemsFromOneThreadToAnotherInOrder()
    {
        OneToOneQueue<long> queue = new OneToOneQueue<long>(64);
        const long Count = 1_000_000;
        long wrong = 0;
        Thread consumer = new Thread(() =>
        {
            long expected = 0;
            while (expected < Count)
            {
                if (queue.TryTake(out long item))
                {
                    if (item != expected)
                    {
                        wrong++;
                    }

                    expected++;
                }
            }
        });
        consumer.Start();

        for (long item = 0; item < Count; item++)
        {
            while (!queue.TryAdd(item))
            {
                Thread.SpinWait(1);
            }
        }

        consumer.Join();

        wrong.Should().Be(0);
    }
}
