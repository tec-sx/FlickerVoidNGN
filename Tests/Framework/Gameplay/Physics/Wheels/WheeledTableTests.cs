using System.Diagnostics;
using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Layers;
using Straylight.Framework.Physics.Shapes;
using Straylight.Framework.Physics.Wheels;
using Straylight.Tests;

namespace Straylight.Framework.Physics.Tests.Wheels;

public sealed class WheeledTableTests : IDisposable
{
    private readonly WheeledTableTestsBuilder _builder = new WheeledTableTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ABodyOnWheelsRestsWhereItWasDrawnAndSleepsWithinASecond()
    {
        _builder.Build();
        Entity car = _builder.Car(Vector3.Zero);

        _builder.Run(1);

        Vector3.Distance(_builder.Place(car), Vector3.Zero).Should().BeLessThan(0.002f);
        _builder.Physics.IsAwake(car).Should().BeFalse();
    }

    [Fact]
    public void EachSpringCarriesItsShareSoABodyHeavierInFrontStillRestsLevel()
    {
        _builder.Build();
        Entity car = _builder.Car(Vector3.Zero, Quaternion.Identity, new Vector3(0, 0.5f, 0.3f));

        _builder.Run(1);

        _builder.Lean(car).Should().BeLessThan(0.2f);
        _builder.Place(car).Y.Should().BeApproximately(0, 0.002f);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void ItDrivesTheWayItFacesAndBackAndTurnsToItsRight(int way)
    {
        WheeledTable wheels = _builder.Build();
        Entity car = _builder.Car(Vector3.Zero);
        _builder.Run(1);

        wheels.SetInput(car, way, 0, 0, 0);
        _builder.Run(2);
        float straight = _builder.Place(car).X;
        float speed = wheels.GetSpeed(car);
        wheels.SetInput(car, way, 1, 0, 0);
        _builder.Run(1);

        (_builder.Place(car).Z * way).Should().BeGreaterThan(3);
        (speed * way).Should().BeGreaterThan(3);
        straight.Should().BeApproximately(0, 0.05f);
        (_builder.Forward(car).X * way).Should().BeLessThan(-0.2f);
    }

    [Fact]
    public void ItReachesFiftyKilometresAnHourInAboutFiveSecondsAndStopsWithinFourteenMetres()
    {
        _builder.Build();
        Entity car = _builder.Car(Vector3.Zero);
        _builder.Run(1);

        float seconds = _builder.RunUpTo(car, 50 / 3.6f);
        float metres = _builder.Stop(car);

        seconds.Should().BeInRange(4.4f, 6);
        metres.Should().BeInRange(8, 14);
        _builder.Lean(car).Should().BeLessThan(3);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    public void TheHandBrakeHoldsItOnASlopeOfTwentyInAHundred(float degreesAcross)
    {
        WheeledTable wheels = _builder.Build(0.2f);
        Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, float.DegreesToRadians(degreesAcross));
        Entity car = _builder.Car(Vector3.Zero, WheeledTableTestsBuilder.Slope(0.2f) * turn, new Vector3(0, 0.5f, 0));
        wheels.SetInput(car, 0, 0, 1, 1);
        _builder.Run(1);
        Vector3 from = _builder.Place(car);

        _builder.Run(30);

        Vector3.Distance(_builder.Place(car), from).Should().BeLessThan(0.02f);
        _builder.Physics.IsAwake(car).Should().BeFalse();
    }

    [Fact]
    public void ItClimbsASlopeOfTwentyInAHundredFromRest()
    {
        WheeledTable wheels = _builder.Build(0.2f);
        Entity car = _builder.Car(Vector3.Zero, WheeledTableTestsBuilder.Slope(0.2f), new Vector3(0, 0.5f, 0));
        wheels.SetInput(car, 0, 0, 1, 1);
        _builder.Run(1);

        wheels.SetInput(car, 1, 0, 0, 0);
        _builder.Run(8);

        _builder.Place(car).Length().Should().BeGreaterThan(30);
    }

    [Fact]
    public void AStrongSlowEngineGivesItsPullOnAHillWithBothWheelsOfItsAxle()
    {
        WheeledTable wheels = _builder.Build(0.2f);
        WheeledDescription description = WheeledTableTestsBuilder.CarDescription();
        description.Torque = 1100;
        description.IdleRpm = 200;
        description.RedlineRpm = 800;
        Entity car = _builder.Car(Vector3.Zero, WheeledTableTestsBuilder.Slope(0.2f), new Vector3(0, 0.5f, 0), in description);
        WheelState[] states = new WheelState[4];
        float apart = 0;
        _builder.Run(1);

        for (int i = 0; i < 180; i++)
        {
            wheels.SetInput(car, 1, 0, 0, 0);
            _builder.Step();
            wheels.GetWheels(car, states);
            apart = MathF.Max(apart, MathF.Abs(states[0].SpinSpeed - states[1].SpinSpeed) * WheeledTableTestsBuilder.Radius);
        }

        // The pull is the torque times the redline over the speed it is reached at; the slope takes 0.196 g of it.
        float pull = 1100 * 800 * MathF.PI / 30 / (description.TopSpeed * 1.1f);
        float gathers = (pull / WheeledTableTestsBuilder.CarMass) - (0.196f * 9.81f);
        wheels.GetSpeed(car).Should().BeInRange(gathers * 3 * 0.75f, gathers * 3);
        apart.Should().BeLessThan(3, "neither turns while the other stands");
    }

    [Fact]
    public void InputWakesARestingBody()
    {
        WheeledTable wheels = _builder.Build();
        Entity car = _builder.Car(Vector3.Zero);
        _builder.Run(1);
        wheels.IsResting(car).Should().BeTrue();

        wheels.SetInput(car, 0.5f, 0, 0, 0);

        wheels.IsResting(car).Should().BeFalse();
        _builder.Run(1);
        wheels.GetSpeed(car).Should().BeGreaterThan(0.5f);
        wheels.Awake.ToArray().Should().Equal(car);
    }

    [Fact]
    public void TheSameInputAskedForAgainLetsAParkedBodySleep()
    {
        WheeledTable wheels = _builder.Build();
        Entity car = _builder.Car(Vector3.Zero);

        for (int i = 0; i < 60; i++)
        {
            wheels.SetInput(car, 0, 0, 1, 1);
            _builder.Step();
        }

        wheels.IsResting(car).Should().BeTrue();
    }

    [Fact]
    public void ADrivenBodyBrakedToAStandSleepsWithinTwoSecondsThoughItsEngineStillTurned()
    {
        WheeledTable wheels = _builder.Build();
        Entity car = _builder.Car(Vector3.Zero);
        _builder.RunUpTo(car, 10);

        wheels.SetInput(car, 0, 0, 1, 1);
        while (MathF.Abs(wheels.GetSpeed(car)) > 0.2f)
        {
            _builder.Run(0.1f);
        }

        _builder.Run(2);

        wheels.IsResting(car).Should().BeTrue();
    }

    [Fact]
    public void HalfTheGripStopsItInMoreThanAThirdMoreRoad()
    {
        WheeledTable wheels = _builder.Build();
        Entity dry = _builder.Car(Vector3.Zero);
        Entity wet = _builder.Car(new Vector3(20, 0, 0));
        _builder.Run(1);
        _builder.RunUpTo(dry, 12);
        float dryMetres = _builder.Stop(dry);

        _builder.RunUpTo(wet, 12);
        wheels.SetGrip(wet, 0.5f);
        float wetMetres = _builder.Stop(wet);

        wetMetres.Should().BeGreaterThan(dryMetres * 1.33f);
    }

    [Fact]
    public void AtRestTheWheelsCarryTheWeightAndTouchTheGround()
    {
        WheeledTable wheels = _builder.Build();
        Entity car = _builder.Car(Vector3.Zero);
        _builder.Run(1);
        WheelState[] states = new WheelState[4];

        wheels.GetWheels(car, states);

        float load = 0;
        foreach (WheelState state in states)
        {
            state.HasContact.Should().BeTrue();
            state.Ground.Should().Be(_builder.Ground);
            state.ContactPoint.Y.Should().BeApproximately(0, 0.01f);
            state.ContactNormal.Y.Should().BeApproximately(1, 0.001f);
            state.Position.Y.Should().BeApproximately(WheeledTableTestsBuilder.Radius, 0.002f);
            load += state.Load;
        }

        states[0].Position.X.Should().BeApproximately(0.7f, 0.001f);
        states[1].Position.X.Should().BeApproximately(-0.7f, 0.001f);
        load.Should().BeApproximately(WheeledTableTestsBuilder.CarMass * 9.81f, WheeledTableTestsBuilder.CarMass * 0.5f);
    }

    [Fact]
    public void RollingWheelsTurnWithTheRoadAndLockedOnesSlide()
    {
        WheeledTable wheels = _builder.Build();
        Entity car = _builder.Car(Vector3.Zero);
        _builder.Run(1);
        _builder.RunUpTo(car, 10);
        WheelState[] states = new WheelState[4];

        wheels.SetInput(car, 0, 0, 0, 0);
        _builder.Run(0.5f);
        wheels.GetWheels(car, states);
        float rolling = states[2].SpinSpeed * WheeledTableTestsBuilder.Radius;
        float rollingSlip = MathF.Abs(states[2].SlipAlong);
        float speed = wheels.GetSpeed(car);
        wheels.SetInput(car, 0, 0, 0, 1);
        _builder.Run(0.3f);
        wheels.GetWheels(car, states);

        rolling.Should().BeApproximately(speed, 0.2f);
        rollingSlip.Should().BeLessThan(0.3f);
        states[2].SlipAlong.Should().BeLessThan(-2);
        MathF.Abs(states[2].SlipAcross).Should().BeLessThan(0.3f);
    }

    [Fact]
    public void ASteeredWheelIsTurnedAboutItsAxisAndRolledAboutItsAxle()
    {
        WheeledTable wheels = _builder.Build();
        Entity car = _builder.Car(Vector3.Zero);
        wheels.SetInput(car, 0, 1, 0, 0);
        _builder.Step();
        _builder.Step();
        WheelState[] states = new WheelState[4];

        wheels.GetWheels(car, states);

        Vector3 axle = Vector3.Transform(Vector3.UnitX, states[0].Rotation);
        Vector3 rear = Vector3.Transform(Vector3.UnitX, states[2].Rotation);
        axle.X.Should().BeApproximately(MathF.Cos(float.DegreesToRadians(35)), 0.01f);
        axle.Z.Should().BeApproximately(MathF.Sin(float.DegreesToRadians(35)), 0.01f);
        rear.X.Should().BeApproximately(1, 0.001f);
    }

    // Jolt's bar is not in newtons a metre, so the table converts it: a new package that changes its unit fails here.
    [Theory]
    [InlineData(0)]
    [InlineData(5000)]
    [InlineData(20000)]
    public void UnderOneGSidewaysItLeansAsFarAsItsSpringsAndItsBarSay(float bar)
    {
        _builder.Build();
        PhysicsManager physics = _builder.Physics;
        WheeledDescription description = WheeledTableTestsBuilder.CarDescription();
        description.AntiRoll = bar;
        Entity car = _builder.Car(Vector3.Zero, in description);
        float stiff = 0;
        foreach (WheelDescription wheel in WheeledTableTestsBuilder.CarWheels())
        {
            float turning = MathF.Tau * wheel.Frequency;
            float spring = WheeledTableTestsBuilder.CarMass / 4 * turning * turning;
            stiff += (spring + (2 * bar)) * wheel.Position.X * wheel.Position.X;
        }

        float expected = float.RadiansToDegrees(WheeledTableTestsBuilder.CarMass * 9.81f * 0.5f / stiff);
        for (int i = 0; i < 300; i++)
        {
            Vector3 middle = _builder.Place(car) + new Vector3(0, 0.5f, 0);
            float push = WheeledTableTestsBuilder.CarMass * 9.81f * 0.5f / 2 * PhysicsManager.StepSeconds;
            physics.AddImpulse(car, new Vector3(0, push, 0), middle + Vector3.UnitX);
            physics.AddImpulse(car, new Vector3(0, -push, 0), middle - Vector3.UnitX);
            _builder.Step();
        }

        _builder.Lean(car).Should().BeInRange(expected * 0.8f, expected * 1.05f);
    }

    [Fact]
    public void AtFullLockAndSpeedItLeansALittleAndKeepsItsWheelsOnTheGround()
    {
        WheeledTable wheels = _builder.Build();
        Entity car = _builder.Car(Vector3.Zero);
        _builder.Run(1);
        _builder.RunUpTo(car, 20);
        WheelState[] states = new WheelState[4];
        float most = 0;
        bool lifted = false;

        for (int i = 0; i < 300; i++)
        {
            wheels.SetInput(car, 0.5f, 1, 0, 0);
            _builder.Step();
            wheels.GetWheels(car, states);
            foreach (WheelState state in states)
            {
                lifted |= !state.HasContact;
            }

            most = MathF.Max(most, _builder.Lean(car));
        }

        lifted.Should().BeFalse();
        most.Should().BeLessThan(6);
    }

    [Fact]
    public void DrivingAllocatesNothing()
    {
        WheeledTable wheels = _builder.Build();
        Entity car = _builder.Car(Vector3.Zero);
        WheelState[] states = new WheelState[4];
        PhysicsManager physics = _builder.Physics;
        _builder.Run(1);
        _builder.RunUpTo(car, 5);

        long made = Allocations.Least(() =>
        {
            for (int i = 0; i < 100; i++)
            {
                wheels.SetInput(car, 1, 0.2f, 0, 0);
                physics.Step(PhysicsManager.StepSeconds);
                wheels.GetWheels(car, states);
                wheels.GetSpeed(car);
            }
        });

        made.Should().Be(0);
    }

    [Fact]
    public void WhatItWasMadeFromIsCollectedAndItStillDrives()
    {
        WheeledTable wheels = _builder.Build();
        Entity car = _builder.Car(Vector3.Zero);
        wheels.SetGrip(car, 0.9f);
        for (int i = 0; i < 3; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        float seconds = _builder.RunUpTo(car, 10);

        seconds.Should().BeLessThan(6);
        wheels.SetGrip(car, 1);
        _builder.Stop(car).Should().BeLessThan(10);
    }

    [Fact]
    public void RemovingTheBodyRemovesItsWheelsAndTheLastRowTakesItsPlace()
    {
        WheeledTable wheels = _builder.Build();
        Entity first = _builder.Car(Vector3.Zero);
        Entity second = _builder.Car(new Vector3(5, 0, 0));
        _builder.Physics.System.NumConstraints.Should().Be(2);

        _builder.Physics.RemoveBody(first);

        wheels.Count.Should().Be(1);
        wheels.Has(first).Should().BeFalse();
        _builder.Physics.System.NumConstraints.Should().Be(1);
        wheels.SetInput(second, 1, 0, 0, 0);
        _builder.Run(1);
        wheels.GetSpeed(second).Should().BeGreaterThan(1);
        wheels.Remove(second);
        _builder.Physics.System.NumConstraints.Should().Be(0);
        _builder.Physics.HasBody(second).Should().BeTrue();
    }

    [Fact]
    public void WheelsThatMakeNoSenseAreRefused()
    {
        WheeledTable wheels = _builder.Build();
        Entity box = _builder.World.Box(new Vector3(0, 2, 0), BodyKindType.Dynamic);
        Entity still = _builder.World.Box(new Vector3(5, 2, 0), BodyKindType.Static);
        WheeledDescription leaning = WheeledTableTestsBuilder.CarDescription();
        leaning.LeanAngle = 0.5f;
        WheelDescription[] flat = WheeledTableTestsBuilder.CarWheels();
        flat[2].Radius = 0;
        Action none = () => wheels.Add(box, WheeledTableTestsBuilder.CarDescription(), ReadOnlySpan<WheelDescription>.Empty);
        Action many = () => wheels.Add(box, WheeledTableTestsBuilder.CarDescription(), new WheelDescription[9]);
        Action radius = () => wheels.Add(box, WheeledTableTestsBuilder.CarDescription(), flat);
        Action lean = () => wheels.Add(box, leaning, WheeledTableTestsBuilder.CarWheels());
        Action kind = () => wheels.Add(still, WheeledTableTestsBuilder.CarDescription(), WheeledTableTestsBuilder.CarWheels());

        none.Should().Throw<ArgumentException>();
        many.Should().Throw<ArgumentException>();
        radius.Should().Throw<ArgumentException>();
        lean.Should().Throw<ArgumentException>();
        kind.Should().Throw<InvalidOperationException>();
        wheels.Count.Should().Be(0);
    }

    [Fact]
    public void FiveHundredRestingBodiesCostAStepNextToNothing()
    {
        WheeledTable wheels = _builder.Build();
        for (int i = 0; i < 500; i++)
        {
            Entity car = _builder.Car(new Vector3(i % 25 * 4, 0, i / 25 * 6));
            wheels.SetInput(car, 0, 0, 1, 1);
        }

        wheels.Listening.Should().Be(500);
        double listening = Milliseconds(5);
        _builder.Run(1);
        wheels.Listening.Should().Be(0);
        wheels.Awake.Length.Should().Be(0);

        double resting = Milliseconds(100);

        resting.Should().BeLessThan(listening / 10);
    }

    [Fact]
    public void ARestingBodyHitWakesAndSettlesWhereItStoodWhileItsNeighbourSleepsOn()
    {
        WheeledTable wheels = _builder.Build();
        Entity car = _builder.Car(Vector3.Zero);
        Entity neighbour = _builder.Car(new Vector3(8, 0, 0));
        wheels.SetInput(car, 0, 0, 1, 1);
        wheels.SetInput(neighbour, 0, 0, 1, 1);
        _builder.Run(1);
        Entity box = _builder.World.Box(new Vector3(-3, 0.8f, 0), BodyKindType.Dynamic, new Vector3(0.4f), PhysicsLayerType.Moving, 200);
        _builder.Physics.SetVelocity(box, new Vector3(8, 0, 0));
        bool awake = false;
        float lowest = 0;

        for (int i = 0; i < 240; i++)
        {
            _builder.Step();
            if (_builder.Physics.IsAwake(car))
            {
                awake = true;
                wheels.IsResting(car).Should().BeFalse();
            }

            wheels.IsResting(neighbour).Should().BeTrue();
            lowest = MathF.Min(lowest, _builder.Place(car).Y);
        }

        awake.Should().BeTrue();
        lowest.Should().BeGreaterThan(-0.05f);
        _builder.Place(car).Y.Should().BeApproximately(0, 0.005f);
        _builder.Lean(car).Should().BeLessThan(0.5f);
        wheels.IsResting(car).Should().BeTrue();
    }

    [Fact]
    public void ARestingBodyWhoseGroundGoesWakesAndFalls()
    {
        WheeledTable wheels = _builder.Build();
        Entity stage = _builder.World.Box(new Vector3(0, 4.5f, 0), BodyKindType.Static, new Vector3(5, 0.5f, 5), PhysicsLayerType.Static, 0);
        Entity car = _builder.Car(new Vector3(0, 5, 0));
        _builder.Run(1);
        wheels.IsResting(car).Should().BeTrue();

        _builder.Physics.RemoveBody(stage);
        _builder.Run(2);

        _builder.Place(car).Y.Should().BeApproximately(0, 0.05f);
    }

    [Fact]
    public void ABodyOnAMovingPlatformNeverRestsAndRidesIt()
    {
        WheeledTable wheels = _builder.Build();
        PhysicsManager physics = _builder.Physics;
        Entity platform = _builder.World.Box(new Vector3(0, 4.5f, 0), BodyKindType.Kinematic, new Vector3(5, 0.5f, 5), PhysicsLayerType.Moving, 0);
        Entity car = _builder.Car(new Vector3(0, 5, 0));
        wheels.SetInput(car, 0, 0, 1, 1);
        _builder.Run(2);
        wheels.IsResting(car).Should().BeFalse();

        for (int i = 1; i <= 120; i++)
        {
            physics.MoveKinematic(platform, new Vector3(0, 4.5f + i * 0.01f, 0), Quaternion.Identity);
            _builder.Step();
        }

        _builder.Run(1);

        _builder.Place(car).Y.Should().BeApproximately(6.2f, 0.01f);
    }

    [Fact]
    public void ALeaningBodyStandsUprightAndLeansIntoATurnNoFurtherThanItsAngle()
    {
        WheeledTable wheels = _builder.Build();
        Entity motorcycle = _builder.Motorcycle(Vector3.Zero);
        _builder.Run(1);
        float standing = _builder.Lean(motorcycle);
        bool resting = wheels.IsResting(motorcycle);
        _builder.RunUpTo(motorcycle, 10);
        float most = 0;

        for (int i = 0; i < 180; i++)
        {
            wheels.SetInput(motorcycle, 0.3f, 0.4f, 0, 0);
            _builder.Step();
            most = MathF.Max(most, _builder.Lean(motorcycle));
        }

        Vector3 up = Vector3.Transform(Vector3.UnitY, _builder.World.Transforms.GetWorldRotation(motorcycle));
        Vector3 right = Vector3.Cross(_builder.Forward(motorcycle), Vector3.UnitY);
        standing.Should().BeLessThan(1);
        resting.Should().BeTrue();
        most.Should().BeInRange(8, 45);
        Vector3.Dot(up, right).Should().BeGreaterThan(0.1f, "it turns to its right");
    }

    [Fact]
    public void ADirectedBodyGoesWhereItIsToldAndItsWheelsRollWithTheRoad()
    {
        WheeledTable wheels = _builder.Build();
        PhysicsManager physics = _builder.Physics;
        Entity car = _builder.Car(Vector3.Zero);
        _builder.Run(1);
        WheelState[] states = new WheelState[4];

        wheels.SetDirected(car, true);
        for (int i = 1; i <= 120; i++)
        {
            float angle = i * 0.005f;
            Vector3 place = new Vector3(10 - 10 * MathF.Cos(angle), 0, 10 * MathF.Sin(angle));
            physics.MoveKinematic(car, place, Quaternion.CreateFromAxisAngle(Vector3.UnitY, angle));
            _builder.Step();
            Vector3.Distance(_builder.Place(car), place).Should().BeLessThan(0.0001f);
        }

        wheels.GetWheels(car, states);
        foreach (WheelState state in states)
        {
            state.HasContact.Should().BeTrue();
            (state.SpinSpeed * WheeledTableTestsBuilder.Radius).Should().BeApproximately(3, 0.15f);
        }

        // A road ten metres round to its left under wheels 2.4 m apart asks for 13.5 degrees of steering.
        Vector3 axle = Vector3.Transform(Vector3.UnitX, states[0].Rotation);
        axle.Z.Should().BeApproximately(-0.233f, 0.02f);
        wheels.SetDirected(car, false);
        wheels.IsDirected(car).Should().BeFalse();
        _builder.Run(1);
        _builder.Place(car).Y.Should().BeApproximately(0, 0.01f);
    }

    private double Milliseconds(int steps)
    {
        double least = double.MaxValue;
        for (int i = 0; i < steps; i++)
        {
            long start = Stopwatch.GetTimestamp();
            _builder.Physics.Step(PhysicsManager.StepSeconds);
            least = Math.Min(least, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }

        return least;
    }
}
