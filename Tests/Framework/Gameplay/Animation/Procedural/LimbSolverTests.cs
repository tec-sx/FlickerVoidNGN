using System;
using System.Numerics;

using Straylight.Framework.Gameplay.Animation.Poses;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Tests.Procedural;

public sealed class LimbSolverTests
{
    private readonly LimbSolverTestsBuilder _builder = new();

    [Fact]
    public void TwoBonesBringTheEndOntoATargetInReach()
    {
        ModelPose pose = _builder.WithJoints(3).Build();
        Vector3 target = new(1.2f, 0.9f, 0.4f);

        LimbSolver.SolveTwoBone(pose, 0, 1, 2, target, Vector3.UnitZ);

        Vector3.Distance(pose.GetPosition(2), target).Should().BeLessThan(1e-4f);
        Vector3.Distance(pose.GetPosition(1), pose.GetPosition(0)).Should().BeApproximately(1, 1e-4f);
    }

    [Fact]
    public void TwoBonesKeepBendingTheWayTheyBent()
    {
        ModelPose pose = _builder.WithJoints(3).Build();
        float before = pose.GetPosition(1).Y - pose.GetPosition(2).Y;

        LimbSolver.SolveTwoBone(pose, 0, 1, 2, new Vector3(1.5f, 0, 0), Vector3.UnitZ);

        float after = pose.GetPosition(1).Y;
        (after > 0).Should().Be(before > 0);
        pose.GetPosition(1).Z.Should().BeApproximately(0, 1e-4f);
    }

    [Fact]
    public void AStraightLimbBendsItsMiddleTowardTheHint()
    {
        ModelPose pose = _builder.WithJoints(3).Straight().Build();

        LimbSolver.SolveTwoBone(pose, 0, 1, 2, new Vector3(1.2f, 0, 0), Vector3.UnitY);

        Vector3.Distance(pose.GetPosition(2), new Vector3(1.2f, 0, 0)).Should().BeLessThan(1e-4f);
        pose.GetPosition(1).Y.Should().BeGreaterThan(0.5f);
    }

    [Fact]
    public void TwoBonesReachAsFarAsTheyGoTowardATargetOutOfReach()
    {
        ModelPose pose = _builder.WithJoints(3).Build();

        LimbSolver.SolveTwoBone(pose, 0, 1, 2, new Vector3(0, 5, 0), Vector3.UnitZ);

        Vector3 end = pose.GetPosition(2);
        end.Length().Should().BeApproximately(2, 1e-2f);
        Vector3.Normalize(end).Y.Should().BeApproximately(1, 1e-3f);
    }

    [Fact]
    public void ThreeBonesReachByHoldingTheLastBend()
    {
        ModelPose pose = _builder.WithJoints(4).Build();
        Quaternion last = pose.Local.GetJoint(2).Rotation;
        Vector3 target = new(1.5f, 1.2f, 0.3f);

        LimbSolver.SolveTwoBone(pose, 0, 1, 3, target, Vector3.UnitZ);

        Vector3.Distance(pose.GetPosition(3), target).Should().BeLessThan(1e-4f);
        Quaternion.Dot(pose.Local.GetJoint(2).Rotation, last).Should().BeApproximately(1, 1e-5f);
    }

    [Fact]
    public void AChainReachesItsTarget()
    {
        ModelPose pose = _builder.WithJoints(6).Build();
        Vector3 target = new(2.5f, 2, 1);
        int[] chain = [0, 1, 2, 3, 4, 5];

        LimbSolver.SolveChain(pose, chain, target);

        Vector3.Distance(pose.GetPosition(5), target).Should().BeLessThan(1e-2f);
        for (int joint = 1; joint < chain.Length; joint++)
        {
            Vector3.Distance(pose.GetPosition(joint), pose.GetPosition(joint - 1)).Should().BeApproximately(1, 1e-3f);
        }
    }

    [Fact]
    public void TurningAJointCarriesTheJointsBelowAndWritesItsOwnRotation()
    {
        ModelPose pose = _builder.WithJoints(3).Straight().Build();
        Quaternion quarter = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);

        pose.Rotate(0, quarter);

        Vector3.Distance(pose.GetPosition(2), new Vector3(0, 0, -2)).Should().BeLessThan(1e-5f);
        JointTransform root = pose.Local.GetJoint(0);
        Quaternion.Dot(root.Rotation, quarter).Should().BeApproximately(1, 1e-5f);
    }
}
