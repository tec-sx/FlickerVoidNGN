using System.Numerics;

using Arch.Core;

using FlickerVoid.Editor.Buildings;
using FlickerVoid.Editor.Core.Buildings;
using FlickerVoid.Editor.Core.Characters;
using FlickerVoid.Editor.Core.Creators;
using FlickerVoid.Editor.Core.Overlays;
using FlickerVoid.Engine.Animation.Characters;
using FlickerVoid.Engine.Animation.Frames;
using FlickerVoid.Engine.Animation.Skeletons;
using FlickerVoid.Engine.Rendering.Cameras;
using FlickerVoid.Engine.Runtime.Components;

namespace FlickerVoid.Editor.Viewports;

public sealed partial class ViewportViewModel
{
    private const float CharacterLabelGap = 10;

    private Func<CharacterFile>? _characterFile;
    private Func<CharacterFeetPlanted>? _characterFeet;

    /// <summary>What the Character Tool draws over its character, which the viewport's character bar turns on and off.</summary>
    public CharacterOverlay CharacterOverlay { get; } = new();

    /// <summary>The names of the character's joints, sockets and IK targets over the view, beside each.</summary>
    public PlanLabels CharacterLabels { get; } = [];

    /// <summary>Whether the creator is making a character, which shows the character bar in the toolbar's place.</summary>
    public bool IsCharacter => _characterFile is not null;

    /// <summary>Draws the character being made with its file's sockets, targets and chains, and its feet planted as given.</summary>
    public void ShowCharacter(Func<CharacterFile> file, Func<CharacterFeetPlanted> feet)
    {
        _characterFile = file;
        _characterFeet = feet;
        OnPropertyChanged(nameof(IsCharacter));
    }

    public void HideCharacter()
    {
        _characterFile = null;
        _characterFeet = null;
        CharacterLabels.Clear();
        OnPropertyChanged(nameof(IsCharacter));
    }

    private void DrawCharacter(OverlayBuilder overlay, CreatorMode creator)
    {
        if (_characterFile is not { } file || _characterFeet is not { } feet)
        {
            return;
        }

        World world = Scene.Game.World;
        AnimationSystem? animation = Scene.Game.Services.GetService<AnimationSystem>();
        if (animation is null || !world.TryGet(creator.Root, out Transform place))
        {
            return;
        }

        if (!animation.TryGetPose(creator.Root, out Skeleton? skeleton, out ReadOnlySpan<JointTransform> pose))
        {
            return;
        }

        CharacterFile shown = file();
        CharacterFeetPlanted planted = feet();
        CharacterOverlay.Draw(overlay, shown, skeleton, pose, place, planted);
    }

    /// <summary>Places the names the last draw gave beside their points, the ones behind the camera left out.</summary>
    private void PlaceCharacterLabels(int width, int height, double scaling)
    {
        if (!IsCharacter)
        {
            return;
        }

        int shown = 0;
        Vector3 eye = Camera.Forward;
        foreach (CharacterLabel label in CharacterOverlay.Labels)
        {
            Vector3 toLabel = label.Point - Camera.Position;
            if (Camera.Projection == CameraProjection.Perspective && Vector3.Dot(toLabel, eye) <= 0)
            {
                continue;
            }

            Vector2 pixel = Camera.Project(label.Point, Math.Max(width, 1), Math.Max(height, 1));
            Vector2 size = PlanTagLayout.Measure(label.Text, "");
            Vector2 centre = (pixel / (float)scaling) + new Vector2((size.X / 2) + CharacterLabelGap, 0);
            PlanLabelKind kind = label.Kind == CharacterLabelKind.Target ? PlanLabelKind.Drag : PlanLabelKind.Dimension;
            CharacterLabels.Place(shown, centre.X, centre.Y, label.Text, "", kind);
            shown++;
        }

        CharacterLabels.Trim(shown);
    }
}
