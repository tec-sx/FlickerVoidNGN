using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Shapes;
using Straylight.Framework.Physics.Triggers;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Physics.Tests.Triggers;

public sealed class TriggerTableTests : IDisposable
{
    private readonly TriggerTableTestsBuilder _builder = new TriggerTableTestsBuilder();
    private readonly List<TriggerEvent> _entered = new List<TriggerEvent>();
    private readonly List<TriggerEvent> _left = new List<TriggerEvent>();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ACrateFallingThroughAnAreaEntersAndLeavesItOnceWithTheAreasKind()
    {
        TriggerTable triggers = _builder.Build();
        Entity area = _builder.AddArea(new Vector3(0, 3, 0), new Vector3(1, 0.5f, 1), _builder.Music, Tag.None);
        Entity crate = _builder.AddCrate(new Vector3(0, 5, 0));

        _builder.Run(2, _entered, _left);

        _entered.Should().ContainSingle();
        _entered[0].Should().Be(new TriggerEvent(area, crate, _builder.Music));
        _left.Should().ContainSingle();
        _left[0].Should().Be(new TriggerEvent(area, crate, _builder.Music));
        triggers.IsInside(area, crate).Should().BeFalse();
    }

    [Fact]
    public void AnAreaNoticingKeepersLetsAKeeperInAndNotACrate()
    {
        TriggerTable triggers = _builder.Build();
        Entity area = _builder.AddArea(new Vector3(0, 1, 0), new Vector3(1, 1, 1), _builder.Camera, _builder.Keeper);
        Entity keeper = _builder.AddKeeper(new Vector3(-4, 0, 0));
        _builder.AddCrate(new Vector3(0, 4, 0));

        _builder.Walk(keeper, Vector3.Zero, 2, _entered, _left);
        _builder.Run(1, _entered, _left);

        _entered.Should().ContainSingle();
        _entered[0].Other.Should().Be(keeper);
        triggers.IsInside(area, keeper).Should().BeTrue();
        _left.Should().BeEmpty();
    }

    [Fact]
    public void AKeeperWalkingOutOfAnAreaLeavesIt()
    {
        TriggerTable triggers = _builder.Build();
        Entity area = _builder.AddArea(new Vector3(0, 1, 0), new Vector3(1, 1, 1), _builder.Camera, _builder.Keeper);
        Entity keeper = _builder.AddKeeper(Vector3.Zero);
        _builder.Run(0.1f, _entered, _left);

        _builder.Walk(keeper, new Vector3(4, 0, 0), 2, _entered, _left);

        _left.Should().ContainSingle();
        _left[0].Should().Be(new TriggerEvent(area, keeper, _builder.Camera));
        triggers.IsInside(area, keeper).Should().BeFalse();
    }

    [Fact]
    public void ACrateAsleepInAnAreaStaysInsideIt()
    {
        TriggerTable triggers = _builder.Build();
        Entity area = _builder.AddArea(new Vector3(0, 1, 0), new Vector3(2, 1, 2), _builder.Music, Tag.None);
        Entity crate = _builder.AddCrate(new Vector3(0, 0.7f, 0));

        _builder.Run(4, _entered, _left);

        _builder.World.Physics.IsAwake(crate).Should().BeFalse();
        triggers.IsInside(area, crate).Should().BeTrue();
        _entered.Should().ContainSingle();
        _left.Should().BeEmpty();
    }

    [Fact]
    public void AnAreaOnTheFloorNoticesNeitherTheFloorNorAnotherArea()
    {
        _builder.Build();
        _builder.AddArea(new Vector3(0, 0, 0), new Vector3(2, 1, 2), _builder.Music, Tag.None);
        _builder.AddArea(new Vector3(1, 0, 0), new Vector3(2, 1, 2), _builder.Camera, Tag.None);

        _builder.Run(0.5f, _entered, _left);

        _entered.Should().BeEmpty();
    }

    [Fact]
    public void FindAtGivesTheSmallestOfTheAreasThatHoldThePoint()
    {
        TriggerTable triggers = _builder.Build();
        Entity hall = _builder.AddArea(new Vector3(0, 1, 0), new Vector3(3, 1, 3), _builder.Camera, Tag.None);
        Entity closet = _builder.AddArea(new Vector3(2, 1, 2), new Vector3(1, 1, 1), _builder.Camera, Tag.None);
        _builder.AddArea(new Vector3(0, 1, 0), new Vector3(4, 1, 4), _builder.Camera, Tag.None);

        triggers.FindAt(new Vector3(2, 1, 2), _builder.Area).Should().Be(closet);
        triggers.FindAt(new Vector3(-2, 1, -2), _builder.Area).Should().Be(hall);
    }

    [Fact]
    public void FindAtGivesTheAreaOfTheKindOrUnderItThatHoldsThePoint()
    {
        TriggerTable triggers = _builder.Build();
        Entity music = _builder.AddArea(new Vector3(0, 1, 0), new Vector3(1, 1, 1), _builder.Music, Tag.None);
        Entity camera = _builder.AddArea(new Vector3(5, 1, 0), new Vector3(1, 1, 1), _builder.Camera, Tag.None);

        triggers.FindAt(new Vector3(0, 1, 0), _builder.Music).Should().Be(music);
        triggers.FindAt(new Vector3(5, 1, 0), _builder.Area).Should().Be(camera);
        triggers.FindAt(new Vector3(5, 1, 0), _builder.Music).IsNone.Should().BeTrue();
        triggers.FindAt(new Vector3(10, 1, 0), _builder.Area).IsNone.Should().BeTrue();
    }

    [Fact]
    public void GetInsideListsWhoIsInTheArea()
    {
        TriggerTable triggers = _builder.Build();
        Entity area = _builder.AddArea(new Vector3(0, 1, 0), new Vector3(3, 1, 3), _builder.Music, Tag.None);
        Entity first = _builder.AddKeeper(new Vector3(-1, 0, 0));
        Entity second = _builder.AddKeeper(new Vector3(1, 0, 0));
        _builder.AddKeeper(new Vector3(8, 0, 0));
        _builder.Run(0.1f, _entered, _left);
        Span<Entity> found = stackalloc Entity[8];

        int count = triggers.GetInside(area, found);

        count.Should().Be(2);
        found.Slice(0, count).ToArray().Should().BeEquivalentTo(new Entity[] { first, second });
    }

    [Fact]
    public void RemovingAnAreaLetsWhoWasInItLeaveInTheNextStep()
    {
        TriggerTable triggers = _builder.Build();
        Entity area = _builder.AddArea(new Vector3(0, 1, 0), new Vector3(1, 1, 1), _builder.Music, Tag.None);
        Entity keeper = _builder.AddKeeper(Vector3.Zero);
        _builder.Run(0.1f, _entered, _left);

        triggers.Remove(area);
        _builder.Run(PhysicsManager.StepSeconds, _entered, _left);

        _left.Should().ContainSingle();
        _left[0].Should().Be(new TriggerEvent(area, keeper, _builder.Music));
        triggers.Has(area).Should().BeFalse();
        triggers.Count.Should().Be(0);
    }

    [Fact]
    public void ACrateRemovedWhileAsleepInAnAreaLeavesItInTheNextStep()
    {
        TriggerTable triggers = _builder.Build();
        Entity area = _builder.AddArea(new Vector3(0, 1, 0), new Vector3(2, 1, 2), _builder.Music, Tag.None);
        Entity crate = _builder.AddCrate(new Vector3(0, 0.7f, 0));
        _builder.Run(4, _entered, _left);

        _builder.World.Physics.RemoveDestroyed(new Entity[] { crate });
        _builder.Run(PhysicsManager.StepSeconds, _entered, _left);

        _left.Should().ContainSingle();
        _left[0].Should().Be(new TriggerEvent(area, crate, _builder.Music));
        triggers.IsInside(area, crate).Should().BeFalse();
    }

    [Fact]
    public void ATurnedBoxHoldsWhatIsInsideItsOwnSides()
    {
        TriggerTable triggers = _builder.Build();
        Entity area = _builder.World.Place(new Vector3(0, 1, 0), Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2), Entity.None);
        triggers.Add(area, _builder.World.Physics.Shapes.AddBox(new Vector3(2, 1, 0.5f)), _builder.Music, Tag.None);
        Entity along = _builder.AddKeeper(new Vector3(0, 0, 1.5f));
        Entity across = _builder.AddKeeper(new Vector3(1.5f, 0, 0));

        _builder.Run(0.1f, _entered, _left);

        triggers.IsInside(area, along).Should().BeTrue();
        triggers.IsInside(area, across).Should().BeFalse();
    }

    [Fact]
    public void SpheresAndCapsulesHoldWhatIsWithinTheirRadius()
    {
        TriggerTable triggers = _builder.Build();
        Entity ball = _builder.World.Place(new Vector3(0, 1, 0));
        triggers.Add(ball, _builder.World.Physics.Shapes.AddSphere(1.5f), _builder.Music, Tag.None);
        Entity pillar = _builder.World.Place(new Vector3(10, 2, 0));
        triggers.Add(pillar, _builder.World.Physics.Shapes.AddCapsule(1, 4), _builder.Music, Tag.None);
        Entity near = _builder.AddKeeper(new Vector3(1, 0, 0));
        Entity far = _builder.AddKeeper(new Vector3(1.6f, 0, 0.8f));
        Entity beside = _builder.AddKeeper(new Vector3(10.9f, 0, 0));

        _builder.Run(0.1f, _entered, _left);

        triggers.IsInside(ball, near).Should().BeTrue();
        triggers.IsInside(ball, far).Should().BeFalse();
        triggers.IsInside(pillar, beside).Should().BeTrue();
    }

    [Fact]
    public void AnAreaMadeWhereAKeeperStandsIsEnteredInTheNextStep()
    {
        TriggerTable triggers = _builder.Build();
        Entity keeper = _builder.AddKeeper(Vector3.Zero);
        _builder.Run(1, _entered, _left);

        Entity area = _builder.AddArea(new Vector3(0, 1, 0), new Vector3(1, 1, 1), _builder.Music, Tag.None);
        _builder.Run(PhysicsManager.StepSeconds, _entered, _left);

        _entered.Should().ContainSingle();
        _entered[0].Should().Be(new TriggerEvent(area, keeper, _builder.Music));
    }

    [Fact]
    public void AWideAreaNoticesWhatComesInFarFromItsCentre()
    {
        TriggerTable triggers = _builder.Build();
        Entity hall = _builder.AddArea(new Vector3(0, 2, 0), new Vector3(30, 2, 30), _builder.Music, Tag.None);
        Entity keeper = _builder.AddKeeper(new Vector3(-27, 0, 25));

        _builder.Run(0.1f, _entered, _left);

        triggers.IsInside(hall, keeper).Should().BeTrue();
        triggers.FindAt(new Vector3(25, 1, -29), _builder.Area).Should().Be(hall);
    }

    [Fact]
    public void AnAreaIsABoxASphereOrACapsule()
    {
        TriggerTable triggers = _builder.Build();
        Vector3[] points = new Vector3[] { Vector3.Zero, Vector3.UnitX, Vector3.UnitZ, Vector3.UnitY };
        ShapeHandle hull = _builder.World.Physics.Shapes.AddHull(points);
        Entity entity = _builder.World.Place(Vector3.Zero);

        Action add = () => triggers.Add(entity, hull, _builder.Music, Tag.None);

        add.Should().Throw<ArgumentException>();
        triggers.Has(entity).Should().BeFalse();
    }

    [Fact]
    public void ItsNumberMovesOnlyAsWhoIsInTheAreasChanges()
    {
        TriggerTable triggers = _builder.Build();
        Entity area = _builder.AddArea(new Vector3(0, 1, 0), new Vector3(1, 1, 1), _builder.Camera, _builder.Keeper);
        Entity keeper = _builder.AddKeeper(new Vector3(4, 0, 0));
        _builder.Run(0.1f, _entered, _left);
        long outside = triggers.Changes;

        _builder.Walk(keeper, new Vector3(3, 0, 0), 2, _entered, _left);
        long stillOutside = triggers.Changes;
        _builder.Walk(keeper, Vector3.Zero, 2, _entered, _left);
        long inside = triggers.Changes;
        List<TriggerEvent> held = ReadMembers(triggers);
        _builder.World.Physics.RemoveBody(keeper);

        stillOutside.Should().Be(outside);
        inside.Should().BeGreaterThan(outside);
        held.Should().Equal(new TriggerEvent(area, keeper, _builder.Camera));
        triggers.Changes.Should().BeGreaterThan(inside);
        ReadMembers(triggers).Should().BeEmpty();
    }

    [Fact]
    public void WhoIsInANewAreaIsKnownOnlyAfterTheNextStep()
    {
        TriggerTable triggers = _builder.Build();
        _builder.Run(0.1f, _entered, _left);
        bool before = triggers.IsKnown;
        _builder.AddArea(new Vector3(0, 1, 0), new Vector3(1, 1, 1), _builder.Camera, _builder.Keeper);
        bool added = triggers.IsKnown;
        long number = triggers.Changes;
        _builder.Run(0.1f, _entered, _left);

        before.Should().BeTrue();
        added.Should().BeFalse();
        triggers.IsKnown.Should().BeTrue();
        triggers.Changes.Should().BeGreaterThan(number, "every body was looked at");
    }

    private static List<TriggerEvent> ReadMembers(TriggerTable triggers)
    {
        List<TriggerEvent> members = new List<TriggerEvent>();
        for (int i = 0; i < triggers.MemberSlots; i++)
        {
            TriggerEvent member;
            if (triggers.TryGetMember(i, out member))
            {
                members.Add(member);
            }
        }

        return members;
    }

    [Fact]
    public void AnAreaFollowsItsEntity()
    {
        TriggerTable triggers = _builder.Build();
        Entity area = _builder.AddArea(new Vector3(0, 1, 0), new Vector3(1, 1, 1), _builder.Camera, _builder.Keeper);
        Entity here = _builder.AddKeeper(Vector3.Zero);
        Entity there = _builder.AddKeeper(new Vector3(9, 0, 0));
        _builder.Run(0.1f, _entered, _left);
        _entered.Clear();

        _builder.World.Transforms.SetWorld(area, new Vector3(9, 1, 0), Quaternion.Identity);
        _builder.Run(0.1f, _entered, _left);

        _left.Should().ContainSingle().Which.Other.Should().Be(here);
        _entered.Should().ContainSingle().Which.Other.Should().Be(there);
        triggers.IsInside(area, there).Should().BeTrue();
        triggers.FindAt(new Vector3(9, 1, 0), _builder.Camera).Should().Be(area);
        triggers.FindAt(new Vector3(0, 1, 0), _builder.Camera).Should().Be(Entity.None);
    }

    [Fact]
    public void AnAreaTurnsWithItsEntity()
    {
        TriggerTable triggers = _builder.Build();
        Entity area = _builder.AddArea(new Vector3(0, 1, 0), new Vector3(3, 1, 0.5f), _builder.Camera, _builder.Keeper);
        Entity keeper = _builder.AddKeeper(new Vector3(0, 0, 2));
        _builder.Run(0.1f, _entered, _left);
        bool before = triggers.IsInside(area, keeper);

        _builder.World.Transforms.SetWorld(area, new Vector3(0, 1, 0), Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2));
        _builder.Run(0.1f, _entered, _left);

        before.Should().BeFalse();
        triggers.IsInside(area, keeper).Should().BeTrue();
    }

    [Fact]
    public void ABodyIsInEveryAreaOverIt()
    {
        TriggerTable triggers = _builder.Build();
        List<Entity> areas = new List<Entity>();
        for (int i = 0; i < 40; i++)
        {
            areas.Add(_builder.AddArea(new Vector3(0, 1, 0), new Vector3(1 + i, 1, 1), _builder.Music, Tag.None));
        }

        Entity keeper = _builder.AddKeeper(Vector3.Zero);
        _builder.Run(0.1f, _entered, _left);

        _entered.Should().HaveCount(40);
        areas.Should().OnlyContain(area => triggers.IsInside(area, keeper));
    }

    [Fact]
    public void AnAreaAsWideAsALevelHoldsWhatIsInItAndFillsNoCells()
    {
        TriggerTable triggers = _builder.Build();
        Entity region = _builder.AddArea(Vector3.Zero, new Vector3(9000, 100, 9000), _builder.Music, Tag.None);
        Entity keeper = _builder.AddKeeper(new Vector3(20, 0, 0));

        _builder.Run(0.1f, _entered, _left);

        triggers.IsInside(region, keeper).Should().BeTrue();
        triggers.FindAt(new Vector3(-8000, 0, 8000), _builder.Area).Should().Be(region);
        _builder.World.Physics.Statistics.LooseTriggers.Should().Be(1);
    }

    [Fact]
    public void NoKindFindsAnAreaOfAnyKind()
    {
        TriggerTable triggers = _builder.Build();
        Entity area = _builder.AddArea(Vector3.Zero, Vector3.One, _builder.Music, Tag.None);

        triggers.FindAt(Vector3.Zero, Tag.None).Should().Be(area);
        triggers.FindAt(new Vector3(float.NaN, 1e30f, float.PositiveInfinity), Tag.None).Should().Be(Entity.None);
    }

    [Fact]
    public void AreasThatStandOrMoveAllocateNothing()
    {
        _builder.Build();
        Entity area = _builder.AddArea(Vector3.UnitY, Vector3.One, _builder.Music, Tag.None);
        _builder.AddKeeper(Vector3.Zero);
        for (int i = 0; i < 30; i++)
        {
            _builder.World.Transforms.SetWorld(area, new Vector3(i % 3, 1, 0), Quaternion.Identity);
            _builder.World.Physics.Step(PhysicsManager.StepSeconds);
        }

        long allocated = Allocations.Least(() =>
        {
            for (int i = 0; i < 60; i++)
            {
                _builder.World.Transforms.SetWorld(area, new Vector3(i % 3, 1, 0), Quaternion.Identity);
                _builder.World.Physics.Step(PhysicsManager.StepSeconds);
            }
        });

        allocated.Should().Be(0);
    }
}
