using System.Numerics;

using Straylight.Editor.Assets.Clips;
using Straylight.Editor.Core.Characters;
using Straylight.Editor.Core.Overlays;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Entities;

namespace Straylight.Editor.Viewports;

public sealed partial class ViewportViewModel
{
    /// <summary>How far to the right of the character its twin stands, in metres.</summary>
    /// <summary>How far above its highest joint each side's label stands, in metres.</summary>
    private const float SideLabelRise = 0.25f;

    private readonly List<CharacterLabel> _compareLabels = [];

    /// <summary>The left's pose copied each frame, kept so drawing the compare makes no array.</summary>
    private JointTransform[] _leftPose = [];

    /// <summary>The Compression tab's compare while it is on: the character plays the left preset, its twin beside it the right (board 7).</summary>
    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    public partial ClipCompareViewModel? Compare { get; private set; }

    /// <summary>Stands the character's twin beside it, playing the clip compressed with the compare's right preset.</summary>
    public void ShowCompare(ClipCompareViewModel compare)
    {
        Compare = compare;
        PoseTwin(null, 0);
    }

    public void HideCompare()
    {
        Compare = null;
        _compareLabels.Clear();
        Creator?.HideCompare();
    }

    /// <summary>Gives the twin and the character the compare's two clips, held at the time with the character's.</summary>
    public void PoseTwin(string? take, float time)
    {
        if (Creator is not { } creator || Compare is not { } compare)
        {
            return;
        }

        Straylight.Framework.Gameplay.Animation.Clips.Clip? left = compare.LeftClip;
        if (compare.RightClip is not { } right)
        {
            creator.HideCompare();
            return;
        }

        if (!ReferenceEquals(left, _shownLeft) || !ReferenceEquals(right, _shownRight))
        {
            _shownLeft = left;
            _shownRight = right;
            creator.ShowCompare(left, right);
        }

        creator.Hold(time);
    }

    private Straylight.Framework.Gameplay.Animation.Clips.Clip? _shownLeft;
    private Straylight.Framework.Gameplay.Animation.Clips.Clip? _shownRight;

    private void DrawCompare(OverlayBuilder overlay, CharacterStage creator, double time)
    {
        _compareLabels.Clear();
        if (Compare is not { } compare)
        {
            return;
        }

        Skeleton? skeleton;
        ReadOnlySpan<JointTransform> left;
        if (!creator.TryGetPose(out skeleton, out left) || skeleton is null)
        {
            return;
        }

        if (_leftPose.Length != left.Length)
        {
            _leftPose = new JointTransform[left.Length];
        }

        left.CopyTo(_leftPose);
        JointTransform[] leftPose = _leftPose;
        ReadOnlySpan<JointTransform> right;
        if (!creator.TryGetTwinPose(out right))
        {
            return;
        }

        Transform place = creator.TwinPlace;
        Transform leftPlace = creator.Place;
        IReadOnlyDictionary<string, float> errors = compare.ErrorsAt(time);
        CharacterCompareLook look = new(compare.ShowsHeat, compare.ShowsGhost, compare.Exaggerate, ClipCompressionViewModel.Allowed);
        IReadOnlyList<CharacterLabel> worst = CharacterCompareOverlay.Draw(overlay, skeleton, leftPose, right, place, errors, look);
        _compareLabels.AddRange(worst);
        float top = FindTop(leftPose);
        Vector3 above = new(0, top + SideLabelRise, 0);
        Matrix4x4 leftMatrix = CharacterPlace.ToMatrix(leftPlace);
        Matrix4x4 rightMatrix = CharacterPlace.ToMatrix(place);
        Vector3 leftTop = Vector3.Transform(above, leftMatrix);
        Vector3 rightTop = Vector3.Transform(above, rightMatrix);
        _compareLabels.Add(new CharacterLabel(leftTop, compare.LeftLabel, CharacterLabelKind.Joint));
        _compareLabels.Add(new CharacterLabel(rightTop, compare.RightLabel, CharacterLabelKind.Joint));
    }

    private static float FindTop(JointTransform[] pose)
    {
        float top = 0;
        foreach (JointTransform joint in pose)
        {
            top = Math.Max(top, joint.Translation.Y);
        }

        return top;
    }
}
