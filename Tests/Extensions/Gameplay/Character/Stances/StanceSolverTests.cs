using System;
using System.Numerics;
using Straylight.Extensions.Gameplay.Character.Stances;
using Straylight.Framework.Gameplay.Animation.Tests;
using Straylight.Framework.Gameplay.Animation.Tests.Procedural;
using Straylight.Framework.Gameplay.Animation.Tests.Skeletons;
using Straylight.Framework.Gameplay.Animation.Timelines;

namespace Straylight.Extensions.Gameplay.Character.Tests.Stances;

public sealed class StanceSolverTests
{
    private readonly StanceSolverTestsBuilder _builder = new();

    [Fact]
    public void StandsWhereTheLimbReachesThePointAtNineTenthsOfItsLength()
    {
        Stance stance = _builder.WithPoint(new Vector3(0, 0.6f, 0)).Solve();

        float reached = Vector3.Distance(_builder.Shoulder(stance), stance.Reach);
        reached.Should().BeApproximately(StanceSolver.Stretch * StanceSolverTestsBuilder.Fox.Limb, 1e-4f);
        stance.Position.Y.Should().Be(0, "it stands on the ground it comes from");
        stance.Short.Should().Be(0);
    }

    [Fact]
    public void FacesThePointItReaches()
    {
        Stance stance = _builder.WithPoint(new Vector3(1, 0.6f, -2)).From(new Vector3(3, 0, 1)).Solve();

        Vector3 ahead = Vector3.Transform(Vector3.UnitZ, stance.Rotation);
        Vector3 toReach = stance.Reach - stance.Position;
        toReach.Y = 0;
        Vector3.Dot(ahead, Vector3.Normalize(toReach)).Should().BeApproximately(1, 1e-5f);
    }

    [Fact]
    public void StandsOnTheSideItComesFromWithoutAFace()
    {
        Stance east = _builder.From(new Vector3(2, 0, 0)).Solve();
        Stance south = _builder.From(new Vector3(0, 0, -3)).Solve();

        east.Position.X.Should().BeGreaterThan(0.3f);
        east.Position.Z.Should().BeApproximately(0, 1e-5f);
        south.Position.Z.Should().BeLessThan(-0.3f);
    }

    [Fact]
    public void StandsOnItsOwnSideOfATwoSidedFace()
    {
        _builder.WithFace(Vector3.UnitZ, twoSided: true);

        Stance front = _builder.From(new Vector3(0.5f, 0, 2)).Solve();
        Stance behind = _builder.From(new Vector3(0.5f, 0, -2)).Solve();

        front.Position.Z.Should().BeGreaterThan(0.3f);
        front.Position.X.Should().BeApproximately(0, 1e-5f, "it stands straight in front of the face");
        behind.Position.Z.Should().BeLessThan(-0.3f);
    }

    [Fact]
    public void StandsInFrontOfAOneSidedFaceWhereverItComesFrom()
    {
        Stance stance = _builder.WithFace(-Vector3.UnitZ, twoSided: false).From(new Vector3(0, 0, 3)).Solve();

        stance.Position.Z.Should().BeLessThan(-0.3f);
        stance.Position.X.Should().BeApproximately(0, 1e-5f);
    }

    [Fact]
    public void KeepsItsFrontOutOfAFace()
    {
        StanceBody longHead = new StanceBody(0.509f, 0.57f, 0.24f, -0.08f, 0.9f);

        Stance stance = _builder.WithBody(longHead).WithFace(Vector3.UnitZ, twoSided: true).From(new Vector3(0, 0, 2)).Solve();

        stance.Position.Z.Should().BeApproximately(0.9f + StanceSolver.FrontMargin, 1e-4f);
    }

    [Fact]
    public void StandsRoundTowardTheFreeEdgeOnTheSideADoorOpensTo()
    {
        // A leaf from a hinge at the origin to its free edge at x 0.9, its face +Z, swinging toward +Z as it opens.
        _builder.WithPoint(new Vector3(0.8f, 1, 0), span: 1).WithFace(Vector3.UnitZ, twoSided: true).WithSweep(Vector3.Zero, 0.9f, front: true);

        Stance stance = _builder.From(new Vector3(0.4f, 0, 2)).Solve();

        Vector3 standing = stance.Position - stance.Reach;
        standing.Y = 0;
        float aside = MathF.Atan2(standing.X, standing.Z);
        float.RadiansToDegrees(aside).Should().BeApproximately(45, 0.5f, "it stands round toward the free edge");
        Vector3 ahead = Vector3.Transform(Vector3.UnitZ, stance.Rotation);
        Vector3 front = stance.Position + (ahead * StanceSolverTestsBuilder.Fox.Front);
        front.Y = 0;
        front.Length().Should().BeGreaterThanOrEqualTo(0.9f + StanceSolver.SweepMargin - 1e-4f, "its front is clear of the leaf's arc");
        stance.Short.Should().Be(0);
    }

    [Fact]
    public void StandsStraightInFrontOnTheSideADoorOpensAwayFrom()
    {
        _builder.WithPoint(new Vector3(0.8f, 1, 0), span: 1).WithFace(Vector3.UnitZ, twoSided: true).WithSweep(Vector3.Zero, 0.9f, front: true);

        Stance stance = _builder.From(new Vector3(0.4f, 0, -2)).Solve();

        stance.Position.X.Should().BeApproximately(0.8f, 1e-5f);
        stance.Position.Z.Should().BeLessThan(-0.3f);
    }

    [Fact]
    public void TouchesASpanAtTheHeightThatSuitsTheLimb()
    {
        _builder.WithPoint(new Vector3(0, 1, 0), span: 1).WithFace(Vector3.UnitZ, twoSided: true);

        Stance fox = _builder.Solve();
        Stance person = _builder.WithBody(StanceSolverTestsBuilder.Person).Solve();

        fox.Reach.Y.Should().BeApproximately(0.66f, 0.01f);
        person.Reach.Y.Should().BeApproximately(1, 1e-5f);
        fox.Reach.X.Should().Be(0);
        fox.Reach.Z.Should().Be(0);
    }

    [Fact]
    public void LeavesAPointWithoutASpanWhereItIs()
    {
        Stance stance = _builder.WithPoint(new Vector3(0, 1.1f, 0)).WithFace(-Vector3.UnitZ, twoSided: false).Solve();

        stance.Reach.Should().Be(new Vector3(0, 1.1f, 0));
    }

    [Fact]
    public void SaysHowFarShortTheLimbFalls()
    {
        Stance stance = _builder.WithPoint(new Vector3(0, 1.1f, 0)).WithFace(-Vector3.UnitZ, twoSided: false).Solve();

        float reached = Vector3.Distance(_builder.Shoulder(stance), stance.Reach);
        stance.Short.Should().BeApproximately(reached - StanceSolverTestsBuilder.Fox.Limb, 1e-4f);
        stance.Short.Should().BeApproximately(0.09f, 0.01f);
        stance.Position.Z.Should().BeApproximately(-0.5f, 1e-4f, "its head keeps clear of the wall the button is on");
    }

    [Fact]
    public void StandsOnTheSpotTheThingNames()
    {
        Stance stance = _builder.WithFace(Vector3.UnitZ, twoSided: true).WithStand(new Vector3(-1, 0.3f, 0.5f)).From(new Vector3(3, 0.1f, -3)).Solve();

        stance.Position.Should().Be(new Vector3(-1, 0.1f, 0.5f));
        Vector3 ahead = Vector3.Transform(Vector3.UnitZ, stance.Rotation);
        ahead.X.Should().BeGreaterThan(0.8f, "it faces what it reaches from there");
    }

    [Fact]
    public void StandsTheDistanceGivenWithoutALimb()
    {
        StanceBody limbless = new(0, 0, 0, 0, 0.3f);

        Stance stance = _builder.WithBody(limbless).WithFallback(1.5f).Solve();

        Vector3 apart = stance.Position - stance.Reach;
        apart.Y = 0;
        apart.Length().Should().BeApproximately(1.5f, 1e-5f);
        stance.Reach.Y.Should().Be(0.6f);
        stance.Short.Should().Be(0);
    }

    [Fact]
    public void GivesTheSameStanceForACharacterAtAnyScale()
    {
        StanceBody small = StanceSolverTestsBuilder.Measure(0.012f);
        StanceBody whole = StanceSolverTestsBuilder.Measure(1);

        Stance scaled = _builder.WithBody(small).Solve();
        Stance plain = _builder.WithBody(whole).Solve();

        small.Limb.Should().BeApproximately(0.509f, 1e-3f);
        small.ShoulderUp.Should().BeApproximately(0.57f, 1e-4f);
        small.ShoulderAhead.Should().BeApproximately(0.24f, 1e-4f);
        small.ShoulderAside.Should().BeApproximately(-0.08f, 1e-4f);
        small.Front.Should().BeApproximately(0.45f, 1e-4f);
        Vector3.Distance(scaled.Position, plain.Position).Should().BeLessThan(1e-4f);
        Vector3.Distance(scaled.Reach, plain.Reach).Should().BeLessThan(1e-4f);
    }
}
