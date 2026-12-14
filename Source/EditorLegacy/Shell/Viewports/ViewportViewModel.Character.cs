using System.Numerics;

using Arch.Core;

using FlickerVoid.EditorLegacy.Buildings;
using FlickerVoid.EditorLegacy.Core.Buildings;
using FlickerVoid.EditorLegacy.Core.Characters;
using FlickerVoid.EditorLegacy.Core.Creators;
using FlickerVoid.EditorLegacy.Core.Overlays;
using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Animation.Frames;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Rendering.Cameras;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EditorLegacy.Viewports;

public sealed partial class ViewportViewModel
{
    private const float CharacterLabelGap = 10;

    /// <summary>How near a click must come to a joint, in pixels, to pick it.</summary>
    private const float JointReach = 16;

    private Action<string?>? _jointPicked;

    private Func<CharacterFile>? _characterFile;
    private Func<CharacterFeetPlanted>? _characterFeet;
    private Func<double>? _characterTime;
    private Action<CharacterOverlay>? _characterFocus;
    private string? _hoveredJoint;

    /// <summary>The view's size in pixels at the last frame, which framing fits into.</summary>
    private Vector2 _viewSize;

    /// <summary>How much of the view's left the blend space's or the setup's graph covers, in pixels, at the last frame.</summary>
    private float _graphCover;

    /// <summary>What the Character Tool draws over its character, which the viewport's character bar turns on and off.</summary>
    public CharacterOverlay CharacterOverlay { get; } = new();

    /// <summary>The names of the character's joints, sockets and IK targets over the view, beside each.</summary>
    public PlanLabels CharacterLabels { get; } = [];

    /// <summary>Whether the blend space's graph covers the view's left side, so the character stands in the middle of the rest.</summary>
    public bool IsBesideGraph
    {
        get;
        set
        {
            field = value;
            OnPropertyChanged(nameof(CharacterBarMargin));
        }
    }

    /// <summary>How wide the blend space's graph is, in the view's units, as its splitter leaves it.</summary>
    public double GraphWidth
    {
        get;
        set
        {
            field = value;
            OnPropertyChanged(nameof(CharacterBarMargin));
        }
    }

    /// <summary>How wide the character's bones are drawn, in centimetres.</summary>
    public double BoneCentimetres
    {
        get => Math.Round(CharacterOverlay.BoneSize * 100, 1);
        set
        {
            CharacterOverlay.BoneSize = (float)(value / 100);
            OnPropertyChanged();
        }
    }

    /// <summary>How far the character bar stands in from the view's top left: beside the blend space's graph while it covers the left.</summary>
    public Avalonia.Thickness CharacterBarMargin
    {
        get
        {
            double left = 0;
            if (IsBesideGraph)
            {
                left = GraphWidth;
            }

            return new Avalonia.Thickness(left, 0, 0, 0);
        }
    }

    /// <summary>Told what the joint the pointer comes near belongs to, such as a limb, or null as it leaves the joints.</summary>
    public event Action<CharacterLight?>? CharacterHovered;

    /// <summary>Whether a click on one of the character's joints picks it for a joint row, as the row's crosshair asked.</summary>
    public bool IsPickingJoint => _jointPicked is not null;

    /// <summary>
    /// Waits for a click on a joint of the character and gives its name to <paramref name="picked"/>; null, or Escape, gives the
    /// pick up, and a row waiting already is given none.
    /// </summary>
    public void PickJoint(Action<string?>? picked)
    {
        Action<string?>? waiting = _jointPicked;
        _jointPicked = picked;
        if (waiting is not null && waiting != picked)
        {
            waiting(null);
        }

        OnPropertyChanged(nameof(IsPickingJoint));
    }

    /// <summary>Whether the creator is making a character, which shows the character bar in the toolbar's place.</summary>
    public bool IsCharacter => _characterFile is not null;

    /// <summary>Draws the character being made with its file's sockets, targets and chains, and its feet planted as given.</summary>
    public void ShowCharacter(Func<CharacterFile> file, Func<CharacterFeetPlanted> feet, Func<double> time, Action<CharacterOverlay> focus)
    {
        _characterFile = file;
        _characterFeet = feet;
        _characterTime = time;
        _characterFocus = focus;
        CharacterFile shown = file();
        CharacterOverlay.Choose(shown);
        CharacterOverlay.PropertyChanged -= HandleCharacterOverlayChanged;
        CharacterOverlay.PropertyChanged += HandleCharacterOverlayChanged;
        PreviewCharacter();
        OnPropertyChanged(nameof(IsCharacter));
    }

    public void HideCharacter()
    {
        PickJoint(null);
        UnhoverCharacter();
        HideCompare();
        _characterFile = null;
        _characterFeet = null;
        _characterTime = null;
        _characterFocus = null;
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
        _characterFocus?.Invoke(CharacterOverlay);
        CharacterOverlay.Draw(overlay, shown, skeleton, pose, place, planted);
        double time = _characterTime?.Invoke() ?? 0;
        DrawCompare(overlay, creator, time);
    }

    /// <summary>Gives the joint nearest the click, within reach, to the row waiting for one; true while a row waits, so the click goes no further.</summary>
    private bool PressJoint(Vector2 pixel, int width, int height)
    {
        if (_jointPicked is not { } picked)
        {
            return false;
        }

        if (FindJoint(pixel, width, height) is { } joint)
        {
            _jointPicked = null;
            OnPropertyChanged(nameof(IsPickingJoint));
            picked(joint);
        }

        return true;
    }

    /// <summary>Tells what the joint nearest the pointer belongs to, as the pointer comes near another joint or leaves them.</summary>
    private void HoverCharacter(Vector2 pixel, int width, int height)
    {
        if (_characterFile is not { } file)
        {
            return;
        }

        string? joint = FindJoint(pixel, width, height, out Skeleton? skeleton);
        if (joint == _hoveredJoint)
        {
            return;
        }

        _hoveredJoint = joint;
        CharacterLight? light = null;
        if (joint is not null && skeleton is not null)
        {
            CharacterFile shown = file();
            light = CharacterLights.FindAt(shown, skeleton, joint);
        }

        CharacterHovered?.Invoke(light);
    }

    private void UnhoverCharacter()
    {
        if (_hoveredJoint is null)
        {
            return;
        }

        _hoveredJoint = null;
        CharacterHovered?.Invoke(null);
    }

    private string? FindJoint(Vector2 pixel, int width, int height) => FindJoint(pixel, width, height, out _);

    /// <summary>The name of the character's joint drawn nearest the pixel, within <see cref="JointReach"/>; null when none is that near.</summary>
    private string? FindJoint(Vector2 pixel, int width, int height, out Skeleton? found)
    {
        found = null;
        World world = Scene.Game.World;
        AnimationSystem? animation = Scene.Game.Services.GetService<AnimationSystem>();
        if (Creator is not { } creator || animation is null || !world.TryGet(creator.Root, out Transform place))
        {
            return null;
        }

        if (!animation.TryGetPose(creator.Root, out Skeleton? skeleton, out ReadOnlySpan<JointTransform> pose))
        {
            return null;
        }

        Matrix4x4 matrix = place.ToMatrix();
        int nearest = -1;
        float best = JointReach;
        for (int joint = 0; joint < pose.Length; joint++)
        {
            Vector3 at = Vector3.Transform(pose[joint].Translation, matrix);
            Vector2 drawn = Camera.Project(at, width, height);
            float apart = Vector2.Distance(drawn, pixel);
            if (apart < best)
            {
                best = apart;
                nearest = joint;
            }
        }

        if (nearest < 0)
        {
            return null;
        }

        found = skeleton;
        return skeleton.Names[nearest];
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

    /// <summary>
    /// Draws what the camera looks at in the middle of what the graph leaves of the view, every frame, so it stays there as the graph
    /// comes, goes or is resized and as the view is resized.
    /// </summary>
    private void KeepBesideGraph(int width, int height, double scaling)
    {
        float cover = 0;
        if (IsBesideGraph)
        {
            cover = (float)(GraphWidth * scaling);
        }

        _viewSize = new Vector2(width, height);
        _graphCover = cover;
        Camera.Shift = cover / 2 / Math.Max(height, 1);
    }

    /// <summary>The width over the height of what the graph leaves of the view, which framing fits into; 1 before the first frame.</summary>
    private float GetFramedAspect()
    {
        if (_viewSize.Y <= 0)
        {
            return 1;
        }

        float rest = Math.Max(_viewSize.X - _graphCover, 1);
        return rest / _viewSize.Y;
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
        int wide = Math.Max(width, 1);
        int high = Math.Max(height, 1);
        shown = PlaceLabels(CharacterOverlay.Labels, shown, eye, wide, high, scaling);
        shown = PlaceLabels(_compareLabels, shown, eye, wide, high, scaling);
        CharacterLabels.Trim(shown);
    }

    /// <summary>The icon a label of the kind shows before its name, as boards 2 and 3 draw them; none for joints and sockets.</summary>
    private static Avalonia.Media.Geometry? FindLabelIcon(CharacterLabelKind kind)
    {
        switch (kind)
        {
            case CharacterLabelKind.Target:
                return LucideIcons.Target;
            case CharacterLabelKind.Limb:
                return LucideIcons.Limb;
            case CharacterLabelKind.Look:
                return LucideIcons.Eye;
            case CharacterLabelKind.Feet:
                return LucideIcons.Walk;
            case CharacterLabelKind.Chain:
                return LucideIcons.Wind;
            case CharacterLabelKind.Proxy:
                return LucideIcons.Physics;
            default:
                return null;
        }
    }

    /// <summary>Places the labels in front of the camera after the ones shown already, and gives how many are shown now.</summary>
    private int PlaceLabels(IReadOnlyList<CharacterLabel> labels, int shown, Vector3 eye, int width, int height, double scaling)
    {
        for (int index = 0; index < labels.Count; index++)
        {
            CharacterLabel label = labels[index];
            Vector3 toLabel = label.Point - Camera.Position;
            if (Camera.Projection == CameraProjection.Perspective && Vector3.Dot(toLabel, eye) <= 0)
            {
                continue;
            }

            Vector2 pixel = Camera.Project(label.Point, width, height);
            Vector2 size = PlanTagLayout.Measure(label.Text, "");
            Vector2 centre = (pixel / (float)scaling) + new Vector2((size.X / 2) + CharacterLabelGap, 0);
            PlanLabelKind kind = label.Kind is CharacterLabelKind.Target or CharacterLabelKind.Limb or CharacterLabelKind.Chain ? PlanLabelKind.Drag : PlanLabelKind.Dimension;
            Avalonia.Media.Geometry? icon = FindLabelIcon(label.Kind);
            CharacterLabels.Place(shown, centre.X, centre.Y, label.Text, label.Note, kind, icon);
            shown++;
        }

        return shown;
    }
}
