using System.Globalization;
using System.Numerics;

using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.Editor.Core.Overlays;
using FlickerVoid.Engine.Animation.Characters;
using FlickerVoid.Engine.Animation.Skeletons;
using FlickerVoid.Engine.Rendering.Meshes;
using FlickerVoid.Engine.Runtime.Components;

namespace FlickerVoid.Editor.Core.Characters;

/// <summary>
/// What the Character Tool draws over its character in the viewport (board 1's overlay buttons): the joints and their names, the
/// sockets, the footprints, the IK targets, the jiggle chains' cones and the proxies, and the bounds, each shown or not, and the
/// level of detail and skinning it is drawn with.
/// </summary>
public sealed partial class CharacterOverlay : ObservableObject
{
    private const string LeftFoot = "foot_l";
    private const string RightFoot = "foot_r";
    private const float JointRadius = 3;
    private const float TargetPixels = 7;
    private const float FootWidth = 0.1f;
    private const float FootLength = 0.26f;

    public const float DefaultBoneSize = 0.012f;

    /// <summary>Where along a bone it is widest, as a share of its length from its parent joint.</summary>
    private const float BoneWaist = 0.15f;
    private const float BoneLongest = 0.2f;

    private static readonly Vector4 BoneColor = new(0.9f, 0.85f, 0.75f, 0.85f);
    private static readonly Vector4 BoneFill = new(0.9f, 0.85f, 0.75f, 0.22f);
    private static readonly Vector4 AccentColor = EditorIcons.SelectedColor;
    private static readonly Vector4 FootColor = new(0.45f, 0.75f, 0.7f, 0.9f);
    private static readonly Vector4 PlantedColor = new(0.45f, 0.75f, 0.7f, 0.35f);
    private static readonly Vector4 JiggleColor = new(0.7f, 0.55f, 0.9f, 0.9f);
    private static readonly Vector4 BoundsColor = new(0.9f, 0.85f, 0.75f, 0.5f);

    private readonly List<CharacterLabel> _labels = [];

    [ObservableProperty]
    public partial bool ShowsJoints { get; set; } = true;

    /// <summary>How wide a bone is drawn at its widest, in metres; a short bone is drawn no wider than a fifth of its length.</summary>
    [ObservableProperty]
    public partial float BoneSize { get; set; } = DefaultBoneSize;

    [ObservableProperty]
    public partial bool ShowsNames { get; set; }

    [ObservableProperty]
    public partial bool ShowsSockets { get; set; } = true;

    [ObservableProperty]
    public partial bool ShowsFootprints { get; set; } = true;

    [ObservableProperty]
    public partial bool ShowsIkTargets { get; set; } = true;

    [ObservableProperty]
    public partial bool ShowsJiggle { get; set; }

    [ObservableProperty]
    public partial bool ShowsBounds { get; set; }

    /// <summary>The levels of detail the viewport can force, Auto first (by size on screen).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Preview))]
    public partial IReadOnlyList<string> Levels { get; private set; } = ["Auto"];

    /// <summary>The level shown, as its place in <see cref="Levels"/>: 0 is Auto, 1 the model itself.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Preview))]
    public partial int LevelIndex { get; set; }

    /// <summary>The skinning methods, in <see cref="SkinMethod"/>'s order.</summary>
    public static IReadOnlyList<string> Methods { get; } = ["Dual quaternion", "Linear", "Mixed"];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Preview))]
    public partial int MethodIndex { get; set; }

    /// <summary>The level of detail and skinning the character is drawn with.</summary>
    public MeshPreview Preview
    {
        get
        {
            int method = Math.Clamp(MethodIndex, 0, Methods.Count - 1);
            return new MeshPreview(LevelIndex - 1, (SkinMethod)method);
        }
    }

    /// <summary>Offers the file's levels of detail and shows its own skinning.</summary>
    public void Choose(CharacterFile file)
    {
        OfferLevels(file);
        MethodIndex = (int)file.Skinning.Method;
    }

    /// <summary>Offers the file's levels of detail, keeping the one shown while it still is.</summary>
    public void OfferLevels(CharacterFile file)
    {
        List<string> levels = ["Auto"];
        for (int level = 0; level <= file.Lods.Count; level++)
        {
            levels.Add(level.ToString(CultureInfo.InvariantCulture));
        }

        int shown = LevelIndex;
        Levels = levels;
        LevelIndex = shown < levels.Count ? shown : 0;
    }

    /// <summary>The names the last draw placed, for the viewport to show over it.</summary>
    public IReadOnlyList<CharacterLabel> Labels => _labels;

    /// <summary>Draws what is shown of the character posed in <paramref name="pose"/> (the model's space) where <paramref name="place"/> stands it.</summary>
    public void Draw(OverlayBuilder overlay, CharacterFile file, Skeleton skeleton, ReadOnlySpan<JointTransform> pose, in Transform place, CharacterFeetPlanted planted)
    {
        _labels.Clear();
        Matrix4x4 world = place.ToMatrix();
        Vector3[] points = new Vector3[pose.Length];
        Quaternion[] turns = new Quaternion[pose.Length];
        for (int joint = 0; joint < pose.Length; joint++)
        {
            points[joint] = Vector3.Transform(pose[joint].Translation, world);
            turns[joint] = place.Rotation * pose[joint].Rotation;
        }

        if (ShowsJoints)
        {
            DrawBones(overlay, skeleton, points, BoneSize);
        }

        if (ShowsNames)
        {
            for (int joint = 0; joint < points.Length; joint++)
            {
                _labels.Add(new CharacterLabel(points[joint], skeleton.Names[joint], CharacterLabelKind.Joint));
            }
        }

        if (ShowsSockets)
        {
            DrawSockets(overlay, file, skeleton, points, turns);
        }

        if (ShowsFootprints)
        {
            DrawFootprints(overlay, file, skeleton, points, place, planted);
        }

        if (ShowsIkTargets)
        {
            DrawTargets(overlay, file, skeleton, points);
        }

        if (ShowsJiggle)
        {
            DrawJiggle(overlay, file, skeleton, points, turns);
        }

        if (ShowsBounds)
        {
            DrawBounds(overlay, file, skeleton, points);
        }
    }

    /// <summary>
    /// Draws each bone as Maya and Unreal do: a slim double pyramid from its parent joint to its own, widest a little way from the
    /// parent, filled faintly and outlined, with a dot at each joint.
    /// </summary>
    private static void DrawBones(OverlayBuilder overlay, Skeleton skeleton, Vector3[] points, float size)
    {
        ReadOnlySpan<int> parents = skeleton.Parents;
        Span<Vector3> corners = stackalloc Vector3[4];
        for (int joint = 0; joint < points.Length; joint++)
        {
            int parent = parents[joint];
            overlay.AddDot(points[joint], JointRadius, BoneColor);
            if (parent < 0)
            {
                continue;
            }

            Vector3 from = points[parent];
            Vector3 to = points[joint];
            Vector3 along = to - from;
            float length = along.Length();
            if (length < 1e-5f)
            {
                continue;
            }

            Vector3 axis = along / length;
            float width = MathF.Min(size, length * BoneLongest);
            Vector3 side = FindSide(axis) * width;
            Vector3 up = Vector3.Cross(axis, side);
            Vector3 waist = from + (along * BoneWaist);
            corners[0] = waist + side;
            corners[1] = waist + up;
            corners[2] = waist - side;
            corners[3] = waist - up;
            for (int corner = 0; corner < 4; corner++)
            {
                Vector3 next = corners[(corner + 1) % 4];
                overlay.AddTriangle(from, corners[corner], next, BoneFill);
                overlay.AddTriangle(to, next, corners[corner], BoneFill);
                overlay.AddLine(from, corners[corner], BoneColor, OverlayLines.Thin);
                overlay.AddLine(to, corners[corner], BoneColor, OverlayLines.Thin);
                overlay.AddLine(corners[corner], next, BoneColor, OverlayLines.Thin);
            }
        }
    }

    /// <summary>A unit direction across the axis, from whichever world axis lies least along it.</summary>
    private static Vector3 FindSide(Vector3 axis)
    {
        Vector3 across = Vector3.UnitY;
        if (MathF.Abs(axis.Y) > 0.9f)
        {
            across = Vector3.UnitX;
        }

        Vector3 side = Vector3.Cross(axis, across);
        return Vector3.Normalize(side);
    }

    private void DrawSockets(OverlayBuilder overlay, CharacterFile file, Skeleton skeleton, Vector3[] points, Quaternion[] turns)
    {
        foreach ((string name, CharacterSocket socket) in file.Sockets)
        {
            int joint = skeleton.Find(socket.Joint);
            if (joint < 0 || joint >= points.Length)
            {
                continue;
            }

            Vector3 offset = Vector3.Transform(socket.Offset, turns[joint]);
            Vector3 at = points[joint] + offset;
            overlay.AddLine(points[joint], at, AccentColor, OverlayLines.Thin);
            overlay.AddDot(at, JointRadius, AccentColor);
            _labels.Add(new CharacterLabel(at, name, CharacterLabelKind.Socket));
        }
    }

    /// <summary>A footprint on the ground under each foot, along the way the character faces, filled while the foot is planted.</summary>
    private static void DrawFootprints(OverlayBuilder overlay, CharacterFile file, Skeleton skeleton, Vector3[] points, in Transform place, CharacterFeetPlanted planted)
    {
        string left = file.Ik.Feet.Left.Length > 0 ? file.Ik.Feet.Left : LeftFoot;
        string right = file.Ik.Feet.Right.Length > 0 ? file.Ik.Feet.Right : RightFoot;
        Vector3 forward = Vector3.Transform(Vector3.UnitZ, place.Rotation);
        Vector3 side = Vector3.Transform(Vector3.UnitX, place.Rotation);
        DrawFootprint(overlay, skeleton.Find(left), points, place.Position.Y, forward, side, planted.Left);
        DrawFootprint(overlay, skeleton.Find(right), points, place.Position.Y, forward, side, planted.Right);
    }

    private static void DrawFootprint(OverlayBuilder overlay, int joint, Vector3[] points, float ground, Vector3 forward, Vector3 side, bool isPlanted)
    {
        if (joint < 0 || joint >= points.Length)
        {
            return;
        }

        Vector3 centre = points[joint] with { Y = ground };
        Vector3 along = forward * (FootLength / 2);
        Vector3 across = side * (FootWidth / 2);
        Span<Vector3> corners = [centre - along - across, centre - along + across, centre + along + across, centre + along - across];
        if (isPlanted)
        {
            overlay.AddFill(corners, PlantedColor);
        }

        overlay.AddLoop(corners, FootColor, OverlayLines.Thin);
    }

    /// <summary>A target at the end of each IK limb and on each animation-driven target joint, named.</summary>
    private void DrawTargets(OverlayBuilder overlay, CharacterFile file, Skeleton skeleton, Vector3[] points)
    {
        foreach ((string name, CharacterLimb limb) in file.Ik.Limbs)
        {
            DrawTarget(overlay, skeleton.Find(limb.End), points, name);
        }

        foreach ((string name, CharacterDrivenTarget target) in file.Ik.AnimationDriven)
        {
            DrawTarget(overlay, skeleton.Find(target.Target), points, name);
        }
    }

    private void DrawTarget(OverlayBuilder overlay, int joint, Vector3[] points, string name)
    {
        if (joint < 0 || joint >= points.Length)
        {
            return;
        }

        Vector3 at = points[joint];
        overlay.AddHandle(at, TargetPixels, default, AccentColor);
        _labels.Add(new CharacterLabel(at, name, CharacterLabelKind.Target));
    }

    /// <summary>Each jiggle chain's cone of swing at its joints, and each proxy's sphere or capsule.</summary>
    private static void DrawJiggle(OverlayBuilder overlay, CharacterFile file, Skeleton skeleton, Vector3[] points, Quaternion[] turns)
    {
        foreach (CharacterJiggle chain in file.Jiggle.Values)
        {
            for (int index = 0; index + 1 < chain.Joints.Count; index++)
            {
                int joint = skeleton.Find(chain.Joints[index]);
                int next = skeleton.Find(chain.Joints[index + 1]);
                if (joint < 0 || next < 0 || joint >= points.Length || next >= points.Length)
                {
                    continue;
                }

                DrawSwing(overlay, points[joint], points[next], chain.ConeAngle);
            }
        }

        foreach (CharacterPart part in file.Parts.Values)
        {
            int joint = skeleton.Find(part.Joint);
            if (part.Kind != CharacterPartKind.Proxy || joint < 0 || joint >= points.Length)
            {
                continue;
            }

            Vector3 offset = Vector3.Transform(part.Offset, turns[joint]);
            Vector3 centre = points[joint] + offset;
            Quaternion turn = turns[joint] * part.Rotation;
            DrawProxy(overlay, part, centre, turn);
        }
    }

    /// <summary>The cone a jiggling bone may swing in: from its joint, round the bone's rest line, out to the angle.</summary>
    private static void DrawSwing(OverlayBuilder overlay, Vector3 from, Vector3 to, float angle)
    {
        Vector3 bone = to - from;
        float length = bone.Length();
        if (length <= 0)
        {
            return;
        }

        Vector3 axis = bone / length;
        float radians = float.DegreesToRadians(Math.Clamp(angle, 0, 89));
        float radius = length * MathF.Sin(radians);
        Vector3 rim = from + (axis * (length * MathF.Cos(radians)));
        overlay.AddCircle(rim, axis, radius, JiggleColor, OverlayLines.Thin);
        OverlayBuilder.GetPlaneAxes(axis, out Vector3 first, out Vector3 second);
        overlay.AddLine(from, rim + (first * radius), JiggleColor, OverlayLines.Thin);
        overlay.AddLine(from, rim - (first * radius), JiggleColor, OverlayLines.Thin);
        overlay.AddLine(from, rim + (second * radius), JiggleColor, OverlayLines.Thin);
        overlay.AddLine(from, rim - (second * radius), JiggleColor, OverlayLines.Thin);
    }

    private static void DrawProxy(OverlayBuilder overlay, CharacterPart part, Vector3 centre, Quaternion turn)
    {
        Vector3 axis = Vector3.Transform(Vector3.UnitY, turn);
        if (part.Shape == ProxyShape.Sphere)
        {
            overlay.AddCircle(centre, Vector3.UnitX, part.Radius, JiggleColor, OverlayLines.Thin);
            overlay.AddCircle(centre, Vector3.UnitY, part.Radius, JiggleColor, OverlayLines.Thin);
            overlay.AddCircle(centre, Vector3.UnitZ, part.Radius, JiggleColor, OverlayLines.Thin);
            return;
        }

        Vector3 half = axis * (part.Length / 2);
        Vector3 top = centre + half;
        Vector3 bottom = centre - half;
        overlay.AddCircle(top, axis, part.Radius, JiggleColor, OverlayLines.Thin);
        overlay.AddCircle(bottom, axis, part.Radius, JiggleColor, OverlayLines.Thin);
        OverlayBuilder.GetPlaneAxes(axis, out Vector3 first, out Vector3 second);
        overlay.AddLine(top + (first * part.Radius), bottom + (first * part.Radius), JiggleColor, OverlayLines.Thin);
        overlay.AddLine(top - (first * part.Radius), bottom - (first * part.Radius), JiggleColor, OverlayLines.Thin);
        overlay.AddLine(top + (second * part.Radius), bottom + (second * part.Radius), JiggleColor, OverlayLines.Thin);
        overlay.AddLine(top - (second * part.Radius), bottom - (second * part.Radius), JiggleColor, OverlayLines.Thin);
    }

    /// <summary>The box round the joints the bounds include (every joint when none is named), grown by its extension.</summary>
    private static void DrawBounds(OverlayBuilder overlay, CharacterFile file, Skeleton skeleton, Vector3[] points)
    {
        Vector3 min = new(float.MaxValue);
        Vector3 max = new(float.MinValue);
        bool any = false;
        for (int joint = 0; joint < points.Length; joint++)
        {
            bool included = file.Bounds.Include.Count == 0 || file.Bounds.Include.Contains(skeleton.Names[joint]);
            if (!included)
            {
                continue;
            }

            min = Vector3.Min(min, points[joint]);
            max = Vector3.Max(max, points[joint]);
            any = true;
        }

        if (!any)
        {
            return;
        }

        Vector3 extend = file.Bounds.Extend;
        overlay.AddBox(min - extend, max + extend, Matrix4x4.Identity, BoundsColor, OverlayLines.Thin);
    }
}
