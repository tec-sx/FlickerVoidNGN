
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

using FlickerVoid.EditorLegacy.Controls;

using Vector2 = System.Numerics.Vector2;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>
/// Draws the New character preview's body (board 16): each bone's flesh as a translucent rounded stroke and its bone as a line
/// with a dot at each joint, in the theme's text colour, from 0 to 1 across and down the control.
/// </summary>
public sealed class CharacterSketch : Control
{
    public static readonly StyledProperty<IReadOnlyList<SketchBone>?> BonesProperty =
        AvaloniaProperty.Register<CharacterSketch, IReadOnlyList<SketchBone>?>(nameof(Bones));

    public static readonly StyledProperty<bool> ShowsMeshProperty = AvaloniaProperty.Register<CharacterSketch, bool>(nameof(ShowsMesh), true);

    public static readonly StyledProperty<bool> ShowsSkeletonProperty = AvaloniaProperty.Register<CharacterSketch, bool>(nameof(ShowsSkeleton), true);

    private const double BoneWidth = 1.5;
    private const double JointRadius = 2.5;

    /// <summary>Bones shorter than this on screen, such as the spine's, get no dot of their own.</summary>
    private const double ShortestDotted = 9;

    static CharacterSketch()
    {
        AffectsRender<CharacterSketch>(BonesProperty, ShowsMeshProperty, ShowsSkeletonProperty);
    }

    public IReadOnlyList<SketchBone>? Bones
    {
        get => GetValue(BonesProperty);
        set => SetValue(BonesProperty, value);
    }

    public bool ShowsMesh
    {
        get => GetValue(ShowsMeshProperty);
        set => SetValue(ShowsMeshProperty, value);
    }

    public bool ShowsSkeleton
    {
        get => GetValue(ShowsSkeletonProperty);
        set => SetValue(ShowsSkeletonProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        if (Bones is not { Count: > 0 } bones)
        {
            return;
        }

        Size bounds = Bounds.Size;
        if (ShowsMesh)
        {
            Color text = ThemeColors.Find(this, "EditorMutedTextBrush");
            Color flesh = ThemeColors.Fade(text, 0.4);
            SolidColorBrush brush = new(flesh);
            foreach (SketchBone bone in bones)
            {
                double thickness = Math.Max(bone.Radius * 2 * bounds.Height, 1);
                Pen pen = new(brush, thickness, lineCap: PenLineCap.Round);
                Point from = Place(bone.From, bounds);
                Point to = Place(bone.To, bounds);
                context.DrawLine(pen, from, to);
            }
        }

        if (!ShowsSkeleton)
        {
            return;
        }

        Color ink = ThemeColors.Find(this, "EditorTextBrush");
        Color line = ThemeColors.Fade(ink, 0.75);
        Pen bonePen = new(new SolidColorBrush(line), BoneWidth, lineCap: PenLineCap.Round);
        SolidColorBrush joint = new(ink);
        foreach (SketchBone bone in bones)
        {
            Point from = Place(bone.From, bounds);
            Point to = Place(bone.To, bounds);
            context.DrawLine(bonePen, from, to);
            Vector length = to - from;
            if (length.Length >= ShortestDotted)
            {
                context.DrawEllipse(joint, null, from, JointRadius, JointRadius);
                context.DrawEllipse(joint, null, to, JointRadius, JointRadius);
            }
        }
    }

    private static Point Place(Vector2 point, Size bounds) => new(point.X * bounds.Width, point.Y * bounds.Height);
}
