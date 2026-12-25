using Straylight.Framework.Events;

namespace Straylight.Framework.Tests.Events;

public class EventListsTests
{
    [Fact]
    public void AReaderGetsTheListItsOwnerFills()
    {
        EventLists lists = new EventLists();
        object physics = new object();
        EventList<Hit> read = lists.Get<Hit>();

        EventList<Hit> filled = lists.Declare<Hit>(physics);
        filled.Add(new Hit(3));

        read.Should().BeSameAs(filled);
        read.AsSpan().ToArray().Should().Equal(new Hit(3));
    }

    [Fact]
    public void AListHasOneOwner()
    {
        EventLists lists = new EventLists();
        object physics = new object();
        lists.Declare<Hit>(physics);

        Action again = () => lists.Declare<Hit>(physics);
        Action other = () => lists.Declare<Hit>(new object());

        again.Should().NotThrow();
        other.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void ClearingEmptiesOnlyTheOwnersLists()
    {
        EventLists lists = new EventLists();
        object physics = new object();
        object sound = new object();
        EventList<Hit> hits = lists.Declare<Hit>(physics);
        EventList<Heard> heard = lists.Declare<Heard>(sound);
        hits.Add(new Hit(1));
        heard.Add(new Heard(2f));

        lists.Clear(physics);

        hits.Count.Should().Be(0);
        heard.Count.Should().Be(1);
    }

    [Fact]
    public void AListGrowsToTheLargestFrame()
    {
        EventList<Hit> list = new EventList<Hit>(2);

        for (int i = 0; i < 100; i++)
        {
            list.Add(new Hit(i));
        }

        list.Count.Should().Be(100);
        list.AsSpan()[99].Body.Should().Be(99);
        list.Clear();
        list.AsSpan().Length.Should().Be(0);
    }

    public readonly struct Hit
    {
        public readonly int Body;

        public Hit(int body)
        {
            Body = body;
        }
    }

    public readonly struct Heard
    {
        public readonly float Loudness;

        public Heard(float loudness)
        {
            Loudness = loudness;
        }
    }
}
