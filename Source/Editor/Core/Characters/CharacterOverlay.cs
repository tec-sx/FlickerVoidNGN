using System.Globalization;
using System.Numerics;
using Straylight.Extensions.Gameplay.Character.Feet;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Assets.Characters;
using Straylight.Editor.Core.Overlays;
using Straylight.Framework.Gameplay.Animation.Actors;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using FlickerVoid.Tools.Builder.Formats;
using Straylight.Framework.Entities;

namespace Straylight.Editor.Core.Characters;

/// <summary>
/// What the Character Tool draws over its character in the viewport (board 1's overlay buttons): the joints and their names, the
/// sockets, the footprints, the IK targets, the jiggle chains' cones and the proxies, and the bounds, each shown or not, and the
/// level of detail and skinning it is drawn with; with the IK panel open (board 2) the chosen limb, the look's fan and the feet,
/// and with the Jiggle panel (board 3) the chosen chain over the rest.
/// </summary>
public sealed partial class CharacterOverlay : ObservableObject
{
    private const string LeftFoot = "foot_l";
    private const string RightFoot = "foot_r";
    private const float JointRadius = 3;
    private const float TargetPixels = 7;
    private const float FootWidth = 0.1f;
    private const float FootLength = 0.26f;
    private const float EndPixels = 5;
    private const int FanSteps = 16;

    /// <summary>How far the look's fan reaches from its joint, as a share of how tall the character stands.</summary>
    private const float FanReach = 0.25f;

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

    /// <summary>The steps of a half cone's rim and a hinge's fan.</summary>
    private const int SwingSteps = 16;

    /// <summary>The steps round a spring's rings.</summary>
    private const int RoundSteps = 24;

    /// <summary>How far a spring's tip moves when its file gives no length, in metres, as the jiggle node takes it.</summary>
    private const float SpringReach = 0.1f;

    /// <summary>How long a hinge's pin is drawn either side of its joint, as a share of the bone.</summary>
    private const float PinShare = 0.25f;
    private static readonly Vector4 BoundsColor = new(0.9f, 0.85f, 0.75f, 0.5f);
    private static readonly Vector4 LookColor = new(0.45f, 0.65f, 0.85f, 0.85f);
    private static readonly Vector4 LookFill = new(0.45f, 0.65f, 0.85f, 0.12f);
    private static readonly Vector4 ProxyColor = new(0.45f, 0.65f, 0.85f, 0.85f);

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

    /// <summary>Whether the look's fan and the feet are drawn, as they are while the IK panel is open.</summary>
    public bool ShowsLook { get; set; }

    /// <summary>The limb chosen in the IK panel, drawn from its root to its end and named; null for none.</summary>
    public string? ChosenLimb { get; set; }

    /// <summary>The jiggle chain chosen in the Jiggle panel, drawn over the others and named; null for none.</summary>
    public string? ChosenChain { get; set; }

    /// <summary>What the pointer is over in the Character Tool, whose bones are drawn lit and named; null for nothing.</summary>
    public CharacterLight? Light { get; set; }

    /// <summary>The levels of detail the viewport can force, Auto first (by size on screen).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Preview))]
    public partial IReadOnlyList<string> Levels { get; private set; } = ["Auto"];

    /// <summary>The level shown, as its place in <see cref="Levels"/>: 0 is Auto, 1 the model itself.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Preview))]
    public partial int LevelIndex { get; set; }

    /// <summary>The skinning methods, in <see cref="SkinMethodType"/>'s order.</summary>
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
            return new MeshPreview(LevelIndex - 1, (SkinMethodType)method);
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
        Matrix4x4 world = CharacterPlace.ToMatrix(place);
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
            DrawTargets(overlay, file, skeleton, pose, points);
        }

        if (ChosenLimb is { } limb && file.Ik.Limbs.TryGetValue(limb, out ActorLimb? chosen))
        {
            DrawLimb(overlay, skeleton, points, limb, chosen);
        }

        if (ShowsLook)
        {
            DrawLook(overlay, file, skeleton, points, place);
            DrawFeet(overlay, file, skeleton, points);
        }

        if (ShowsJiggle)
        {
            DrawJiggle(overlay, file, skeleton, points, turns, place);
        }

        if (ShowsBounds)
        {
            DrawBounds(overlay, file, skeleton, points);
        }

        if (Light is { } light)
        {
            DrawLight(overlay, file, skeleton, points, light);
        }
    }

    /// <summary>The lit joints' bones thick in the accent, each joint marked, named after what lit them beside their middle.</summary>
    private void DrawLight(OverlayBuilder overlay, CharacterFile file, Skeleton skeleton, Vector3[] points, CharacterLight light)
    {
        IReadOnlyList<int> joints = CharacterLights.FindJoints(light, file, skeleton);
        List<int> drawn = [.. joints.Where(joint => joint < points.Length)];
        if (drawn.Count == 0)
        {
            return;
        }

        HashSet<int> lit = [.. drawn];
        foreach (int joint in drawn)
        {
            int parent = skeleton.Parents[joint];
            if (parent >= 0 && lit.Contains(parent))
            {
                overlay.AddLine(points[parent], points[joint], AccentColor, OverlayLines.Handle);
            }

            overlay.AddHandle(points[joint], EndPixels, AccentColor, AccentColor);
        }

        string name = light.Names.Count > 0 ? string.Join(", ", light.Names) : light.Section.ToString();
        Vector3 middle = FindMiddle(drawn, points);
        _labels.Add(new CharacterLabel(middle, name, CharacterLabelKind.Limb, ""));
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
        foreach ((string name, ActorSocket socket) in file.Sockets)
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

    /// <summary>
    /// A footprint on the ground under each foot (the end of each leg the file names, else the skeleton's feet, and a four-legged
    /// character's forefeet), along the way the character faces, filled while the foot is planted.
    /// </summary>
    private static void DrawFootprints(OverlayBuilder overlay, CharacterFile file, Skeleton skeleton, Vector3[] points, in Transform place, CharacterFeetPlanted planted)
    {
        CharacterFeet feet = file.Ik.Feet;
        Vector3 forward = Vector3.Transform(Vector3.UnitZ, place.Rotation);
        Vector3 side = Vector3.Transform(Vector3.UnitX, place.Rotation);
        int left = FindFoot(file, skeleton, feet.Left, LeftFoot);
        int right = FindFoot(file, skeleton, feet.Right, RightFoot);
        DrawFootprint(overlay, left, points, place.Position.Y, forward, side, planted.Left);
        DrawFootprint(overlay, right, points, place.Position.Y, forward, side, planted.Right);
        foreach (string leg in (ReadOnlySpan<string>)[feet.FrontLeft, feet.FrontRight])
        {
            int foot = FindFoot(file, skeleton, leg, "");
            DrawFootprint(overlay, foot, points, place.Position.Y, forward, side, false);
        }
    }

    /// <summary>The joint at the end of the leg the file names, else the joint of the fallback name; -1 for neither.</summary>
    private static int FindFoot(CharacterFile file, Skeleton skeleton, string leg, string fallback)
    {
        if (file.Ik.Limbs.TryGetValue(leg, out ActorLimb? limb))
        {
            return skeleton.Find(limb.End);
        }

        if (fallback.Length == 0)
        {
            return -1;
        }

        return skeleton.Find(fallback);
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

    /// <summary>A target on each animation-driven target joint, named, with the weight it is reached with now.</summary>
    private void DrawTargets(OverlayBuilder overlay, CharacterFile file, Skeleton skeleton, ReadOnlySpan<JointTransform> pose, Vector3[] points)
    {
        foreach (ActorDrivenTarget target in file.Ik.AnimationDriven.Values)
        {
            int joint = skeleton.Find(target.Target);
            if (joint < 0 || joint >= points.Length)
            {
                continue;
            }

            Vector3 at = points[joint];
            overlay.AddHandle(at, TargetPixels, default, AccentColor);
            string weight = DescribeWeight(target, skeleton, pose);
            _labels.Add(new CharacterLabel(at, target.Target, CharacterLabelKind.Target, weight));
        }
    }

    /// <summary>The weight now: the weight joint's own offset along X kept within 0 to 1, as the limb's IK reads it, or the curve it is read from.</summary>
    private static string DescribeWeight(ActorDrivenTarget target, Skeleton skeleton, ReadOnlySpan<JointTransform> pose)
    {
        if (target.WeightFrom == DrivenWeight.Curve)
        {
            return $"weight {target.Weight}";
        }

        int joint = skeleton.Find(target.Weight);
        if (joint < 0 || joint >= pose.Length)
        {
            return "weight 0.00";
        }

        int parent = skeleton.Parents[joint];
        JointTransform local = pose[joint];
        if (parent >= 0)
        {
            JointTransform inverse = pose[parent].Inverse();
            local = JointTransform.Combine(inverse, pose[joint]);
        }

        float weight = Math.Clamp(local.Translation.X, 0, 1);
        return string.Create(CultureInfo.InvariantCulture, $"weight {weight:0.00}");
    }

    /// <summary>The chosen limb's bones from its root to its end in the accent, its ends marked, named with its solver beside its middle.</summary>
    private void DrawLimb(OverlayBuilder overlay, Skeleton skeleton, Vector3[] points, string name, ActorLimb limb)
    {
        List<int> chain = CharacterLights.FindChain(skeleton, limb.Root, limb.End);
        if (chain.Count == 0 || chain[^1] >= points.Length)
        {
            return;
        }

        for (int index = 0; index + 1 < chain.Count; index++)
        {
            overlay.AddLine(points[chain[index]], points[chain[index + 1]], AccentColor, OverlayLines.Handle);
        }

        overlay.AddHandle(points[chain[0]], EndPixels, AccentColor, AccentColor);
        overlay.AddHandle(points[chain[^1]], EndPixels, AccentColor, AccentColor);
        Vector3 middle = FindMiddle(chain, points);
        _labels.Add(new CharacterLabel(middle, name, CharacterLabelKind.Limb, DescribeSolver(limb.Solver)));
    }

    /// <summary>The chain's middle joint, or halfway between its two middle joints.</summary>
    private static Vector3 FindMiddle(List<int> chain, Vector3[] points)
    {
        int half = chain.Count / 2;
        if (chain.Count % 2 == 1)
        {
            return points[chain[half]];
        }

        return Vector3.Lerp(points[chain[half - 1]], points[chain[half]], 0.5f);
    }

    /// <summary>The look's fan: as far as it turns left and right, flat about its last joint, faintly filled and dashed, named with its limits.</summary>
    private void DrawLook(OverlayBuilder overlay, CharacterFile file, Skeleton skeleton, Vector3[] points, in Transform place)
    {
        ActorLook look = file.Ik.Look;
        string last = look.Joints.Count > 0 ? look.Joints.Keys.Last() : "head";
        int joint = skeleton.Find(last);
        if (joint < 0 || joint >= points.Length)
        {
            return;
        }

        Vector3 centre = points[joint];
        Vector3 forward = Vector3.Transform(Vector3.UnitZ, place.Rotation);
        Vector3 side = Vector3.Transform(Vector3.UnitX, place.Rotation);
        float radius = FanReach * MeasureHeight(points);
        float yaw = float.DegreesToRadians(Math.Clamp(look.Yaw, 0, 180));
        Span<Vector3> rim = stackalloc Vector3[FanSteps + 2];
        rim[0] = centre;
        for (int step = 0; step <= FanSteps; step++)
        {
            float angle = -yaw + (2 * yaw * step / FanSteps);
            Vector3 along = (forward * MathF.Cos(angle)) + (side * MathF.Sin(angle));
            rim[step + 1] = centre + (along * radius);
        }

        for (int step = 1; step <= FanSteps; step++)
        {
            overlay.AddTriangle(centre, rim[step], rim[step + 1], LookFill);
        }

        overlay.AddLoop(rim, LookColor, OverlayLines.Thin, dashed: true);
        string limits = string.Create(CultureInfo.InvariantCulture, $"{look.Yaw:0}° · {look.Pitch:0}°");
        _labels.Add(new CharacterLabel(rim[FanSteps + 1], "Look", CharacterLabelKind.Look, limits));
    }

    /// <summary>How far the joints reach from the lowest to the highest.</summary>
    private static float MeasureHeight(Vector3[] points)
    {
        float lowest = float.MaxValue;
        float highest = float.MinValue;
        foreach (Vector3 point in points)
        {
            lowest = MathF.Min(lowest, point.Y);
            highest = MathF.Max(highest, point.Y);
        }

        return highest > lowest ? highest - lowest : 1;
    }

    /// <summary>Each foot's leg marked at its end and named with what the feet do.</summary>
    private void DrawFeet(OverlayBuilder overlay, CharacterFile file, Skeleton skeleton, Vector3[] points)
    {
        CharacterFeet feet = file.Ik.Feet;
        List<string> does = [];
        if (feet.Lock)
        {
            does.Add("lock");
        }

        if (feet.Align)
        {
            does.Add("align");
        }

        if (feet.Pelvis)
        {
            does.Add("pelvis");
        }

        string note = string.Join(" · ", does);
        foreach (string leg in (ReadOnlySpan<string>)[feet.Left, feet.Right, feet.FrontLeft, feet.FrontRight])
        {
            if (!file.Ik.Limbs.TryGetValue(leg, out ActorLimb? limb))
            {
                continue;
            }

            int joint = skeleton.Find(limb.End);
            if (joint < 0 || joint >= points.Length)
            {
                continue;
            }

            overlay.AddHandle(points[joint], EndPixels, default, FootColor);
            _labels.Add(new CharacterLabel(points[joint], leg, CharacterLabelKind.Feet, note));
        }
    }

    /// <summary>
    /// Each jiggle chain's cone of swing at its joints, the chosen chain's bones and cones in the accent and named with its kind,
    /// and each proxy's sphere or capsule, dashed and named.
    /// </summary>
    private void DrawJiggle(OverlayBuilder overlay, CharacterFile file, Skeleton skeleton, Vector3[] points, Quaternion[] turns, in Transform place)
    {
        foreach ((string name, ActorJiggle chain) in file.Jiggle)
        {
            bool chosen = name == ChosenChain;
            Vector4 color = chosen ? AccentColor : JiggleColor;
            List<int> joints = [];
            foreach (string jointName in chain.Joints)
            {
                int found = skeleton.Find(jointName);
                if (found >= 0 && found < points.Length)
                {
                    joints.Add(found);
                }
            }

            for (int index = 0; index + 1 < joints.Count; index++)
            {
                Vector3 from = points[joints[index]];
                Vector3 to = points[joints[index + 1]];
                Quaternion turn = turns[joints[index + 1]];
                DrawSwing(overlay, chain, from, to, turn, place, color);
                if (chosen)
                {
                    overlay.AddLine(from, to, AccentColor, OverlayLines.Handle);
                }
            }

            if (chosen && joints.Count > 0)
            {
                Vector3 middle = FindMiddle(joints, points);
                string count = chain.Joints.Count == 1 ? "1 joint" : $"{chain.Joints.Count} joints";
                _labels.Add(new CharacterLabel(middle, count, CharacterLabelKind.Chain, DescribeKind(chain)));
            }
        }

        Vector3 side = Vector3.Transform(Vector3.UnitX, place.Rotation);
        foreach ((string name, ActorPart part) in file.Parts)
        {
            int joint = skeleton.Find(part.Joint);
            if (part.Kind != ActorPartKind.Proxy || joint < 0 || joint >= points.Length)
            {
                continue;
            }

            Vector3 offset = Vector3.Transform(part.Offset, turns[joint]);
            Vector3 centre = points[joint] + offset;
            Quaternion turn = turns[joint] * part.Rotation;
            DrawProxy(overlay, part, centre, turn);
            Vector3 beside = centre + (side * part.Radius);
            _labels.Add(new CharacterLabel(beside, name, CharacterLabelKind.Proxy));
        }
    }

    private static string DescribeKind(ActorJiggle chain)
    {
        string angle = string.Create(CultureInfo.InvariantCulture, $"{chain.ConeAngle:0}°");
        switch (chain.Kind)
        {
            case JiggleKind.HalfCone:
                return $"half {angle}";
            case JiggleKind.Hinge:
                return $"hinge {angle}";
            case JiggleKind.Spring:
                return "spring";
            default:
                return $"cone {angle}";
        }
    }

    private static string DescribeSolver(IkSolver solver)
    {
        switch (solver)
        {
            case IkSolver.ThreeBone:
                return "3-bone";
            case IkSolver.Chain:
                return "chain";
            default:
                return "2-bone";
        }
    }

    /// <summary>
    /// Where a jiggling bone may go, drawn by its kind as the jiggle node limits it: a cone round its rest line, the half of it
    /// turned away from the character's middle, a flat fan across the bone's side axis with its pin, or a spring's ball round its tip.
    /// </summary>
    private static void DrawSwing(OverlayBuilder overlay, ActorJiggle chain, Vector3 from, Vector3 to, Quaternion turn, in Transform place, Vector4 color)
    {
        Vector3 bone = to - from;
        float length = bone.Length();
        if (length <= 0)
        {
            return;
        }

        Vector3 axis = bone / length;
        float radians = float.DegreesToRadians(Math.Clamp(chain.ConeAngle, 0, 89));
        switch (chain.Kind)
        {
            case JiggleKind.HalfCone:
                Vector3 outward = FindOutward(from, axis, place);
                DrawHalfCone(overlay, from, axis, length, radians, outward, color);
                break;
            case JiggleKind.Hinge:
                Vector3 pin = Vector3.Transform(Vector3.UnitX, turn);
                DrawHinge(overlay, from, axis, length, radians, pin, color);
                break;
            case JiggleKind.Spring:
                float reach = chain.Length > 0 ? chain.Length : SpringReach;
                DrawSpring(overlay, to, reach, color);
                break;
            default:
                DrawCone(overlay, from, axis, length, radians, color);
                break;
        }
    }

    /// <summary>The cone a jiggling bone may swing in: from its joint, round the bone's rest line, out to the angle.</summary>
    private static void DrawCone(OverlayBuilder overlay, Vector3 from, Vector3 axis, float length, float radians, Vector4 color)
    {
        float radius = length * MathF.Sin(radians);
        Vector3 rim = from + (axis * (length * MathF.Cos(radians)));
        overlay.AddCircle(rim, axis, radius, color, OverlayLines.Thin);
        OverlayBuilder.GetPlaneAxes(axis, out Vector3 first, out Vector3 second);
        overlay.AddLine(from, rim + (first * radius), color, OverlayLines.Thin);
        overlay.AddLine(from, rim - (first * radius), color, OverlayLines.Thin);
        overlay.AddLine(from, rim + (second * radius), color, OverlayLines.Thin);
        overlay.AddLine(from, rim - (second * radius), color, OverlayLines.Thin);
    }

    /// <summary>The half of the cone away from the character's middle: half its rim, closed by a dashed line across it.</summary>
    private static void DrawHalfCone(OverlayBuilder overlay, Vector3 from, Vector3 axis, float length, float radians, Vector3 outward, Vector4 color)
    {
        float radius = length * MathF.Sin(radians);
        Vector3 rim = from + (axis * (length * MathF.Cos(radians)));
        Vector3 side = Vector3.Cross(axis, outward);
        Span<Vector3> arc = stackalloc Vector3[SwingSteps + 1];
        for (int step = 0; step <= SwingSteps; step++)
        {
            float angle = (MathF.PI * step / SwingSteps) - (MathF.PI / 2);
            Vector3 along = (outward * MathF.Cos(angle)) + (side * MathF.Sin(angle));
            arc[step] = rim + (along * radius);
        }

        overlay.AddLoop(arc, color, OverlayLines.Thin);
        overlay.AddDashedLine(arc[0], arc[SwingSteps], color, OverlayLines.Thin);
        overlay.AddLine(from, arc[0], color, OverlayLines.Thin);
        overlay.AddLine(from, arc[SwingSteps / 2], color, OverlayLines.Thin);
        overlay.AddLine(from, arc[SwingSteps], color, OverlayLines.Thin);
    }

    /// <summary>A hinge's fan: the bone swung both ways about its pin, flat, faintly filled, with the pin drawn through the joint.</summary>
    private static void DrawHinge(OverlayBuilder overlay, Vector3 from, Vector3 axis, float length, float radians, Vector3 pin, Vector4 color)
    {
        Vector3 flat = axis - (pin * Vector3.Dot(axis, pin));
        if (flat.LengthSquared() < 1e-8f)
        {
            return;
        }

        flat = Vector3.Normalize(flat);
        Vector3 swing = Vector3.Cross(pin, flat);
        Span<Vector3> rim = stackalloc Vector3[SwingSteps + 2];
        rim[0] = from;
        for (int step = 0; step <= SwingSteps; step++)
        {
            float angle = -radians + (2 * radians * step / SwingSteps);
            Vector3 along = (flat * MathF.Cos(angle)) + (swing * MathF.Sin(angle));
            rim[step + 1] = from + (along * length);
        }

        Vector4 fill = color with { W = color.W * 0.18f };
        for (int step = 1; step <= SwingSteps; step++)
        {
            overlay.AddTriangle(from, rim[step], rim[step + 1], fill);
        }

        overlay.AddLoop(rim, color, OverlayLines.Thin);
        Vector3 half = pin * (length * PinShare);
        overlay.AddLine(from - half, from + half, color, OverlayLines.Handle);
    }

    /// <summary>A spring's reach: a ball round its tip, as far as it may move without turning, drawn as three dashed rings.</summary>
    private static void DrawSpring(OverlayBuilder overlay, Vector3 tip, float reach, Vector4 color)
    {
        Span<Vector3> ring = stackalloc Vector3[RoundSteps + 1];
        foreach (Vector3 across in (ReadOnlySpan<Vector3>)[Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ])
        {
            OverlayBuilder.GetPlaneAxes(across, out Vector3 first, out Vector3 second);
            for (int step = 0; step <= RoundSteps; step++)
            {
                float angle = MathF.Tau * step / RoundSteps;
                Vector3 along = (first * MathF.Cos(angle)) + (second * MathF.Sin(angle));
                ring[step] = tip + (along * reach);
            }

            overlay.AddLoop(ring, color, OverlayLines.Thin, dashed: true);
        }
    }

    /// <summary>Away from the character's middle at the joint, flat, and across the bone; the bone's own side when the joint is on the middle.</summary>
    private static Vector3 FindOutward(Vector3 joint, Vector3 axis, in Transform place)
    {
        Quaternion back = Quaternion.Inverse(place.Rotation);
        Vector3 offset = joint - place.Position;
        Vector3 local = Vector3.Transform(offset, back);
        Vector3 flat = new(local.X, 0, local.Z);
        if (flat.LengthSquared() < 1e-8f)
        {
            flat = Vector3.UnitX;
        }

        Vector3 unit = Vector3.Normalize(flat);
        Vector3 outward = Vector3.Transform(unit, place.Rotation);
        Vector3 across = outward - (axis * Vector3.Dot(outward, axis));
        if (across.LengthSquared() < 1e-8f)
        {
            OverlayBuilder.GetPlaneAxes(axis, out Vector3 first, out _);
            return first;
        }

        return Vector3.Normalize(across);
    }

    /// <summary>A proxy's sphere or capsule, dashed, so it reads apart from the bones and cones.</summary>
    private static void DrawProxy(OverlayBuilder overlay, ActorPart part, Vector3 centre, Quaternion turn)
    {
        Vector3 axis = Vector3.Transform(Vector3.UnitY, turn);
        if (part.Shape == ProxyShape.Sphere)
        {
            DrawDashedCircle(overlay, centre, Vector3.UnitX, part.Radius);
            DrawDashedCircle(overlay, centre, Vector3.UnitY, part.Radius);
            DrawDashedCircle(overlay, centre, Vector3.UnitZ, part.Radius);
            return;
        }

        Vector3 half = axis * (part.Length / 2);
        Vector3 top = centre + half;
        Vector3 bottom = centre - half;
        DrawDashedCircle(overlay, top, axis, part.Radius);
        DrawDashedCircle(overlay, bottom, axis, part.Radius);
        OverlayBuilder.GetPlaneAxes(axis, out Vector3 first, out Vector3 second);
        overlay.AddDashedLine(top + (first * part.Radius), bottom + (first * part.Radius), ProxyColor, OverlayLines.Thin);
        overlay.AddDashedLine(top - (first * part.Radius), bottom - (first * part.Radius), ProxyColor, OverlayLines.Thin);
        overlay.AddDashedLine(top + (second * part.Radius), bottom + (second * part.Radius), ProxyColor, OverlayLines.Thin);
        overlay.AddDashedLine(top - (second * part.Radius), bottom - (second * part.Radius), ProxyColor, OverlayLines.Thin);
    }

    /// <summary>A circle drawn as every other one of its short arcs, so it reads dashed however near it is.</summary>
    private static void DrawDashedCircle(OverlayBuilder overlay, Vector3 centre, Vector3 axis, float radius)
    {
        OverlayBuilder.GetPlaneAxes(axis, out Vector3 first, out Vector3 second);
        int arcs = FanSteps * 3;
        for (int arc = 0; arc < arcs; arc += 2)
        {
            float from = MathF.Tau * arc / arcs;
            float to = MathF.Tau * (arc + 1) / arcs;
            Vector3 start = centre + (first * (MathF.Cos(from) * radius)) + (second * (MathF.Sin(from) * radius));
            Vector3 end = centre + (first * (MathF.Cos(to) * radius)) + (second * (MathF.Sin(to) * radius));
            overlay.AddLine(start, end, ProxyColor, OverlayLines.Thin);
        }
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
