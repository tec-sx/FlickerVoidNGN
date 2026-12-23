using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Ground;
using Straylight.Framework.Navigation.Movers;

namespace Straylight.Framework.Navigation.Tests.Movers;

/// <summary>Ways over links and the movers carried over them, on <see cref="NavigationManagerTestsBuilder"/>.</summary>
public sealed class MoverLinkTests
{
    private static readonly Vector3 Below = new Vector3(3, 0, 0);
    private static readonly Vector3 Above = new Vector3(3, 4, 6);

    // A floor below and one above beside it, joined by nothing.
    private static NavigationLinks TwoFloors(NavigationManagerTestsBuilder builder)
    {
        NavigationManager navigation = builder.Build();
        builder.Box(new Vector3(0, -0.25f, 0), new Vector3(5, 0.25f, 3));
        builder.Box(new Vector3(0, 3.75f, 8), new Vector3(5, 0.25f, 3));
        return navigation.Links;
    }

    [Fact]
    public void AWayBetweenFloorsOnlyALinkJoinsGoesOverTheLink()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        NavigationLinks links = TwoFloors(builder);
        Entity lift = builder.Place(Vector3.Zero);
        int link = links.Add(lift, Below, Above, 10, true, 7);
        builder.Frame();
        Vector3[] points = new Vector3[32];
        PathFinder paths = builder.Navigation.Paths;

        int up = paths.FindPath(new Vector3(-3, 0, 0), new Vector3(-3, 4, 8), points);
        Vector3[] climbed = points.AsSpan(0, up).ToArray();
        int down = paths.FindPath(new Vector3(-3, 4, 8), new Vector3(-3, 0, 0), points);
        Vector3 lowest = points[down - 1];
        links.SetOpen(link, false);
        int shut = paths.FindPath(new Vector3(-3, 0, 0), new Vector3(-3, 4, 8), points);

        int start = Array.FindIndex(climbed, point => Vector3.Distance(point, Below) < 0.2f);
        start.Should().BeGreaterThan(0);
        Vector3.Distance(climbed[start + 1], Above).Should().BeLessThan(0.2f);
        climbed[^1].Y.Should().BeApproximately(4, 0.1f);
        lowest.Y.Should().BeApproximately(0, 0.1f);
        points[shut - 1].Y.Should().BeApproximately(0, 0.1f);
        links.GetUser(link).Should().Be(7);
        links.GetOwner(link).Should().Be(lift);
    }

    [Fact]
    public void ALinkBothOfWhoseEndsLieOnOneFloorIsUsedOnlyWhenItIsShorter()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        NavigationLinks links = builder.Build().Links;
        builder.Floor(10, 10);
        Entity owner = builder.Place(Vector3.Zero);
        links.Add(owner, new Vector3(-8, 0, 3), new Vector3(8, 0, 3), 0, false, 0);
        builder.Frame();
        Vector3[] points = new Vector3[64];

        int count = builder.Navigation.Paths.FindPath(new Vector3(-8, 0, 0), new Vector3(8, 0, 0), points);

        for (int i = 0; i < count; i++)
        {
            points[i].Z.Should().BeApproximately(0, 0.01f);
        }
    }

    [Fact]
    public void AMoverWaitsAtALinkIsCarriedAndWalksOn()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        NavigationLinks links = TwoFloors(builder);
        MoverTable movers = builder.Navigation.Movers;
        Entity lift = builder.Place(Vector3.Zero);
        int link = links.Add(lift, Below, Above, 10, true, 0);
        Entity walker = builder.BodyWalker(new Vector3(-3, 0, 0), 2);
        builder.Frame();
        movers.MoveTo(walker, new Vector3(-3, 4, 8), false);
        int listed = 0;
        for (int i = 0; i < 300; i++)
        {
            builder.Frame();
            listed += movers.Linked.Length;
        }

        int waitsAt;
        bool back;
        bool waits = movers.TryGetLink(walker, out waitsAt, out back);
        movers.MoveOff(walker, new Vector3(3, 0, 3), new Vector3(3, 0, 0));
        builder.Run(3);
        bool reached = movers.HasReached(walker);
        movers.Carry(walker, 4);
        builder.Frame();
        float carried = movers.GetGround(walker).Y;
        float stands = builder.Transforms.GetWorldPosition(walker).Y;
        movers.MoveOff(walker, Above, new Vector3(3, 4, 9));
        builder.Run(3);
        movers.PutDown(walker);
        float seconds = builder.RunUntilArrived(walker, 10);

        listed.Should().Be(1);
        waits.Should().BeTrue();
        back.Should().BeFalse();
        waitsAt.Should().Be(link);
        reached.Should().BeTrue();
        carried.Should().Be(4);
        stands.Should().BeApproximately(4.9f, 0.001f);
        seconds.Should().BeGreaterThan(0);
        Vector3.Distance(movers.GetGround(walker), new Vector3(-3, 4, 8)).Should().BeLessThan(0.1f);
    }

    [Fact]
    public void ALinkTakenAwayOrShutUnderAWaitingMoverSendsItAnotherWay()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        NavigationLinks links = TwoFloors(builder);
        MoverTable movers = builder.Navigation.Movers;
        Entity lift = builder.Place(Vector3.Zero);
        links.Add(lift, Below, Above, 10, true, 0);
        Entity walker = builder.Walker(new Vector3(-3, 0, 0), 2);
        builder.Frame();
        movers.MoveTo(walker, new Vector3(-3, 4, 8), false);
        builder.Run(5);
        MoverStateType before = movers.GetState(walker);

        links.RemoveAll(lift);
        Entity other = builder.Place(Vector3.Zero);
        links.Add(other, Below, Above, 10, true, 0);
        builder.Frame();
        MoverStateType after = movers.GetState(walker);
        builder.Run(1);
        int link;
        bool waits = movers.TryGetLink(walker, out link, out _);

        before.Should().Be(MoverStateType.AtLink);
        after.Should().NotBe(MoverStateType.Off);
        waits.Should().BeTrue("the new one is the way now");
        links.GetOwner(link).Should().Be(other);
        links.Count.Should().Be(1);
    }

    [Fact]
    public void AMoverOffTheGroundDoesWhatItWasToldMeanwhileOnceItIsPutDown()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        MoverTable movers = builder.Build().Movers;
        builder.Floor(10, 10);
        Entity walker = builder.Walker(Vector3.Zero, 2);
        builder.Frame();
        movers.MoveOff(walker, new Vector3(0, 0, 1), new Vector3(0, 0, 5));
        bool boundAtFirst = movers.IsBound(walker);
        movers.MoveTo(walker, new Vector3(4, 0, 0), false);
        builder.Run(2);
        MoverStateType held = movers.GetState(walker);
        bool bound = movers.IsBound(walker);

        movers.PutDown(walker);
        builder.Run(4);

        boundAtFirst.Should().BeFalse();
        bound.Should().BeTrue();
        held.Should().Be(MoverStateType.Off);
        movers.GetState(walker).Should().Be(MoverStateType.Idle);
        movers.GetGround(walker).X.Should().BeApproximately(4, 0.01f);
    }
}
