using System;
using System.Numerics;

using Straylight.Framework.Gameplay.Animation.Poses;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Gameplay.Animation.Tests.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Tests.Poses;

/// <summary>Makes poses of a small body: its rest pose, poses with every joint turned and moved at random, and empty outputs.</summary>
public sealed class PoseMathTestsBuilder
{
    private readonly Random _random = new Random(7);

    public PoseMathTestsBuilder()
    {
        Skeleton = new SkeletonTestsBuilder().WithBody().WithBranch("Arms", "arm_l", 1).WithBranch("Arms", "arm_r", 0.5f).Build();
    }

    public Skeleton Skeleton { get; private set; }

    /// <summary>Gives the skeleton's joints turned rest rotations, as rigs made in Blender have.</summary>
    public PoseMathTestsBuilder WithTurnedRest()
    {
        SkeletonTestsBuilder builder = new SkeletonTestsBuilder();
        Quaternion left = Quaternion.CreateFromYawPitchRoll(0.3f, 0.2f, -1.1f);
        Quaternion right = new Quaternion(left.X, -left.Y, -left.Z, left.W);
        builder.WithJoint("root", null, Vector3.Zero)
            .WithJoint("pelvis", "root", new Vector3(0, 1, 0))
            .WithJoint("arm_l", "pelvis", new Vector3(0.2f, 0.3f, 0), left)
            .WithJoint("hand_l", "arm_l", new Vector3(0, 0.5f, 0))
            .WithJoint("arm_r", "pelvis", new Vector3(-0.2f, 0.3f, 0), right)
            .WithJoint("hand_r", "arm_r", new Vector3(0, 0.5f, 0));
        Skeleton = builder.Build();
        return this;
    }

    public PoseBuffer Rest()
    {
        PoseBuffer pose = Empty();
        pose.SetPose(Skeleton.RestPose);
        return pose;
    }

    public PoseBuffer Empty()
    {
        return new PoseBuffer(Skeleton.JointCount, 3);
    }

    /// <summary>A pose with every joint turned up to about a right angle, moved up to 10 cm, scaled a little evenly, and channels set.</summary>
    public PoseBuffer Random()
    {
        PoseBuffer pose = Empty();
        for (int joint = 0; joint < Skeleton.JointCount; joint++)
        {
            Quaternion turn = Quaternion.CreateFromYawPitchRoll(Next(1.5f), Next(1.5f), Next(1.5f));
            JointTransform rest = Skeleton.RestPose[joint];
            Quaternion rotation = rest.Rotation * turn;
            if (joint % 2 == 1)
            {
                rotation = -rotation;
            }

            Vector3 translation = rest.Translation + new Vector3(Next(0.1f), Next(0.1f), Next(0.1f));
            Vector3 scale = new Vector3(1 + Next(0.2f));
            JointTransform transform = new JointTransform(rotation, translation, scale);
            pose.SetJoint(joint, transform);
        }

        for (int channel = 0; channel < 3; channel++)
        {
            pose.Channels[channel] = Next(1);
        }

        return pose;
    }

    /// <summary>The rest pose with one joint turned about an axis.</summary>
    public PoseBuffer Turned(string joint, Vector3 axis, float angle)
    {
        PoseBuffer pose = Rest();
        int index = Skeleton.Find(joint);
        JointTransform rest = Skeleton.RestPose[index];
        Quaternion turn = Quaternion.CreateFromAxisAngle(axis, angle);
        pose.SetJoint(index, new JointTransform(rest.Rotation * turn, rest.Translation, rest.Scale));
        return pose;
    }

    /// <summary>The joint's place in the skeleton's space when the skeleton takes the pose.</summary>
    public Vector3 ModelPosition(PoseBuffer pose, string joint)
    {
        JointTransform[] model = new JointTransform[Skeleton.JointCount];
        PoseMath.ToModel(pose, Skeleton.Parents, model);
        int index = Skeleton.Find(joint);
        return model[index].Translation;
    }

    private float Next(float range)
    {
        return ((_random.NextSingle() * 2) - 1) * range;
    }
}
