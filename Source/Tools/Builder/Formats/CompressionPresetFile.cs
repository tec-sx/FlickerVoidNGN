using System.Text.Json.Serialization;


using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Framework.Gameplay.Animation.Clips;

namespace FlickerVoid.Tools.Builder.Formats;

/// <summary>
/// A <c>Name.slcompression</c> file: a compression preset clips name, its tolerance (the largest error in millimetres, measured
/// so far out from each joint, and a turn in degrees), the tolerance's multipliers by joint mask, the rate the keys are kept at,
/// whether resting and still tracks are kept as keys, and the folders and tags of the clips it applies to.
/// </summary>
public sealed class CompressionPresetFile
{
    public const string Extension = ContentFiles.CompressionPreset;

    /// <summary>The format this engine writes and the newest it reads.</summary>
    public const int CurrentFormat = 1;

    private const float Millimetre = 0.001f;
    private const float Centimetre = 0.01f;

    /// <summary>The nearest, in centimetres, points are measured at, so a leaf joint's turn is never left unmeasured.</summary>
    private const float LeastMeasuredAt = 0.1f;

    [JsonPropertyName("$schema")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Schema { get; set; }

    [JsonPropertyName("$format")]
    public int Format { get; set; } = CurrentFormat;

    /// <summary>How far, in millimetres, any joint's points may move from the source.</summary>
    public float LargestError { get; set; } = 1;

    /// <summary>How far out from a joint, in centimetres, its points are measured at the least; never nearer than a millimetre.</summary>
    public float MeasuredAt { get; set; } = 3;

    /// <summary>The largest turn, in degrees, a joint may be off by; 0 for none.</summary>
    public float Rotation { get; set; }

    /// <summary>Multipliers of the tolerance by the skeleton's joint masks, such as 0.25 for <c>Hands</c>.</summary>
    public Dictionary<string, float> Masks { get; set; } = [];

    /// <summary>The frames a second the keys are kept at; 0 for the source's.</summary>
    public int Rate { get; set; }

    /// <summary>Whether tracks that never leave the rest pose are folded away.</summary>
    public bool RemoveKeys { get; set; } = true;

    /// <summary>Whether tracks that never move are kept as one value.</summary>
    public bool DropConstant { get; set; } = true;

    /// <summary>Whether curves keep every frame as recorded or only the keys that hold them within the tolerance.</summary>
    public CurveKeeping Curves { get; set; }

    /// <summary>The folders whose clips, and the tags whose clips, use this preset unless they name another.</summary>
    public List<string> AppliesTo { get; set; } = [];

    /// <summary>The settings the builder compresses with, the masks' multipliers given to their joints, which <paramref name="maskJoints"/> names.</summary>
    public CompressionSettings ToSettings(string name, Func<string, IReadOnlyCollection<string>> maskJoints)
    {
        Dictionary<string, float> joints = new(StringComparer.Ordinal);
        foreach ((string mask, float multiplier) in Masks)
        {
            foreach (string joint in maskJoints(mask))
            {
                // A joint in masks that overlap keeps the tightest of their multipliers.
                if (joints.TryGetValue(joint, out float earlier))
                {
                    joints[joint] = MathF.Min(earlier, multiplier);
                }
                else
                {
                    joints[joint] = multiplier;
                }
            }
        }

        return new CompressionSettings(name, LargestError * Millimetre)
        {
            PointDistance = MathF.Max(MeasuredAt, LeastMeasuredAt) * Centimetre,
            Rotation = float.DegreesToRadians(Rotation),
            Rate = Rate,
            FoldRest = RemoveKeys,
            KeepStill = DropConstant,
            ReduceCurves = Curves == CurveKeeping.Reduce,
            Joints = joints,
        };
    }

    /// <summary>Whether the clip at <paramref name="clip"/> lies in one of the folders this applies to, or carries one of its tags.</summary>
    public bool AppliesToClip(string clip, IReadOnlyCollection<string> tags)
    {
        foreach (string entry in AppliesTo)
        {
            string folder = entry.TrimEnd('/') + "/";
            if (clip.StartsWith(folder, StringComparison.OrdinalIgnoreCase) || tags.Contains(entry))
            {
                return true;
            }
        }

        return false;
    }
}
