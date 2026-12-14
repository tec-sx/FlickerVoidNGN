using System.Numerics;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

using FlickerVoid.EditorLegacy.Controls;
using FlickerVoid.EditorLegacy.Core.Setups.Live;

namespace FlickerVoid.EditorLegacy.Setups;

/// <summary>
/// A live character's pose drawn from three quarters on, as in the setup editor's preview (boards 10 to 13): each bone as a soft
/// limb under a light line, the joints as dots, standing on a faint floor line, scaled so the tallest and widest the pose has stood fit.
/// </summary>
public sealed class SetupPosePreview : Control
{
    public static readonly StyledProperty<LivePose?> PoseProperty = AvaloniaProperty.Register<SetupPosePreview, LivePose?>(nameof(Pose));

    /// <summary>The angle the pose is seen from, about the up axis.</summary>
    private const float Yaw = 1.1f;

    private const double Inset = 14;

    private float _tallest;

    private float _widest;

    static SetupPosePreview()
    {
        AffectsRender<SetupPosePreview>(PoseProperty);
    }

    public LivePose? Pose
    {
        get => GetValue(PoseProperty);
        set => SetValue(PoseProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        if (Pose is not { Joints.Length: > 0 } pose)
        {
            return;
        }

        Color ink = ThemeColors.Find(this, "EditorTextBrush");
        Color hint = ThemeColors.Find(this, "EditorHintBrush");
        SolidColorBrush limbBrush = new(hint, 0.3);
        SolidColorBrush boneBrush = new(ink, 0.8);
        SolidColorBrush floorBrush = new(hint, 0.2);
        SolidColorBrush jointBrush = new(ink);
        Pen limb = new(limbBrush, 9, lineCap: PenLineCap.Round);
        Pen bone = new(boneBrush, 1.2, lineCap: PenLineCap.Round);
        Pen floor = new(floorBrush, 1);
        Vector2[] flat = Flatten(pose.Joints, out float low, out float high, out float middle, out float width);
        _tallest = MathF.Max(_tallest, high - low);
        _widest = MathF.Max(_widest, width);
        double upright = (Bounds.Height - (Inset * 2)) / MathF.Max(_tallest, 1e-3f);
        double across = (Bounds.Width - (Inset * 2)) / MathF.Max(_widest, 1e-3f);
        double scale = Math.Min(upright, across);
        double floorY = Bounds.Height - Inset;
        double centerX = Bounds.Width / 2;
        Point ToScreen(Vector2 point) => new(centerX + ((point.X - middle) * scale), floorY - ((point.Y - low) * scale));

        context.DrawLine(floor, new Point(centerX - (Bounds.Width * 0.3), floorY), new Point(centerX + (Bounds.Width * 0.3), floorY));
        for (int joint = 0; joint < flat.Length; joint++)
        {
            int parent = pose.Parents[joint];
            if (parent >= 0)
            {
                context.DrawLine(limb, ToScreen(flat[parent]), ToScreen(flat[joint]));
            }
        }

        for (int joint = 0; joint < flat.Length; joint++)
        {
            int parent = pose.Parents[joint];
            Point at = ToScreen(flat[joint]);
            if (parent >= 0)
            {
                context.DrawLine(bone, ToScreen(flat[parent]), at);
            }

            context.DrawEllipse(jointBrush, null, at, 1.6, 1.6);
        }
    }

    /// <summary>The joints seen from <see cref="Yaw"/>: across and up, with the lowest and highest heights, the middle across and the width.</summary>
    private static Vector2[] Flatten(Vector3[] joints, out float low, out float high, out float middle, out float width)
    {
        float cos = MathF.Cos(Yaw);
        float sin = MathF.Sin(Yaw);
        Vector2[] flat = new Vector2[joints.Length];
        low = float.MaxValue;
        high = float.MinValue;
        float left = float.MaxValue;
        float right = float.MinValue;
        for (int index = 0; index < joints.Length; index++)
        {
            Vector3 joint = joints[index];
            Vector2 seen = new((joint.X * cos) + (joint.Z * sin), joint.Y);
            flat[index] = seen;
            low = MathF.Min(low, seen.Y);
            high = MathF.Max(high, seen.Y);
            left = MathF.Min(left, seen.X);
            right = MathF.Max(right, seen.X);
        }

        middle = (left + right) / 2;
        width = right - left;
        return flat;
    }
}
