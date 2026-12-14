using System.Numerics;

using Arch.Core;

using FlickerVoid.EditorLegacy.Assets.Clips;
using FlickerVoid.EditorLegacy.Core.Characters;
using FlickerVoid.EditorLegacy.Core.Creators;
using FlickerVoid.EditorLegacy.Core.Overlays;
using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.Frames;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EditorLegacy.Viewports;

public sealed partial class ViewportViewModel
{
    /// <summary>How far to the right of the character its twin stands, in metres.</summary>
    private const float TwinGap = 1.2f;

    /// <summary>How far above its highest joint each side's label stands, in metres.</summary>
    private const float SideLabelRise = 0.25f;

    private readonly List<CharacterLabel> _compareLabels = [];

    /// <summary>The left's pose copied each frame, kept so drawing the compare makes no array.</summary>
    private JointTransform[] _leftPose = [];
    private Entity? _twin;

    /// <summary>The Compression tab's compare while it shows two sides, which the viewport's compare buttons change; else null.</summary>
    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    public partial ClipCompareViewModel? Compare { get; private set; }

    /// <summary>Shows the character's twin beside it, played with the compare's right preset; the character plays the left's.</summary>
    public void ShowCompare(ClipCompareViewModel compare)
    {
        Compare = compare;
        if (Creator is not { } creator || _twin is { } existing && Scene.Game.World.IsAlive(existing))
        {
            return;
        }

        World world = Scene.Game.World;
        if (!world.TryGet(creator.Root, out MeshRenderer body) || !world.TryGet(creator.Root, out Transform place))
        {
            return;
        }

        Transform beside = place with { Position = place.Position + new Vector3(TwinGap, 0, 0) };
        MeshRenderer twin = new() { Mesh = body.Mesh };
        _twin = world.Create(beside, twin, new MeshAnimator { Speed = 0 });
    }

    /// <summary>Takes the twin away and the compare's drawings with it.</summary>
    public void HideCompare()
    {
        Compare = null;
        _compareLabels.Clear();
        if (_twin is { } twin && Scene.Game.World.IsAlive(twin))
        {
            Scene.Game.World.Destroy(twin);
        }

        _twin = null;
    }

    /// <summary>Poses the twin at the time with the right's clip, or the take itself for the source.</summary>
    public void PoseTwin(string? take, float time)
    {
        if (_twin is not { } twin || Compare is not { } compare || !Scene.Game.World.IsAlive(twin))
        {
            return;
        }

        MeshAnimator animator = new() { Animation = take, Clip = compare.RightClip, Time = time, Speed = 0 };
        Scene.Game.World.Set(twin, animator);
    }

    /// <summary>Draws the right's skeleton with its errors, and puts each side's name over it.</summary>
    private void DrawCompare(OverlayBuilder overlay, CreatorMode creator, double time)
    {
        _compareLabels.Clear();
        if (Compare is not { } compare || _twin is not { } twin)
        {
            return;
        }

        World world = Scene.Game.World;
        AnimationSystem? animation = Scene.Game.Services.GetService<AnimationSystem>();
        if (animation is null || !world.IsAlive(twin) || !world.TryGet(twin, out Transform place) || !world.TryGet(creator.Root, out Transform leftPlace))
        {
            return;
        }

        if (!animation.TryGetPose(creator.Root, out Skeleton? skeleton, out ReadOnlySpan<JointTransform> left))
        {
            return;
        }

        if (_leftPose.Length != left.Length)
        {
            _leftPose = new JointTransform[left.Length];
        }

        left.CopyTo(_leftPose);
        JointTransform[] leftPose = _leftPose;
        if (!animation.TryGetPose(twin, out _, out ReadOnlySpan<JointTransform> right))
        {
            return;
        }

        IReadOnlyDictionary<string, float> errors = compare.ErrorsAt(time);
        CharacterCompareLook look = new(compare.ShowsHeat, compare.ShowsGhost, compare.Exaggerate, ClipCompressionViewModel.Allowed);
        IReadOnlyList<CharacterLabel> worst = CharacterCompareOverlay.Draw(overlay, skeleton, leftPose, right, place, errors, look);
        _compareLabels.AddRange(worst);
        float top = FindTop(leftPose);
        Vector3 above = new(0, top + SideLabelRise, 0);
        Matrix4x4 leftMatrix = leftPlace.ToMatrix();
        Matrix4x4 rightMatrix = place.ToMatrix();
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
