using System.Diagnostics;
using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Joints;
using Straylight.Framework.Physics.Layers;

namespace Straylight.Framework.Physics.Tests;

/// <summary>What lies about by the hundred: laid down asleep on its own layer, woken by a touch, and free while it rests.</summary>
public sealed class LooseBodyTests : IDisposable
{
    private readonly PhysicsManagerTestsBuilder _builder = new PhysicsManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ABodyLaidDownAsleepStaysUntilSomethingLandsOnIt()
    {
        PhysicsManager physics = _builder.Build();
        _builder.Floor();
        Entity laid = _builder.LooseBox(new Vector3(0, 0.2f, 0));
        _builder.Run(0.2f);
        physics.IsAwake(laid).Should().BeFalse();

        Entity falling = _builder.LooseBox(new Vector3(0, 1.2f, 0));
        physics.Wake(falling);
        bool woke = false;
        for (int i = 0; i < 60; i++)
        {
            _builder.Run(PhysicsManager.StepSeconds);
            woke |= physics.Woken.Contains(laid);
        }

        woke.Should().BeTrue();
        _builder.Transforms.GetWorldPosition(falling).Y.Should().BeApproximately(0.6f, 0.05f, "it lies on the other");
    }

    [Fact]
    public void ALooseBodyIsPushedByAPersonAndMissesDebris()
    {
        PhysicsManager physics = _builder.Build();
        _builder.Floor();
        Entity loose = _builder.LooseBox(new Vector3(0, 0.2f, 0));
        Entity debris = _builder.Box(new Vector3(0, 0.2f, 0), BodyKindType.Dynamic, new Vector3(0.1f), PhysicsLayerType.Debris, 1);
        Entity person = _builder.Box(new Vector3(-1, 0.9f, 0), BodyKindType.Kinematic, new Vector3(0.3f, 0.9f, 0.3f), PhysicsLayerType.Character, 0);
        _builder.Run(0.1f);
        physics.IsAwake(loose).Should().BeFalse("debris inside it does not touch it");

        for (int i = 0; i < 60; i++)
        {
            physics.MoveKinematic(person, new Vector3(-1 + (i / 60f), 0.9f, 0), Quaternion.Identity);
            _builder.Run(PhysicsManager.StepSeconds);
        }

        _builder.Transforms.GetWorldPosition(loose).X.Should().BeGreaterThan(0.35f);
        _builder.Transforms.GetWorldPosition(debris).X.Should().BeApproximately(0, 0.05f);
    }

    [Fact]
    public void WhatRestedOnABodyTakenAwayFalls()
    {
        PhysicsManager physics = _builder.Build();
        _builder.Floor();
        Entity table = _builder.Box(new Vector3(0, 0.5f, 0), BodyKindType.Static);
        Entity mug = _builder.LooseBox(new Vector3(0, 1.2f, 0));
        _builder.Run(0.1f);

        physics.RemoveBody(table);
        _builder.Run(1);

        _builder.Transforms.GetWorldPosition(mug).Y.Should().BeApproximately(0.2f, 0.03f);
    }

    [Fact]
    public void TheListsNameWhatWokeAndWhatCameToRestOnce()
    {
        PhysicsManager physics = _builder.Build();
        _builder.Floor();
        Entity box = _builder.LooseBox(new Vector3(0, 0.5f, 0));
        physics.Wake(box);
        int woken = 0;
        int slept = 0;
        for (int i = 0; i < 240; i++)
        {
            _builder.Run(PhysicsManager.StepSeconds);
            woken += physics.Woken.Length;
            slept += physics.Slept.Length;
        }

        woken.Should().Be(1);
        slept.Should().Be(1);
        physics.IsAwake(box).Should().BeFalse();
    }

    [Fact]
    public void AFastSmallBodyThatIsCastDoesNotPassAThinWall()
    {
        PhysicsManager physics = _builder.Build();
        _builder.Box(new Vector3(0, 2, 0), BodyKindType.Static, new Vector3(0.01f, 2, 2), PhysicsLayerType.Static, 0);
        Entity through = _builder.Box(new Vector3(-0.6f, 2, -0.5f), BodyKindType.Dynamic, new Vector3(0.03f), PhysicsLayerType.Loose, 1);
        Entity stopped = _builder.Box(new Vector3(-0.6f, 2, 0.5f), BodyKindType.Dynamic, new Vector3(0.03f), PhysicsLayerType.Loose, 1);
        physics.SetCast(stopped, true);
        physics.SetVelocity(through, new Vector3(50, 0, 0));
        physics.SetVelocity(stopped, new Vector3(50, 0, 0));

        _builder.Run(0.1f);

        _builder.Transforms.GetWorldPosition(through).X.Should().BeGreaterThan(0);
        _builder.Transforms.GetWorldPosition(stopped).X.Should().BeLessThan(0);
    }

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(40, 0, false)]
    public void AFreeHingeSwingsUntilItsFrictionHoldsIt(float friction, float frequency, bool swings)
    {
        PhysicsManager physics = _builder.Build();
        Entity sign = _builder.Box(new Vector3(0.4f, 2, 0), BodyKindType.Dynamic, new Vector3(0.4f, 0.02f, 0.2f), PhysicsLayerType.Loose, 5);
        HingeDescription hinge = new HingeDescription { Point = new Vector3(-0.4f, 0, 0), Axis = Vector3.UnitZ, Min = -MathF.PI, Max = MathF.PI, IsFree = true, Friction = friction, Frequency = frequency };
        JointHandle joint = physics.Joints.AddHinge(sign, Entity.None, in hinge);

        _builder.Run(0.4f);

        float angle = MathF.Abs(physics.Joints.GetValue(joint));
        if (swings)
        {
            angle.Should().BeGreaterThan(1);
        }
        else
        {
            angle.Should().BeLessThan(0.1f);
        }
    }

    [Fact]
    public void ThousandsAtRestCostNothingBesideWalkingPeople()
    {
        double alone = Measure(0);
        double beside = Measure(5000);
        TestContext.Current.TestOutputHelper!.WriteLine("50 walking: " + alone + " ms a step; beside 5,000 loose at rest: " + beside + " ms");
        beside.Should().BeLessThan(alone + 0.05);
    }

    private static double Measure(int loose)
    {
        using PhysicsManagerTestsBuilder builder = new PhysicsManagerTestsBuilder();
        PhysicsManager physics = builder.Build();
        builder.Floor();
        for (int i = 0; i < loose; i++)
        {
            builder.LooseBox(new Vector3((i % 100) - 50, 0.2f, (i / 100) - 25));
        }

        Entity[] people = new Entity[50];
        for (int i = 0; i < people.Length; i++)
        {
            people[i] = builder.Box(new Vector3(i - 25.5f, 5, 0), BodyKindType.Kinematic, new Vector3(0.3f, 0.9f, 0.3f), PhysicsLayerType.Character, 0);
        }

        double[] steps = new double[600];
        for (int step = 0; step < steps.Length; step++)
        {
            for (int i = 0; i < people.Length; i++)
            {
                physics.MoveKinematic(people[i], new Vector3(i - 25.5f, 5, step * 0.02f), Quaternion.Identity);
            }

            long start = Stopwatch.GetTimestamp();
            physics.Step(PhysicsManager.StepSeconds);
            steps[step] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }

        Array.Sort(steps);
        return steps[steps.Length / 2];
    }
}
