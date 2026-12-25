using System.Diagnostics;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Layers;
using Straylight.Framework.Physics.Shapes;
using Straylight.Framework.Physics.Triggers;

namespace Straylight.Framework.Physics.Tests;

public sealed class PhysicsManagerTests : IDisposable
{
    // Jolt lets resting bodies sink up to its penetration slop, 2 cm, into what holds them.
    private const float Rest = 0.025f;

    private readonly PhysicsManagerTestsBuilder _builder = new PhysicsManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ADynamicBoxFallsOntoTheFloorAndRestsOnIt()
    {
        PhysicsManager physics = _builder.Build();
        _builder.Floor();
        Entity box = _builder.Box(new Vector3(0, 3, 0), BodyKindType.Dynamic);

        _builder.Run(3);

        Vector3 place = _builder.Transforms.GetWorldPosition(box);
        place.Y.Should().BeApproximately(0.5f, Rest);
        place.X.Should().BeApproximately(0, 0.01f);
        physics.IsAwake(box).Should().BeFalse();
    }

    [Fact]
    public void AStepRunsOnlyWhenTheTimeHoldsAWholeOneAndTheRestWaits()
    {
        PhysicsManager physics = _builder.Build();
        Entity box = _builder.Box(new Vector3(0, 3, 0), BodyKindType.Dynamic);

        physics.Step(0.01f);
        physics.Statistics.Steps.Should().Be(0);
        _builder.Transforms.GetWorldPosition(box).Y.Should().Be(3);
        physics.Step(0.01f);

        physics.Statistics.Steps.Should().Be(1);
        _builder.Transforms.GetWorldPosition(box).Y.Should().BeLessThan(3);
        physics.Alpha.Should().BeApproximately((0.02f - PhysicsManager.StepSeconds) / PhysicsManager.StepSeconds, 0.001f);
    }

    [Fact]
    public void ALongFrameRunsAtMostFourStepsAndDropsTheTimeBeyondThem()
    {
        PhysicsManager physics = _builder.Build();
        _builder.Box(new Vector3(0, 3, 0), BodyKindType.Dynamic);

        physics.Step(1);
        physics.Statistics.Steps.Should().Be(PhysicsManager.MaxStepsPerFrame);
        physics.Step(0);

        physics.Statistics.Steps.Should().Be(0);
        physics.Alpha.Should().BeLessThan(1);
    }

    [Fact]
    public void AKinematicBodyIsWhereItWasMovedAfterTheNextStepAndStopsThere()
    {
        PhysicsManager physics = _builder.Build();
        Entity platform = _builder.Box(new Vector3(0, 1, 0), BodyKindType.Kinematic);
        Quaternion turned = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.5f);

        physics.MoveKinematic(platform, new Vector3(0.2f, 1, 0), turned);
        _builder.Run(PhysicsManager.StepSeconds);
        Vector3 arrived = _builder.Transforms.GetWorldPosition(platform);
        _builder.Run(0.5f);

        arrived.X.Should().BeApproximately(0.2f, 0.0001f);
        _builder.Transforms.GetWorldPosition(platform).X.Should().BeApproximately(0.2f, 0.0001f);
        Quaternion rotation = _builder.Transforms.GetWorldRotation(platform);
        MathF.Abs(Quaternion.Dot(rotation, turned)).Should().BeApproximately(1, 0.0001f);
        physics.GetVelocity(platform).Length().Should().BeLessThan(0.0001f);
    }

    [Fact]
    public void AKinematicBodyMovedTwiceBeforeAStepGoesToTheSecondPlace()
    {
        PhysicsManager physics = _builder.Build();
        Entity platform = _builder.Box(new Vector3(0, 1, 0), BodyKindType.Kinematic);

        physics.MoveKinematic(platform, new Vector3(1, 1, 0), Quaternion.Identity);
        physics.MoveKinematic(platform, new Vector3(0, 1, 0.3f), Quaternion.Identity);
        _builder.Run(PhysicsManager.StepSeconds);

        Vector3 place = _builder.Transforms.GetWorldPosition(platform);
        place.X.Should().BeApproximately(0, 0.0001f);
        place.Z.Should().BeApproximately(0.3f, 0.0001f);
    }

    [Fact]
    public void AKinematicBodyPushesADynamicOneOutOfItsWay()
    {
        PhysicsManager physics = _builder.Build();
        _builder.Floor();
        Entity crate = _builder.Box(new Vector3(0, 0.5f, 0), BodyKindType.Dynamic);
        Entity pusher = _builder.Box(new Vector3(-1.5f, 0.5f, 0), BodyKindType.Kinematic);

        for (int frame = 1; frame <= 60; frame++)
        {
            physics.MoveKinematic(pusher, new Vector3(-1.5f + frame * 0.025f, 0.5f, 0), Quaternion.Identity);
            _builder.Run(PhysicsManager.StepSeconds);
        }

        _builder.Transforms.GetWorldPosition(crate).X.Should().BeGreaterThan(0.4f);
    }

    [Fact]
    public void AnImpulseChangesAVelocityByItOverTheMass()
    {
        PhysicsManager physics = _builder.Build();
        Entity box = _builder.Box(new Vector3(0, 3, 0), BodyKindType.Dynamic, new Vector3(0.5f), PhysicsLayerType.Moving, 2);

        physics.AddImpulse(box, new Vector3(4, 0, 0));

        physics.GetVelocity(box).X.Should().BeApproximately(2, 0.0001f);
        physics.IsAwake(box).Should().BeTrue();
    }

    [Fact]
    public void AStaticBodyHasNoVelocityAndTakesNoImpulse()
    {
        PhysicsManager physics = _builder.Build();
        Entity floor = _builder.Floor();

        physics.GetVelocity(floor).Should().Be(Vector3.Zero);
        Action push = () => physics.AddImpulse(floor, Vector3.UnitX);
        Action move = () => physics.SetVelocity(floor, Vector3.UnitX);

        push.Should().Throw<InvalidOperationException>();
        move.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void AnImpulseBesideTheMiddleTurnsTheBodyAsWellAsPushingIt()
    {
        PhysicsManager physics = _builder.Build();
        Entity box = _builder.Box(new Vector3(0, 3, 0), BodyKindType.Dynamic, new Vector3(0.5f), PhysicsLayerType.Moving, 2);

        physics.AddImpulse(box, new Vector3(4, 0, 0), new Vector3(0, 3, 0.5f));

        physics.GetVelocity(box).X.Should().BeApproximately(2, 0.0001f);
        physics.GetAngularVelocity(box).Y.Should().BeGreaterThan(1);
        Vector3 pushed = physics.GetPointVelocity(box, new Vector3(0, 3, 0.5f));
        Vector3 across = physics.GetPointVelocity(box, new Vector3(0, 3, -0.5f));
        pushed.X.Should().BeGreaterThan(2);
        across.X.Should().BeLessThan(2);
    }

    [Fact]
    public void AStaticBodyTakesNoImpulseAtAPointAndNoneOfItsPointsMove()
    {
        PhysicsManager physics = _builder.Build();
        Entity floor = _builder.Floor();
        Action push = () => physics.AddImpulse(floor, Vector3.UnitX, Vector3.Zero);

        push.Should().Throw<InvalidOperationException>();
        physics.GetPointVelocity(floor, Vector3.One).Should().Be(Vector3.Zero);
    }

    [Fact]
    public void ASleepingBodyIsWokenAndAStaticOneIsLeftAsItIs()
    {
        PhysicsManager physics = _builder.Build();
        Entity floor = _builder.Floor();
        Entity box = _builder.Box(new Vector3(0, 0.5f, 0), BodyKindType.Dynamic);
        _builder.Run(2);
        physics.IsAwake(box).Should().BeFalse();

        physics.Wake(box);
        physics.Wake(floor);

        physics.IsAwake(box).Should().BeTrue();
        physics.IsAwake(floor).Should().BeFalse();
    }

    [Fact]
    public void ABodyWithItsMassLowAndToOneSideRightsItselfAboutIt()
    {
        PhysicsManager physics = _builder.Build();
        _builder.Floor();
        Entity weighted = _builder.Place(new Vector3(0, 1.2f, 0), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.6f), Entity.None);
        BodyDescription description = BodyDescription.Of(BodyKindType.Dynamic, physics.Shapes.AddSphere(1));
        description.CenterOfMass = new Vector3(0, -0.6f, 0);
        description.AngularDamping = 2;
        physics.AddBody(weighted, description);

        _builder.Run(8);

        Vector3 up = Vector3.Transform(Vector3.UnitY, _builder.Transforms.GetWorldRotation(weighted));
        up.Y.Should().BeGreaterThan(0.99f);
        _builder.Transforms.GetWorldPosition(weighted).Y.Should().BeApproximately(1, Rest);
        physics.GetDescription(weighted).CenterOfMass.Should().Be(description.CenterOfMass);
    }

    [Fact]
    public void DampingSlowsABodyThatNothingTouches()
    {
        PhysicsManager physics = _builder.Build();
        Entity free = _builder.Place(new Vector3(0, 50, 0));
        Entity thick = _builder.Place(new Vector3(10, 50, 0));
        ShapeHandle shape = physics.Shapes.AddSphere(0.5f);
        BodyDescription description = BodyDescription.Of(BodyKindType.Dynamic, shape);
        description.LinearDamping = 0;
        physics.AddBody(free, description);
        description.LinearDamping = 2;
        physics.AddBody(thick, description);
        physics.SetVelocity(free, new Vector3(0, 0, 10));
        physics.SetVelocity(thick, new Vector3(0, 0, 10));

        _builder.Run(1);

        physics.GetVelocity(free).Z.Should().BeApproximately(10, 0.001f);
        physics.GetVelocity(thick).Z.Should().BeLessThan(2);
        physics.GetDescription(thick).LinearDamping.Should().Be(2);
    }

    [Fact]
    public void AVelocitySetIsTheVelocityRead()
    {
        PhysicsManager physics = _builder.Build();
        Entity ball = _builder.Ball(new Vector3(0, 3, 0), 0.25f);

        physics.SetVelocity(ball, new Vector3(1, 2, 3));
        physics.SetAngularVelocity(ball, new Vector3(0, 4, 0));

        physics.GetVelocity(ball).Should().Be(new Vector3(1, 2, 3));
        physics.GetAngularVelocity(ball).Y.Should().BeApproximately(4, 0.0001f);
    }

    [Fact]
    public void ABodyUnderAParentIsWrittenInItsParentsSpace()
    {
        _builder.Build();
        _builder.Floor();
        Quaternion quarter = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);
        Entity cart = _builder.Place(new Vector3(10, 0, 0), quarter, Entity.None);
        Entity crate = _builder.Place(new Vector3(0, 3, 0), Quaternion.Identity, cart);
        ShapeHandle shape = _builder.Physics.Shapes.AddBox(new Vector3(0.5f));
        _builder.Physics.AddBody(crate, BodyDescription.Of(BodyKindType.Dynamic, shape));

        _builder.Run(3);

        Vector3 world = _builder.Transforms.GetWorldPosition(crate);
        world.X.Should().BeApproximately(10, 0.01f);
        world.Y.Should().BeApproximately(0.5f, Rest);
        Transform local = _builder.Transforms.GetLocal(crate);
        local.Position.Y.Should().BeApproximately(0.5f, Rest);
        local.Position.X.Should().BeApproximately(0, 0.01f);
    }

    [Fact]
    public void DebrisFallsThroughMovingBodiesButNotThroughTheFloor()
    {
        _builder.Build();
        _builder.Floor();
        Entity crate = _builder.Box(new Vector3(0, 0.5f, 0), BodyKindType.Dynamic);
        Entity rubble = _builder.Box(new Vector3(0, 3, 0), BodyKindType.Dynamic, new Vector3(0.2f), PhysicsLayerType.Debris, 0);

        _builder.Run(3);

        _builder.Transforms.GetWorldPosition(rubble).Y.Should().BeApproximately(0.2f, Rest);
        _builder.Transforms.GetWorldPosition(crate).Y.Should().BeApproximately(0.5f, Rest);
    }

    [Fact]
    public void ABodyPutOnTheDebrisLayerStopsMeetingMovingBodies()
    {
        PhysicsManager physics = _builder.Build();
        _builder.Floor();
        _builder.Box(new Vector3(0, 0.5f, 0), BodyKindType.Dynamic);
        Entity ball = _builder.Ball(new Vector3(0, 3, 0), 0.25f);

        physics.SetLayer(ball, PhysicsLayerType.Debris);
        _builder.Run(3);

        physics.GetLayer(ball).Should().Be(PhysicsLayerType.Debris);
        _builder.Transforms.GetWorldPosition(ball).Y.Should().BeApproximately(0.25f, Rest);
    }

    [Fact]
    public void RemovingABodyLetsWhatRestedOnItFall()
    {
        PhysicsManager physics = _builder.Build();
        _builder.Floor();
        Entity lower = _builder.Box(new Vector3(0, 0.5f, 0), BodyKindType.Dynamic);
        Entity upper = _builder.Box(new Vector3(0, 1.5f, 0), BodyKindType.Dynamic);
        _builder.Run(2);

        physics.RemoveBody(lower);
        _builder.Run(2);

        physics.HasBody(lower).Should().BeFalse();
        physics.BodyCount.Should().Be(2);
        _builder.Transforms.GetWorldPosition(upper).Y.Should().BeApproximately(0.5f, Rest);
    }

    [Fact]
    public void DestroyedEntitiesLoseTheirBodiesAndTheRowsMovedKeepTheirs()
    {
        PhysicsManager physics = _builder.Build();
        _builder.Floor();
        Entity first = _builder.Box(new Vector3(-2, 2, 0), BodyKindType.Dynamic);
        Entity second = _builder.Box(new Vector3(2, 2, 0), BodyKindType.Dynamic);

        _builder.Entities.Destroy(first);
        physics.RemoveDestroyed(_builder.Entities.Destroyed);
        _builder.Run(2);

        physics.HasBody(first).Should().BeFalse();
        physics.HasBody(second).Should().BeTrue();
        _builder.Transforms.GetWorldPosition(second).Y.Should().BeApproximately(0.5f, Rest);
        _builder.Transforms.GetWorldPosition(second).X.Should().BeApproximately(2, 0.01f);
    }

    [Fact]
    public void ABodyIsDrawnBetweenItsPlacesBeforeAndAfterTheLastStep()
    {
        PhysicsManager physics = _builder.Build();
        Entity box = _builder.Box(new Vector3(0, 3, 0), BodyKindType.Dynamic);
        _builder.Run(0.5f);
        Vector3 before = _builder.Transforms.GetWorldPosition(box);

        physics.Step(PhysicsManager.StepSeconds * 1.5f);
        Vector3 after = _builder.Transforms.GetWorldPosition(box);
        physics.GetDrawnPlace(box, out Vector3 drawn, out Quaternion _);

        physics.Alpha.Should().BeApproximately(0.5f, 0.001f);
        drawn.Y.Should().BeApproximately((before.Y + after.Y) / 2, 0.0001f);
    }

    [Fact]
    public void ABodyThatStoppedMovingIsDrawnWhereItIs()
    {
        PhysicsManager physics = _builder.Build();
        _builder.Floor();
        Entity box = _builder.Box(new Vector3(0, 0.5f, 0), BodyKindType.Dynamic);
        _builder.Run(3);

        physics.Step(PhysicsManager.StepSeconds * 1.5f);
        physics.GetDrawnPlace(box, out Vector3 drawn, out Quaternion _);

        drawn.Should().Be(_builder.Transforms.GetWorldPosition(box));
    }

    [Fact]
    public void SettingAPlacePutsTheBodyAndItsTransformThere()
    {
        PhysicsManager physics = _builder.Build();
        _builder.Floor();
        Entity box = _builder.Box(new Vector3(0, 0.5f, 0), BodyKindType.Dynamic);

        physics.SetPlace(box, new Vector3(5, 2, 0), Quaternion.Identity);

        _builder.Transforms.GetWorldPosition(box).Should().Be(new Vector3(5, 2, 0));
        _builder.Run(2);
        _builder.Transforms.GetWorldPosition(box).X.Should().BeApproximately(5, 0.01f);
        _builder.Transforms.GetWorldPosition(box).Y.Should().BeApproximately(0.5f, Rest);
    }

    [Fact]
    public void TheSameDropEndsTheSameEveryTime()
    {
        Vector3 first = DropPile(_builder);
        using PhysicsManagerTestsBuilder again = new PhysicsManagerTestsBuilder();

        Vector3 second = DropPile(again);

        second.Should().Be(first);
    }

    [Fact]
    public void ManyAwakeBodiesStepOnTheEnginesWorkers()
    {
        PhysicsManager physics = _builder.WithWorkers(2).Build();
        _builder.Floor();
        List<Entity> boxes = new List<Entity>();
        for (int i = 0; i < PhysicsManager.ParallelBodies + 88; i++)
        {
            int x = i % 24;
            int z = i / 24;
            boxes.Add(_builder.Box(new Vector3(x * 1.2f - 14, 1 + (i % 3) * 0.1f, z * 1.2f - 14), BodyKindType.Dynamic, new Vector3(0.4f), PhysicsLayerType.Moving, 0));
        }

        physics.Step(PhysicsManager.StepSeconds);
        bool parallel = physics.Statistics.Parallel;
        _builder.Run(2);

        parallel.Should().BeTrue();
        foreach (Entity box in boxes)
        {
            _builder.Transforms.GetWorldPosition(box).Y.Should().BeApproximately(0.4f, 0.03f);
        }
    }

    [Fact]
    public void FewAwakeBodiesStepOnTheCaller()
    {
        PhysicsManager physics = _builder.WithWorkers(2).Build();
        _builder.Box(new Vector3(0, 3, 0), BodyKindType.Dynamic);

        physics.Step(PhysicsManager.StepSeconds);

        physics.Statistics.Parallel.Should().BeFalse();
        physics.Statistics.Awake.Should().Be(1);
    }

    [Fact]
    public void ARayHitsTheFloorWithItsPointNormalAndDistance()
    {
        PhysicsManager physics = _builder.Build();
        Entity floor = _builder.Floor();
        Ray ray = new Ray(new Vector3(1, 5, 2), -Vector3.UnitY);

        bool found = physics.Raycast(ray, 10, LayerMask.All, out RayHit hit);

        found.Should().BeTrue();
        hit.Entity.Should().Be(floor);
        hit.Distance.Should().BeApproximately(5, 0.001f);
        hit.Point.Y.Should().BeApproximately(0, 0.001f);
        hit.Normal.Y.Should().BeApproximately(1, 0.001f);
    }

    [Fact]
    public void ARaySeesOnlyTheLayersOfItsMaskAndOnlyAsFarAsItReaches()
    {
        PhysicsManager physics = _builder.Build();
        _builder.Floor();
        Ray ray = new Ray(new Vector3(0, 5, 0), -Vector3.UnitY);

        bool moving = physics.Raycast(ray, 10, LayerMask.Of(PhysicsLayerType.Moving), out RayHit _);
        bool short_ = physics.Raycast(ray, 4, LayerMask.All, out RayHit _);

        moving.Should().BeFalse();
        short_.Should().BeFalse();
    }

    [Fact]
    public void ARayMakesNothingEvenAfterACollectionOfWhatNobodyHolds()
    {
        PhysicsManager physics = _builder.Build();
        _builder.Floor();
        Ray ray = new Ray(new Vector3(0, 5, 0), -Vector3.UnitY);
        physics.Raycast(ray, 10, LayerMask.All, out RayHit _);
        bool found = false;
        RayHit hit = default;

        long made = Allocations.Least(() => found = physics.Raycast(ray, 10, LayerMask.All, out hit));

        found.Should().BeTrue();
        hit.Normal.Y.Should().BeApproximately(1, 0.001f);
        made.Should().Be(0);
    }

    [Fact]
    public void RaycastAllGivesEveryHitNearestFirst()
    {
        PhysicsManager physics = _builder.Build();
        Entity near = _builder.Box(new Vector3(2, 0, 0), BodyKindType.Static);
        Entity far = _builder.Box(new Vector3(5, 0, 0), BodyKindType.Static);
        Ray ray = new Ray(Vector3.Zero, Vector3.UnitX);
        Span<RayHit> hits = stackalloc RayHit[4];

        int count = physics.RaycastAll(ray, 10, LayerMask.All, hits);

        count.Should().Be(2);
        hits[0].Entity.Should().Be(near);
        hits[0].Distance.Should().BeApproximately(1.5f, 0.001f);
        hits[1].Entity.Should().Be(far);
        hits[1].Distance.Should().BeApproximately(4.5f, 0.001f);
    }

    [Fact]
    public void ASphereCastMeetsWhatARayPassesBy()
    {
        PhysicsManager physics = _builder.Build();
        Entity post = _builder.Box(new Vector3(5, 0, 0.8f), BodyKindType.Static);
        Ray ray = new Ray(Vector3.Zero, Vector3.UnitX);

        bool rayHit = physics.Raycast(ray, 10, LayerMask.All, out RayHit _);
        bool found = physics.SphereCast(ray, 0.5f, 10, LayerMask.All, out RayHit hit);

        rayHit.Should().BeFalse();
        found.Should().BeTrue();
        hit.Entity.Should().Be(post);
        hit.Distance.Should().BeGreaterThan(3.5f).And.BeLessThan(4.5f);
        hit.Normal.X.Should().BeLessThan(0);
    }

    [Fact]
    public void AnOverlapFindsEachBodyInTheBoxOnce()
    {
        PhysicsManager physics = _builder.Build();
        Entity floor = _builder.Floor();
        Entity crate = _builder.Box(new Vector3(0, 0.5f, 0), BodyKindType.Dynamic);
        _builder.Box(new Vector3(10, 0.5f, 0), BodyKindType.Dynamic);
        Span<Entity> found = stackalloc Entity[8];

        int count = physics.Overlap(new Bounds(new Vector3(-1, 0.1f, -1), new Vector3(1, 1, 1)), LayerMask.All, found);
        int moving = physics.Overlap(new Bounds(new Vector3(-1, 0.1f, -1), new Vector3(1, 1, 1)), LayerMask.Of(PhysicsLayerType.Moving), found.Slice(4));

        count.Should().Be(1);
        found[0].Should().Be(crate);
        moving.Should().Be(1);
        physics.Overlap(new Bounds(new Vector3(-1, -0.2f, -1), new Vector3(1, 0.2f, 1)), LayerMask.Of(PhysicsLayerType.Static), found).Should().Be(1);
        found[0].Should().Be(floor);
    }

    [Fact]
    public void AnOverlapLeavesOutABodyWhoseBoundsAloneAreInTheBox()
    {
        PhysicsManager physics = _builder.Build();
        Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 4);
        Entity bar = _builder.Place(new Vector3(0, 5, 0), turn, Entity.None);
        ShapeHandle shape = physics.Shapes.AddBox(new Vector3(4, 1, 0.2f));
        BodyDescription description = BodyDescription.Of(BodyKindType.Static, shape);
        physics.AddBody(bar, description);
        Entity[] found = new Entity[4];

        // The bar runs from the corner at -x, +z to the one at +x, -z.
        physics.Overlap(new Bounds(new Vector3(0.8f, 4.8f, 0.8f), new Vector3(1.2f, 5.2f, 1.2f)), LayerMask.All, found).Should().Be(0);
        physics.Overlap(new Bounds(new Vector3(0.8f, 4.8f, -1.2f), new Vector3(1.2f, 5.2f, -0.8f)), LayerMask.All, found).Should().Be(1);
        found[0].Should().Be(bar);
    }

    [Fact]
    public void AnOverlapWithAWideGroundCostsNoMoreThanItsFirstTouch()
    {
        PhysicsManager physics = _builder.Build();
        ShapeHandle field = physics.Shapes.AddHeightField(new float[257 * 257], 257, 0.5f);
        Entity ground = _builder.Place(new Vector3(-64, 5, -64));
        physics.AddBody(ground, BodyDescription.Of(BodyKindType.Static, field));
        Entity[] found = new Entity[4];
        double least = double.MaxValue;

        for (int i = 0; i < 5; i++)
        {
            long start = Stopwatch.GetTimestamp();
            int count = physics.Overlap(new Bounds(new Vector3(-64, 2, -64), new Vector3(64, 6, 64)), LayerMask.All, found);
            least = Math.Min(least, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            count.Should().Be(1);
        }

        found[0].Should().Be(ground);
        least.Should().BeLessThan(5, "it is met once, not for each of its 131,072 triangles");
    }

    [Fact]
    public void ABoxLandingOnTheFloorBeginsOneContactWithTheSpeedItHit()
    {
        _builder.Build();
        Entity floor = _builder.Floor();
        Entity box = _builder.Box(new Vector3(0, 3, 0), BodyKindType.Dynamic);

        List<ContactEvent> heard = _builder.RunAndListen(3);

        heard.Should().HaveCount(1);
        ContactEvent landed = heard[0];
        landed.Began.Should().BeTrue();
        new[] { landed.A, landed.B }.Should().BeEquivalentTo(new[] { box, floor });
        MathF.Abs(landed.Normal.Y).Should().BeApproximately(1, 0.01f);
        landed.Speed.Should().BeGreaterThan(5);
        landed.Point.Y.Should().BeApproximately(0, 0.1f);
    }

    [Fact]
    public void LiftingABoxOffTheFloorEndsTheContact()
    {
        PhysicsManager physics = _builder.Build();
        _builder.Floor();
        Entity box = _builder.Box(new Vector3(0, 0.5f, 0), BodyKindType.Dynamic);
        _builder.Run(1);

        physics.SetPlace(box, new Vector3(0, 5, 0), Quaternion.Identity);
        List<ContactEvent> heard = _builder.RunAndListen(0.2f);

        heard.Should().ContainSingle(contact => !contact.Began && (contact.A == box || contact.B == box));
    }

    [Fact]
    public void ABoxAsleepOnTheFloorStillTouchesItAndWokenByAPushGoesOnTouching()
    {
        PhysicsManager physics = _builder.Build();
        _builder.Floor();
        Entity box = _builder.Box(new Vector3(0, 0.5f, 0), BodyKindType.Dynamic);
        List<ContactEvent> resting = _builder.RunAndListen(2);
        bool slept = !physics.IsAwake(box);

        physics.AddImpulse(box, new Vector3(3000, 0, 0));
        List<ContactEvent> pushed = _builder.RunAndListen(1);

        slept.Should().BeTrue();
        resting.Should().ContainSingle(contact => contact.Began);
        pushed.Should().BeEmpty();
        _builder.Transforms.GetWorldPosition(box).X.Should().BeGreaterThan(0.05f);
    }

    [Fact]
    public void ABoxOnTwoTrianglesBeginsOnce()
    {
        PhysicsManager physics = _builder.Build();
        Entity ground = _builder.Place(Vector3.Zero);
        Vector3[] corners = { new Vector3(-5, 0, -5), new Vector3(5, 0, -5), new Vector3(5, 0, 5), new Vector3(-5, 0, 5) };
        int[] indices = { 0, 2, 1, 0, 3, 2 };
        ShapeHandle shape = physics.Shapes.AddTriangles(corners, indices);
        physics.AddBody(ground, BodyDescription.Of(BodyKindType.Static, shape));
        _builder.Box(new Vector3(0, 2, 0), BodyKindType.Dynamic);

        List<ContactEvent> heard = _builder.RunAndListen(3);

        heard.Should().ContainSingle();
        heard[0].Began.Should().BeTrue();
    }

    [Fact]
    public void RemovingABodyEndsItsContactsInTheNextStep()
    {
        PhysicsManager physics = _builder.Build();
        _builder.Floor();
        Entity box = _builder.Box(new Vector3(0, 0.5f, 0), BodyKindType.Dynamic);
        _builder.Run(1);

        physics.RemoveBody(box);
        List<ContactEvent> heard = _builder.RunAndListen(PhysicsManager.StepSeconds);

        heard.Should().ContainSingle(contact => !contact.Began && (contact.A == box || contact.B == box));
    }

    private static Vector3 DropPile(PhysicsManagerTestsBuilder builder)
    {
        builder.Build();
        builder.Floor();
        Entity top = Entity.None;
        for (int i = 0; i < 6; i++)
        {
            top = builder.Box(new Vector3(i * 0.15f, 0.5f + i * 1.05f, i * 0.1f), BodyKindType.Dynamic);
        }

        builder.Run(4);
        return builder.Transforms.GetWorldPosition(top);
    }

    [Fact]
    public void AnAskThatIsNoNumberLeavesTheBodyAsItWasAndIsToldOnce()
    {
        using PhysicsManagerTestsBuilder builder = new PhysicsManagerTestsBuilder();
        PhysicsManager physics = builder.Build();
        builder.Floor();
        Entity crate = builder.Box(new Vector3(0, 0.5f, 0), BodyKindType.Dynamic);
        Entity cart = builder.Box(new Vector3(4, 0.5f, 0), BodyKindType.Kinematic);
        builder.Run(0.5f);
        Vector3 nothing = new Vector3(0, float.NaN, 0);

        physics.SetVelocity(crate, nothing);
        physics.SetAngularVelocity(crate, nothing);
        physics.AddImpulse(crate, new Vector3(float.PositiveInfinity, 0, 0));
        physics.SetPlace(crate, nothing, Quaternion.Identity);
        physics.SetPlace(crate, Vector3.UnitY, new Quaternion(0, 0, 0, 0));
        physics.MoveKinematic(cart, new Vector3(1e30f, 0, 0), Quaternion.Identity);
        physics.MoveKinematic(cart, Vector3.One, new Quaternion(0, 0, 0, float.NaN));
        builder.Run(0.5f);

        builder.Transforms.GetWorldPosition(crate).Y.Should().BeApproximately(0.5f, 0.05f);
        builder.Transforms.GetWorldPosition(cart).X.Should().Be(4);
        Enumerable.Range(0, builder.Output.Count).Count(line => builder.Output.GetText(line).Contains("no number")).Should().Be(1);
    }

    [Theory]
    [InlineData(-1f, 0.5f, 0f)]
    [InlineData(float.NaN, 0.5f, 0f)]
    [InlineData(1e30f, 0.5f, 0f)]
    [InlineData(1f, -1f, 0f)]
    [InlineData(1f, 0.5f, 1e30f)]
    public void ABodyOfNumbersThatMakeNoBodyIsRefused(float mass, float friction, float restitution)
    {
        using PhysicsManagerTestsBuilder builder = new PhysicsManagerTestsBuilder();
        PhysicsManager physics = builder.Build();
        Entity entity = builder.Place(Vector3.Zero);
        BodyDescription description = BodyDescription.Of(BodyKindType.Dynamic, physics.Shapes.AddBox(Vector3.One));
        description.Mass = mass;
        description.Friction = friction;
        description.Restitution = restitution;

        Action add = () => physics.AddBody(entity, description);

        add.Should().Throw<ArgumentException>();
        physics.HasBody(entity).Should().BeFalse();
    }

    [Fact]
    public void ARayWithNoEndAndABoxWithNoneReachWhatIsThere()
    {
        using PhysicsManagerTestsBuilder builder = new PhysicsManagerTestsBuilder();
        PhysicsManager physics = builder.Build();
        Entity floor = builder.Floor();
        Ray down = new Ray(new Vector3(0, 5, 0), -Vector3.UnitY);
        Entity[] found = new Entity[4];

        physics.Raycast(in down, float.PositiveInfinity, LayerMask.All, out RayHit hit).Should().BeTrue();
        physics.SphereCast(in down, 0.1f, float.PositiveInfinity, LayerMask.All, out RayHit ball).Should().BeTrue();
        physics.SphereCast(in down, 0, 100, LayerMask.All, out RayHit point).Should().BeTrue();
        physics.Overlap(new Bounds(new Vector3(-1e30f), new Vector3(1e30f)), LayerMask.All, found).Should().Be(1);
        physics.Raycast(in down, float.NaN, LayerMask.All, out _).Should().BeFalse();

        hit.Entity.Should().Be(floor);
        hit.Distance.Should().BeApproximately(5, 0.02f);
        ball.Distance.Should().BeApproximately(4.9f, 0.05f);
        point.Distance.Should().BeApproximately(5, 0.02f);
        found[0].Should().Be(floor);
    }

    [Fact]
    public void TheNearestPointIsOnTheTurnedBoxOfTheBodyAndTheEntitysPlaceWithoutOne()
    {
        PhysicsManager physics = _builder.Build();
        Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);
        Entity bar = _builder.Place(new Vector3(0, 0, 5), turn, Entity.None);
        ShapeHandle shape = physics.Shapes.AddBox(new Vector3(4, 1, 0.5f));
        BodyDescription description = BodyDescription.Of(BodyKindType.Static, shape);
        physics.AddBody(bar, description);
        Entity bare = _builder.Place(new Vector3(7, 0, 0));

        Vector3 near = physics.GetNearestPoint(bar, Vector3.Zero);
        Vector3 inside = physics.GetNearestPoint(bar, new Vector3(0.2f, 0, 3));
        Vector3 place = physics.GetNearestPoint(bare, Vector3.Zero);

        Vector3.Distance(near, new Vector3(0, 0, 1)).Should().BeLessThan(0.001f);
        Vector3.Distance(inside, new Vector3(0.2f, 0, 3)).Should().BeLessThan(0.001f);
        place.Should().Be(new Vector3(7, 0, 0));
    }

    [Fact]
    public void ABodyThatIsNotStaticCarriesWhatHangsOnIt()
    {
        PhysicsManager physics = _builder.Build();
        TransformManager transforms = _builder.Transforms;
        Entity wall = _builder.Box(new Vector3(0, 3, 0), BodyKindType.Static);
        Entity gate = _builder.Box(new Vector3(5, 3, 0), BodyKindType.Kinematic);
        Entity crate = _builder.Box(new Vector3(9, 3, 0), BodyKindType.Dynamic);
        Entity label = _builder.Place(Vector3.UnitY, Quaternion.Identity, crate);

        Entity onWall = transforms.GetCarrier(wall);
        Entity onGate = transforms.GetCarrier(gate);
        Entity onCrate = transforms.GetCarrier(label);
        physics.RemoveBody(crate);

        onWall.Should().Be(Entity.None);
        onGate.Should().Be(gate);
        onCrate.Should().Be(crate);
        transforms.GetCarrier(label).Should().Be(Entity.None);
    }
}
