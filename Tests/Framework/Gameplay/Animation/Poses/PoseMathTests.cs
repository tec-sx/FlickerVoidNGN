using System;
using System.Numerics;

using Straylight.Framework.Gameplay.Animation.Poses;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Tests.Poses;

public class PoseMathTests
{
    private readonly PoseMathTestsBuilder _builder = new PoseMathTestsBuilder();

    [Fact]
    public void BlendingByNothingKeepsTheFirstPoseAndByAllGivesTheSecond()
    {
        PoseBuffer first = _builder.Random();
        PoseBuffer second = _builder.Random();
        PoseBuffer output = _builder.Empty();

        PoseMath.Blend(first, second, 0, output);
        JointTransform kept = output.GetJoint(3);
        PoseMath.Blend(first, second, 1, output);
        JointTransform taken = output.GetJoint(3);

        kept.Rotation.Should().BeApproximately(first.GetJoint(3).Rotation, 1e-6f);
        taken.Rotation.Should().BeApproximately(second.GetJoint(3).Rotation, 1e-6f);
        taken.Translation.Should().BeApproximately(second.GetJoint(3).Translation, 1e-6f);
    }

    [Fact]
    public void WeighingAccumulatingAndNormalisingGiveTheWeightedSumTheShortWayRound()
    {
        PoseBuffer first = _builder.Random();
        PoseBuffer second = _builder.Random();
        PoseBuffer third = _builder.Random();
        PoseBuffer sum = _builder.Empty();

        PoseMath.Weigh(first, 0.5f, sum);
        PoseMath.Accumulate(sum, second, 0.3f);
        PoseMath.Accumulate(sum, third, 0.2f);
        PoseMath.NormalizeRotations(sum);

        (PoseBuffer Pose, float Weight)[] parts = new (PoseBuffer Pose, float Weight)[] { (first, 0.5f), (second, 0.3f), (third, 0.2f) };
        for (int joint = 0; joint < sum.JointCount; joint++)
        {
            Quaternion rotation = default;
            Vector3 translation = Vector3.Zero;
            Vector3 scale = Vector3.Zero;
            foreach ((PoseBuffer pose, float weight) in parts)
            {
                JointTransform transform = pose.GetJoint(joint);
                Quaternion turn = Quaternion.Dot(rotation, transform.Rotation) < 0 ? -transform.Rotation : transform.Rotation;
                rotation += turn * weight;
                translation += transform.Translation * weight;
                scale += transform.Scale * weight;
            }

            JointTransform summed = sum.GetJoint(joint);
            summed.Rotation.Should().BeApproximately(Quaternion.Normalize(rotation), 1e-6f);
            summed.Translation.Should().BeApproximately(translation, 1e-6f);
            summed.Scale.Should().BeApproximately(scale, 1e-6f);
        }

        float channel = (first.Channels[1] * 0.5f) + (second.Channels[1] * 0.3f) + (third.Channels[1] * 0.2f);
        sum.Channels[1].Should().BeApproximately(channel, 1e-6f);
    }

    [Fact]
    public void BlendsEveryJointAsQuaternionLerpDoesTheShortWayRound()
    {
        PoseBuffer first = _builder.Random();
        PoseBuffer second = _builder.Random();
        PoseBuffer output = _builder.Empty();

        PoseMath.Blend(first, second, 0.3f, output);

        for (int joint = 0; joint < first.JointCount; joint++)
        {
            Quaternion expected = Quaternion.Lerp(first.GetJoint(joint).Rotation, second.GetJoint(joint).Rotation, 0.3f);
            output.GetJoint(joint).Rotation.Should().BeApproximately(expected, 1e-5f);
            Vector3 translation = Vector3.Lerp(first.GetJoint(joint).Translation, second.GetJoint(joint).Translation, 0.3f);
            output.GetJoint(joint).Translation.Should().BeApproximately(translation, 1e-5f);
            Vector3 scale = Vector3.Lerp(first.GetJoint(joint).Scale, second.GetJoint(joint).Scale, 0.3f);
            output.GetJoint(joint).Scale.Should().BeApproximately(scale, 1e-5f);
        }

        output.Channels[2].Should().BeApproximately(first.Channels[2] + ((second.Channels[2] - first.Channels[2]) * 0.3f), 1e-5f);
    }

    [Fact]
    public void BlendsIntoOneOfItsInputs()
    {
        PoseBuffer first = _builder.Random();
        PoseBuffer second = _builder.Random();
        PoseBuffer expected = _builder.Empty();
        PoseMath.Blend(first, second, 0.6f, expected);

        PoseMath.Blend(first, second, 0.6f, first);

        first.Data.ToArray().Should().Equal(expected.Data.ToArray());
    }

    [Fact]
    public void AMaskedBlendMovesEachJointByItsWeightInTheMask()
    {
        PoseBuffer first = _builder.Rest();
        PoseBuffer second = _builder.Random();
        PoseBuffer output = _builder.Empty();
        JointMask arms = _builder.Skeleton.FindMask("Arms")!;

        PoseMath.BlendMasked(first, second, 0.8f, arms.Weights, output);

        int handLeft = _builder.Skeleton.Find("hand_l");
        int handRight = _builder.Skeleton.Find("hand_r");
        int spine = _builder.Skeleton.Find("spine");
        Quaternion left = Quaternion.Lerp(first.GetJoint(handLeft).Rotation, second.GetJoint(handLeft).Rotation, 0.8f);
        Quaternion right = Quaternion.Lerp(first.GetJoint(handRight).Rotation, second.GetJoint(handRight).Rotation, 0.4f);
        output.GetJoint(handLeft).Rotation.Should().BeApproximately(left, 1e-5f);
        output.GetJoint(handRight).Rotation.Should().BeApproximately(right, 1e-5f);
        output.GetJoint(spine).Should().Be(first.GetJoint(spine));
    }

    [Fact]
    public void AnAdditiveAddedToItsReferenceGivesBackThePoseItWasMadeOf()
    {
        PoseBuffer pose = _builder.Random();
        PoseBuffer reference = _builder.Random();
        PoseBuffer additive = _builder.Empty();
        PoseBuffer output = _builder.Empty();

        PoseMath.MakeAdditive(pose, reference, additive);
        PoseMath.AddAdditive(reference, additive, 1, [], output);

        for (int joint = 0; joint < pose.JointCount; joint++)
        {
            output.GetJoint(joint).Rotation.Should().BeApproximately(pose.GetJoint(joint).Rotation, 1e-5f);
            output.GetJoint(joint).Translation.Should().BeApproximately(pose.GetJoint(joint).Translation, 1e-5f);
            output.GetJoint(joint).Scale.Should().BeApproximately(pose.GetJoint(joint).Scale, 1e-5f);
        }

        output.Channels[1].Should().BeApproximately(pose.Channels[1], 1e-5f);
    }

    [Fact]
    public void HalfAnAdditiveTurnsAJointHalfAsFar()
    {
        PoseBuffer turned = _builder.Turned("arm_l", Vector3.UnitZ, MathF.PI / 2);
        PoseBuffer rest = _builder.Rest();
        PoseBuffer additive = _builder.Empty();
        PoseBuffer output = _builder.Empty();
        PoseMath.MakeAdditive(turned, rest, additive);

        PoseMath.AddAdditive(rest, additive, 0.5f, [], output);

        int arm = _builder.Skeleton.Find("arm_l");
        Quaternion expected = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 4);
        output.GetJoint(arm).Rotation.Should().BeApproximately(expected, 1e-5f);
    }

    [Fact]
    public void PlacesJointsInTheSkeletonsSpaceAsTheirMatricesMultiplied()
    {
        PoseBuffer pose = _builder.Random();
        JointTransform[] model = new JointTransform[pose.JointCount];

        PoseMath.ToModel(pose, _builder.Skeleton.Parents, model);

        int hand = _builder.Skeleton.Find("hand_l");
        Matrix4x4 expected = Matrix4x4.Identity;
        for (int joint = hand; joint >= 0; joint = _builder.Skeleton.Parents[joint])
        {
            expected *= pose.GetJoint(joint).ToMatrix();
        }

        model[hand].Translation.Should().BeApproximately(expected.Translation, 1e-4f);
    }

    [Fact]
    public void MirroringALeftArmsRaiseRaisesTheRightArm()
    {
        PoseBuffer raised = _builder.Turned("arm_l", Vector3.UnitZ, 0.7f);
        PoseBuffer mirrored = _builder.Empty();
        PoseMirror mirror = new PoseMirror(_builder.Skeleton);

        mirror.Mirror(raised, mirrored);

        Vector3 left = _builder.ModelPosition(raised, "hand_l");
        Vector3 right = _builder.ModelPosition(mirrored, "hand_r");
        right.Should().BeApproximately(new Vector3(-left.X, left.Y, left.Z), 1e-5f);
        _builder.ModelPosition(mirrored, "hand_l").Should().BeApproximately(_builder.ModelPosition(_builder.Rest(), "hand_l"), 1e-5f);
    }

    [Fact]
    public void MirroringTwiceGivesThePoseBack()
    {
        PoseBuffer pose = _builder.Random();
        PoseBuffer once = _builder.Empty();
        PoseBuffer twice = _builder.Empty();
        PoseMirror mirror = new PoseMirror(_builder.Skeleton);

        mirror.Mirror(pose, once);
        mirror.Mirror(once, twice);

        for (int joint = 0; joint < pose.JointCount; joint++)
        {
            twice.GetJoint(joint).Rotation.Should().BeApproximately(pose.GetJoint(joint).Rotation, 1e-5f);
            twice.GetJoint(joint).Translation.Should().BeApproximately(pose.GetJoint(joint).Translation, 1e-5f);
        }
    }

    [Fact]
    public void MirrorsRigsWhoseJointsAreTurnedAtRest()
    {
        _builder.WithTurnedRest();
        PoseBuffer raised = _builder.Turned("arm_l", Vector3.UnitX, 0.9f);
        PoseBuffer mirrored = _builder.Empty();
        PoseMirror mirror = new PoseMirror(_builder.Skeleton);

        mirror.Mirror(raised, mirrored);

        Vector3 left = _builder.ModelPosition(raised, "hand_l");
        Vector3 right = _builder.ModelPosition(mirrored, "hand_r");
        right.Should().BeApproximately(new Vector3(-left.X, left.Y, left.Z), 1e-5f);
    }
}
