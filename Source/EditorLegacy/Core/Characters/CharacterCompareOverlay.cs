using System.Globalization;
using System.Numerics;

using FlickerVoid.EditorLegacy.Core.Overlays;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EditorLegacy.Core.Characters;

/// <summary>
/// Draws the right side of the Compression tab's compare (board 7): the right's skeleton with its errors drawn larger by the
/// exaggeration, each joint tinted green to red at the tolerance, the left's skeleton faintly over it as a ghost, and the two
/// worst joints named with their error.
/// </summary>
public static class CharacterCompareOverlay
{
    private const int NamedJoints = 2;
    private const float JointRadius = 3;
    private const float WorstRadius = 7;

    private static readonly Vector4 BoneColor = new(0.9f, 0.85f, 0.75f, 0.85f);
    private static readonly Vector4 GhostColor = new(0.9f, 0.85f, 0.75f, 0.3f);
    private static readonly Vector4 Low = new(0.45f, 0.75f, 0.45f, 0.95f);
    private static readonly Vector4 Middle = new(0.9f, 0.7f, 0.25f, 0.95f);
    private static readonly Vector4 High = new(0.88f, 0.33f, 0.24f, 0.95f);

    /// <summary>
    /// Draws the right's model-space pose at <paramref name="place"/>, measured against the left's, and returns the labels of its
    /// worst joints; <paramref name="errors"/> are the right's errors by joint name at this time, in metres.
    /// </summary>
    public static IReadOnlyList<CharacterLabel> Draw(OverlayBuilder overlay, Skeleton skeleton, ReadOnlySpan<JointTransform> left, ReadOnlySpan<JointTransform> right,
        in Transform place, IReadOnlyDictionary<string, float> errors, CharacterCompareLook look)
    {
        Matrix4x4 world = place.ToMatrix();
        int count = Math.Min(Math.Min(left.Length, right.Length), skeleton.JointCount);
        Vector3[] ghost = new Vector3[count];
        Vector3[] points = new Vector3[count];
        for (int joint = 0; joint < count; joint++)
        {
            ghost[joint] = Vector3.Transform(left[joint].Translation, world);
            Vector3 drawn = Vector3.Transform(right[joint].Translation, world);
            points[joint] = ghost[joint] + ((drawn - ghost[joint]) * Math.Max(look.Exaggerate, 1));
        }

        if (look.Ghost)
        {
            DrawBones(overlay, skeleton, ghost, GhostColor);
        }

        DrawBones(overlay, skeleton, points, BoneColor);
        if (!look.Heat)
        {
            return [];
        }

        List<(int Joint, float Error)> ranked = [];
        for (int joint = 0; joint < count; joint++)
        {
            float error = errors.GetValueOrDefault(skeleton.Names[joint]);
            ranked.Add((joint, error));
            overlay.AddDot(points[joint], JointRadius + 1, ToHeat(error, look.Allowed));
        }

        ranked.Sort(static (first, second) => second.Error.CompareTo(first.Error));
        List<CharacterLabel> labels = [];
        foreach ((int joint, float error) in ranked.Take(NamedJoints))
        {
            if (error <= 0)
            {
                break;
            }

            Vector4 heat = ToHeat(error, look.Allowed);
            overlay.AddCircle(points[joint], Vector3.UnitZ, 0.04f, heat, OverlayLines.Thin);
            overlay.AddDot(points[joint], WorstRadius, heat with { W = 0.35f });
            string text = string.Create(CultureInfo.InvariantCulture, $"{skeleton.Names[joint]} {error * 1000:0.0} mm");
            labels.Add(new CharacterLabel(points[joint], text, CharacterLabelKind.Target));
        }

        return labels;
    }

    /// <summary>The tint of an error: green when none, amber at half the tolerance and red from the tolerance up.</summary>
    public static Vector4 ToHeat(float error, float allowed)
    {
        float share = allowed > 0 ? Math.Clamp(error / allowed, 0, 1) : 0;
        if (share < 0.5f)
        {
            return Vector4.Lerp(Low, Middle, share * 2);
        }

        return Vector4.Lerp(Middle, High, (share - 0.5f) * 2);
    }

    private static void DrawBones(OverlayBuilder overlay, Skeleton skeleton, Vector3[] points, Vector4 color)
    {
        for (int joint = 0; joint < points.Length; joint++)
        {
            int parent = skeleton.Parents[joint];
            if (parent >= 0)
            {
                overlay.AddLine(points[parent], points[joint], color, OverlayLines.Thin);
            }

            overlay.AddDot(points[joint], JointRadius, color);
        }
    }
}
