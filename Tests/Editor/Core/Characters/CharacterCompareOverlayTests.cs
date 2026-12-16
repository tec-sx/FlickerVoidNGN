using System.Numerics;

using Straylight.Editor.Core.Characters;
using Straylight.Editor.Core.Overlays;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Editor.Core.Tests.Characters;

public sealed class CharacterCompareOverlayTests
{
    private static readonly Transform Right = Place(new Vector3(2, 0, 0));

    private readonly CharacterOverlayTestsBuilder _builder = new();

    [Fact]
    public void HeatLabelsTheTwoWorstJointsWithTheirErrorWhereExaggerationDrawsThem()
    {
        JointTransform[] left = Pose();
        JointTransform[] right = Pose();
        right[3] = new JointTransform(right[3].Rotation, right[3].Translation + new Vector3(0, 0.0008f, 0), right[3].Scale);
        Dictionary<string, float> errors = new() { ["hand_r"] = 0.0008f, ["head"] = 0.0006f, ["spine"] = 0.0001f };
        OverlayBuilder overlay = new();

        IReadOnlyList<CharacterLabel> labels = CharacterCompareOverlay.Draw(overlay, _builder.Skeleton, left, right, Right, errors, new CharacterCompareLook(true, false, 20, 0.001f));

        labels.Select(static label => label.Text).Should().Equal("hand_r 0.8 mm", "head 0.6 mm");
        Vector3.Distance(labels[0].Point, new Vector3(1.6f, 1.3f + 0.016f, 0)).Should().BeLessThan(1e-4f);
        overlay.Vertices.Length.Should().BeGreaterThan(0);
    }

    [Fact]
    public void TheGhostDrawsTheLeftsSkeletonOverTheRightsAndNoHeatLabelsNothing()
    {
        JointTransform[] pose = Pose();
        Dictionary<string, float> errors = new() { ["hand_r"] = 0.0008f };
        OverlayBuilder plain = new();
        OverlayBuilder ghosted = new();

        IReadOnlyList<CharacterLabel> labels = CharacterCompareOverlay.Draw(plain, _builder.Skeleton, pose, pose, Right, errors, new CharacterCompareLook(false, false, 1, 0.001f));
        CharacterCompareOverlay.Draw(ghosted, _builder.Skeleton, pose, pose, Right, errors, new CharacterCompareLook(false, true, 1, 0.001f));

        labels.Should().BeEmpty();
        ghosted.Vertices.Length.Should().BeGreaterThan(plain.Vertices.Length);
    }

    /// <summary>The test skeleton's rest pose in the model's space.</summary>
    private JointTransform[] Pose() => _builder.Skeleton.ModelRestPose.ToArray();

    private static Transform Place(Vector3 position)
    {
        Transform place = Transform.Identity;
        place.Position = position;
        return place;
    }
}
