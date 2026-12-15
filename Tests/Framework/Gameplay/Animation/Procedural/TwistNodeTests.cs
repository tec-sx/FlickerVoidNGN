using System;
using System.IO;
using System.Numerics;

using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Graphs.Nodes;
using Straylight.Framework.Gameplay.Animation.Procedural;

namespace Straylight.Framework.Gameplay.Animation.Tests.Procedural;

public sealed class TwistNodeTests
{
    private static readonly Vector3 Forearm = Vector3.Normalize(new Vector3(0.3f, 0, 0.03f));
    private static readonly Vector3 UpperArm = Vector3.Normalize(new Vector3(0.3f, 0, -0.03f));

    [Fact]
    public void GivesTheTwistJointItsShareOfTheHandsTwist()
    {
        Quaternion twist = Quaternion.CreateFromAxisAngle(Forearm, 0.8f);
        ProceduralNodeTestsBuilder builder = new ProceduralNodeTestsBuilder().WithTurn("hand_l", twist).With(Twisting("hand_l", 0.5f));
        PoseGraphInstance instance = builder.BuildInstance();

        ModelPose pose = builder.Run(instance);

        Quaternion expected = Quaternion.CreateFromAxisAngle(Forearm, 0.4f);
        pose.GetRotation(builder.Joint("twist_l")).Should().BeApproximately(expected, 1e-5f);
    }

    [Fact]
    public void LeavesTheTwistJointAloneWhenTheHandOnlyBends()
    {
        Quaternion bend = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.6f);
        ProceduralNodeTestsBuilder builder = new ProceduralNodeTestsBuilder().WithTurn("hand_l", bend).With(Twisting("hand_l", 0.5f));
        PoseGraphInstance instance = builder.BuildInstance();

        ModelPose pose = builder.Run(instance);

        pose.GetRotation(builder.Joint("twist_l")).Should().BeApproximately(Quaternion.Identity, 1e-5f);
    }

    [Fact]
    public void TakesTheTwistOutOfABendAndTwist()
    {
        Quaternion bend = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.5f);
        Quaternion twist = Quaternion.CreateFromAxisAngle(Forearm, 0.6f);
        ProceduralNodeTestsBuilder builder = new ProceduralNodeTestsBuilder().WithTurn("hand_l", bend * twist).With(Twisting("hand_l", 1));
        PoseGraphInstance instance = builder.BuildInstance();

        ModelPose pose = builder.Run(instance);

        Quaternion expected = Quaternion.CreateFromAxisAngle(Forearm, 0.6f);
        pose.GetRotation(builder.Joint("twist_l")).Should().BeApproximately(expected, 1e-5f);
    }

    [Fact]
    public void CountersTheTwistOfABoneAboutItsAxisJoint()
    {
        Quaternion twist = Quaternion.CreateFromAxisAngle(UpperArm, 0.6f);
        TwistNode node = new() { Joints = [new TwistJoint { Source = "upperarm_l", Axis = "lowerarm_l", Joint = "twist_l", Share = -0.5f }] };
        ProceduralNodeTestsBuilder builder = new ProceduralNodeTestsBuilder().WithTurn("upperarm_l", twist).With(node);
        PoseGraphInstance instance = builder.BuildInstance();

        ModelPose pose = builder.Run(instance);

        Quaternion expected = Quaternion.CreateFromAxisAngle(UpperArm, 0.3f);
        pose.GetRotation(builder.Joint("twist_l")).Should().BeApproximately(expected, 1e-5f);
    }

    [Fact]
    public void TwistsAsFarAsItsWeight()
    {
        Quaternion twist = Quaternion.CreateFromAxisAngle(Forearm, 0.8f);
        TwistNode node = Twisting("hand_l", 1);
        node.Weight = 0.25f;
        ProceduralNodeTestsBuilder builder = new ProceduralNodeTestsBuilder().WithTurn("hand_l", twist).With(node);
        PoseGraphInstance instance = builder.BuildInstance();

        ModelPose pose = builder.Run(instance);

        Quaternion expected = Quaternion.CreateFromAxisAngle(Forearm, 0.2f);
        pose.GetRotation(builder.Joint("twist_l")).Should().BeApproximately(expected, 1e-5f);
    }

    [Fact]
    public void RefusesAJointTheSkeletonHasNot()
    {
        ProceduralNodeTestsBuilder builder = new ProceduralNodeTestsBuilder().With(Twisting("hand_twist", 0.5f));

        Action build = () => builder.BuildInstance();

        build.Should().Throw<InvalidDataException>().WithMessage("*hand_twist*");
    }

    private static TwistNode Twisting(string source, float share) =>
        new() { Joints = [new TwistJoint { Source = source, Joint = "twist_l", Share = share }] };
}
