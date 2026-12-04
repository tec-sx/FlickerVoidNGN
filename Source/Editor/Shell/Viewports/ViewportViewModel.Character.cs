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
using FlickerVoid.Engine.Rendering.Meshes;
using FlickerVoid.Engine.Runtime.Components;

namespace FlickerVoid.Editor.Viewports;

public sealed partial class ViewportViewModel
{
    private const float CharacterLabelGap = 10;

    private Func<CharacterFile>? _characterFile;
    private Func<CharacterFeetPlanted>? _characterFeet;
    private Func<double>? _characterTime;

    /// <summary>What the Character Tool draws over its character, which the viewport's character bar turns on and off.</summary>
    public CharacterOverlay CharacterOverlay { get; } = new();

    /// <summary>The names of the character's joints, sockets and IK targets over the view, beside each.</summary>
    public PlanLabels CharacterLabels { get; } = [];

    /// <summary>Whether the creator is making a character, which shows the character bar in the toolbar's place.</summary>
    public bool IsCharacter => _characterFile is not null;

    /// <summary>Draws the character being made with its file's sockets, targets and chains, and its feet planted as given.</summary>
    public void ShowCharacter(Func<CharacterFile> file, Func<CharacterFeetPlanted> feet, Func<double> time)
    {
        _characterFile = file;
        _characterFeet = feet;
        _characterTime = time;
        CharacterFile shown = file();
        CharacterOverlay.Choose(shown);
        CharacterOverlay.PropertyChanged -= HandleCharacterOverlayChanged;
        CharacterOverlay.PropertyChanged += HandleCharacterOverlayChanged;
        PreviewCharacter();
        OnPropertyChanged(nameof(IsCharacter));
    }

    public void HideCharacter()
    {
        HideCompare();
        _characterFile = null;
        _characterFeet = null;
        _characterTime = null;
        CharacterOverlay.PropertyChanged -= HandleCharacterOverlayChanged;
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
        if (CharacterOverlay.Levels.Count != shown.Lods.Count + 2)
        {
            CharacterOverlay.OfferLevels(shown);
        }

        CharacterFeetPlanted planted = feet();
        CharacterOverlay.Draw(overlay, shown, skeleton, pose, place, planted);
        double time = _characterTime?.Invoke() ?? 0;
        DrawCompare(overlay, creator, time);
    }

    private void HandleCharacterOverlayChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CharacterOverlay.Preview))
        {
            PreviewCharacter();
        }
    }

    /// <summary>Draws the character at the level of detail and with the skinning the character bar chose.</summary>
    private void PreviewCharacter()
    {
        if (Creator is not { } creator)
        {
            return;
        }

        World world = Scene.Game.World;
        MeshPreview preview = CharacterOverlay.Preview;
        if (world.Has<MeshPreview>(creator.Root))
        {
            world.Set(creator.Root, preview);
            return;
        }

        world.Add(creator.Root, preview);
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
        IEnumerable<CharacterLabel> labels = CharacterOverlay.Labels.Concat(_compareLabels);
        foreach (CharacterLabel label in labels)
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
