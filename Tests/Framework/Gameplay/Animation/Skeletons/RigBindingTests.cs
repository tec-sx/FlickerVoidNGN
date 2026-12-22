using System;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Tests.Skeletons;

public sealed class RigBindingTests
{
    private static readonly Quaternion QuarterTurn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2);

    [Fact]
    public void SkinsEachJointAsItsPlaceInTheModelTimesItsInverseBind()
    {
        Rig rig = new RigTestsBuilder().WithJoint("root", null, Vector3.Zero).WithJoint("bone", "root", new Vector3(0, 1, 0)).Build();
        Skeleton skeleton = Skeleton.FromRig(rig.Names, rig.Parents, rig.Rest);
        RigBinding binding = new RigBinding(rig, skeleton);
        JointTransform[] model = new JointTransform[] { JointTransform.Identity, new JointTransform(QuarterTurn, new Vector3(2, 1, 0), Vector3.One) };

        (JointTransform[] skins, Vector4[] joints, _) = Skin(binding, model, scaled: false);

        Vector3 tip = new Vector3(0, 2, 0);
        Vector3 expected = model[1].TransformPoint(rig.InverseBinds[1].TransformPoint(tip));
        skins[1].TransformPoint(tip).Should().BeApproximately(expected, 1e-5f);
        DualQuaternion dual = new DualQuaternion(ToQuaternion(joints[2]), ToQuaternion(joints[3]));
        dual.Transform(tip).Should().BeApproximately(expected, 1e-5f);
        joints[0].Should().Be(new Vector4(0, 0, 0, 1), "the root stands where it was bound");
        joints[1].Should().Be(Vector4.Zero);
    }

    [Fact]
    public void MovesAJointTheSkeletonLacksWithItsNearestAncestorItHas()
    {
        Rig rig = new RigTestsBuilder().WithJoint("root", null, Vector3.Zero).WithJoint("hand", "root", new Vector3(0, 1, 0)).WithJoint("sword", "hand", new Vector3(0, 0.1f, 0)).Build();
        Skeleton skeleton = Skeleton.FromRig(["root", "hand"], [-1, 0], [rig.Rest[0], rig.Rest[1]]);
        RigBinding binding = new RigBinding(rig, skeleton);
        JointTransform[] model = new JointTransform[] { JointTransform.Identity, new JointTransform(QuarterTurn, new Vector3(0, 1, 0), Vector3.One) };

        (JointTransform[] skins, Vector4[] joints, _) = Skin(binding, model, scaled: false);

        binding.Joints.ToArray().Should().Equal(0, 1, -1);
        skins[2].Should().Be(skins[1], "the sword turns with the hand that holds it");
        joints[4].Should().Be(joints[2]);
        joints[5].Should().Be(joints[3]);
    }

    [Fact]
    public void LeavesAJointWithNoAncestorTheSkeletonHasInItsBindPose()
    {
        Rig rig = new RigTestsBuilder().WithJoint("prop", null, new Vector3(1, 0, 0)).Build();
        Skeleton skeleton = Skeleton.FromRig(["root"], [-1], [JointTransform.Identity]);
        RigBinding binding = new RigBinding(rig, skeleton);

        (JointTransform[] skins, _, _) = Skin(binding, [JointTransform.Identity], scaled: false);

        skins[0].Should().Be(JointTransform.Identity);
    }

    [Fact]
    public void NeedsScalesOnlyWhenTheBindPoseOrTheRestPoseScales()
    {
        Rig plain = new RigTestsBuilder().WithJoint("root", null, Vector3.Zero).Build();
        JointTransform centimetres = new JointTransform(Quaternion.Identity, Vector3.Zero, new Vector3(0.01f));
        Rig scaled = new RigTestsBuilder().WithJoint("root", null, centimetres).Build();

        RigBinding plainBinding = new RigBinding(plain, Skeleton.FromRig(plain.Names, plain.Parents, plain.Rest));
        RigBinding scaledBinding = new RigBinding(scaled, Skeleton.FromRig(scaled.Names, scaled.Parents, scaled.Rest));

        plainBinding.IsScaled.Should().BeFalse();
        scaledBinding.IsScaled.Should().BeTrue();
    }

    [Fact]
    public void WritesEachJointsScaleBesideIt()
    {
        Rig rig = new RigTestsBuilder().WithJoint("root", null, Vector3.Zero).Build();
        RigBinding binding = new RigBinding(rig, Skeleton.FromRig(rig.Names, rig.Parents, rig.Rest));
        JointTransform[] model = new JointTransform[] { new JointTransform(Quaternion.Identity, Vector3.Zero, new Vector3(2, 3, 4)) };

        (_, _, Vector4[] scales) = Skin(binding, model, scaled: true);

        scales[0].Should().Be(new Vector4(2, 3, 4, 0));
    }

    private static (JointTransform[] Skins, Vector4[] Joints, Vector4[] Scales) Skin(RigBinding binding, JointTransform[] model, bool scaled)
    {
        int count = binding.Rig.JointCount;
        JointTransform[] skins = new JointTransform[count];
        Vector4[] joints = new Vector4[count * 2];
        Vector4[] scales = Array.Empty<Vector4>();
        if (scaled)
        {
            scales = new Vector4[count];
        }

        binding.ToSkin(model, skins, joints, scales);
        return (skins, joints, scales);
    }

    private static Quaternion ToQuaternion(Vector4 value)
    {
        return new Quaternion(value.X, value.Y, value.Z, value.W);
    }
}
