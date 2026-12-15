using System.Numerics;

using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Graphs.Nodes;
using Straylight.Framework.Gameplay.Animation.Playables;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Tests.Procedural;

public sealed class WarpNodeTests
{
    private const string Sit = "Sit.fvclip";
    private const string Grab = "Grab.fvclip";

    [Fact]
    public void BringsTheRootOntoTheTargetWhenTheWindowCloses()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new WarpNode());
        Vector3 seat = new(0.5f, 0, 1.6f);

        JointTransform place = Walk(instance, seat, 90);

        place.Translation.Should().BeApproximately(seat, 0.01f);
    }

    [Fact]
    public void LeavesTheRootMotionOutsideTheWindow()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new WarpNode());

        JointTransform place = Walk(instance, new Vector3(0.5f, 0, 1.6f), 24);

        place.Translation.Should().BeApproximately(new Vector3(0, 0, 0.4f), 1e-3f);
    }

    [Fact]
    public void TurnsTheRootToTheTargetsRotation()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new WarpNode());
        Quaternion facing = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 1.2f);

        JointTransform place = Walk(instance, new Vector3(0.5f, 0, 1.6f), 90, facing);

        place.Rotation.Should().BeApproximately(facing, 1e-2f);
    }

    [Fact]
    public void BringsAJointToTheTargetByTheEndOfItsWindow()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new WarpNode(), Grab);
        (ProceduralNodeTestsBuilder unwarped, PoseGraphInstance still) = Build(new WarpNode { Weight = 0 }, Grab);
        Vector3 handle = new(0.6f, 1.3f, 0.3f);
        instance.Inputs.SetTarget("Handle", new RigTarget(handle, Quaternion.Identity, false, 1));
        ModelPose pose = builder.Rest();
        ModelPose before = unwarped.Rest();

        for (int frame = 0; frame < 30; frame++)
        {
            pose = builder.Run(instance);
            before = unwarped.Run(still);
        }

        int hand = builder.Joint("hand_l");
        Vector3 halfway = Vector3.Lerp(before.GetPosition(hand), handle, 0.5f);
        pose.GetPosition(hand).Should().BeApproximately(halfway, 1e-3f);
    }

    private static (ProceduralNodeTestsBuilder Builder, PoseGraphInstance Instance) Build(WarpNode node, string clip = Sit)
    {
        ClipOptions sit = new()
        {
            RootMotion = RootMotionMode.Animation,
            Loop = false,
            Warps = [new ClipWarp("", "Seat", 0.5f, 1.5f, WarpChannels.Both)],
        };
        ClipOptions grab = new() { Loop = false, Warps = [new ClipWarp("hand_l", "Handle", 0, 1, WarpChannels.Position)] };
        ProceduralNodeTestsBuilder builder = new ProceduralNodeTestsBuilder()
            .WithClip(Sit, shape => shape.WithRootTravel(new Vector3(0, 0, 1)).WithOptions(sit))
            .WithClip(Grab, shape => shape.WithOptions(grab))
            .With(node);
        PoseGraphInstance instance = builder.BuildInstance();
        instance.Play(ProceduralNodeTestsBuilder.Scope, new ClipPlayable(builder.Bind(clip)));
        return (builder, instance);
    }

    /// <summary>Plays frames of a sixtieth of a second, moving the character by its root motion, the target fixed in the world.</summary>
    private static JointTransform Walk(PoseGraphInstance instance, Vector3 seat, int frames, Quaternion? facing = null)
    {
        JointTransform place = JointTransform.Identity;
        Quaternion turned = facing ?? Quaternion.Identity;
        for (int frame = 0; frame < frames; frame++)
        {
            instance.Inputs.Place = place;
            Vector3 local = instance.Inputs.ToSkeleton(seat);
            Quaternion localTurn = instance.Inputs.ToSkeleton(turned);
            instance.Inputs.SetTarget("Seat", new RigTarget(local, localTurn, facing.HasValue, 1));
            instance.Update(1 / 60f);
            instance.Evaluate();
            JointTransform motion = instance.RootMotion;
            Vector3 moved = place.Translation + Vector3.Transform(motion.Translation, place.Rotation);
            Quaternion rotation = Quaternion.Normalize(place.Rotation * motion.Rotation);
            place = new JointTransform(rotation, moved, Vector3.One);
        }

        return place;
    }
}
