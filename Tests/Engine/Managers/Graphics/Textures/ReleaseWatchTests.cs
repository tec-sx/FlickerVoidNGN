using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Tests.Textures;

public sealed class ReleaseWatchTests
{
    private const long Limit = 100;

    [Fact]
    public void HoldsNothingWhileNothingIsWatched()
    {
        ReleaseWatch watch = new ReleaseWatch();

        watch.IsWatching.Should().BeFalse();
        watch.IsHeld(0, 1_000_000, Limit).Should().BeFalse();
    }

    [Fact]
    public void IsHeldOnceTheWaitHasGoneOnForLongerThanTheLimit()
    {
        ReleaseWatch watch = new ReleaseWatch();
        watch.Watch(7, 1000);

        bool within = watch.IsHeld(6, 1100, Limit);
        bool past = watch.IsHeld(6, 1101, Limit);

        within.Should().BeFalse("a wait may take as long as the limit");
        past.Should().BeTrue();
        watch.IsWatching.Should().BeTrue();
    }

    [Fact]
    public void LetsGoOfAWaitTheGpuHasFinishedHoweverLateItIsSeen()
    {
        ReleaseWatch watch = new ReleaseWatch();
        watch.Watch(7, 1000);

        bool held = watch.IsHeld(7, 50_000, Limit);

        held.Should().BeFalse("the importer released: the queue went past the wait");
        watch.IsWatching.Should().BeFalse();
    }

    [Fact]
    public void KeepsWatchingTheOlderWaitWhenAnotherIsAdded()
    {
        ReleaseWatch watch = new ReleaseWatch();
        watch.Watch(7, 1000);
        watch.Watch(9, 1090);

        bool held = watch.IsHeld(6, 1150, Limit);
        bool afterTheFirst = watch.IsHeld(7, 1150, Limit);

        held.Should().BeTrue("the first wait is the one the queue is behind, and it has gone on since 1000");
        afterTheFirst.Should().BeFalse();
    }

    [Fact]
    public void TellsOnceForEachWaitThatIsHeld()
    {
        ReleaseWatch watch = new ReleaseWatch();
        watch.Watch(7, 1000);
        watch.IsHeld(6, 2000, Limit);

        bool first = watch.TakeTold();
        bool again = watch.TakeTold();
        watch.IsHeld(7, 2100, Limit);
        watch.Watch(9, 2100);
        watch.IsHeld(8, 3000, Limit);
        bool next = watch.TakeTold();

        first.Should().BeTrue();
        again.Should().BeFalse("one line while the same wait is held");
        next.Should().BeTrue("another wait held is told anew");
    }
}
