using System.Text.Json.Serialization;


using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Framework.Gameplay.Animation.Clips;

namespace FlickerVoid.Tools.Builder.Formats;

/// <summary>
/// A <c>Name.slclip</c> file: the take a clip is built from, whether it loops, what its root motion does, the speed to use for
/// a clip made in place, its events, curves and tags, and how closely its compression follows the take. The content build
/// bakes it into <c>Name.slclip.bin</c>.
/// </summary>
public sealed class ClipFile
{
    public const string Extension = ContentFiles.Clip;

    [JsonPropertyName("$schema")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Schema { get; set; }

    /// <summary>The model and its take, as <c>Characters/Walk.glb#Walk</c>; the model's first take without the <c>#</c> part.</summary>
    public string Source { get; set; } = string.Empty;

    public bool Loop { get; set; } = true;

    public RootMotionMode RootMotion { get; set; } = RootMotionMode.Mover;

    /// <summary>
    /// The speed to use in place of the one measured from root motion, for clips made in place: the model's units a second, metres
    /// for a model made in metres, as a character's measured <c>Speed</c> reads it.
    /// </summary>
    public float? Speed { get; set; }

    public List<ClipFileEvent> Events { get; set; } = [];

    /// <summary>Named values over the clip, as keys of time and value, which the pose's channels of the same names take.</summary>
    public Dictionary<string, List<ClipFileKey>> Curves { get; set; } = [];

    public List<string> Tags { get; set; } = [];

    /// <summary>The windows in which a joint is bent toward a target.</summary>
    public List<ClipFileWarp> Warps { get; set; } = [];

    /// <summary>
    /// The compression preset: <c>Body</c> (1 mm), <c>Fine</c> (0.25 mm), <c>Crowd</c> (4 mm) or a preset file; none, the default,
    /// takes the first preset file that applies to the clip, else <c>Body</c>.
    /// </summary>
    public string Compression { get; set; } = "";

    /// <summary>Multipliers of the preset's tolerance by joint name, such as 0.5 for the head.</summary>
    public Dictionary<string, float> Joints { get; set; } = [];

    /// <summary>The model's path and the take's name, null for the model's first.</summary>
    public (string Model, string? Take) SplitSource()
    {
        int mark = Source.IndexOf('#', StringComparison.Ordinal);
        if (mark < 0)
        {
            return (Source, null);
        }

        return (Source[..mark], Source[(mark + 1)..]);
    }

    /// <summary>Whether the clip names a preset file (<c>.slcompression</c>) rather than one of the engine's own.</summary>
    public bool NamesPresetFile => Compression.EndsWith(CompressionPresetFile.Extension, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The options the clip is built with, compressed as <paramref name="preset"/> says (a preset file's, read by the builder) or
    /// else as the engine's preset it names (none naming Body), its own joint multipliers over the preset's; an unknown preset
    /// throws <see cref="InvalidDataException"/>.
    /// </summary>
    public ClipOptions ToOptions(CompressionSettings? preset = null)
    {
        string presetName = Compression.Length == 0 ? CompressionSettings.Body.Name : Compression;
        CompressionSettings chosen = preset ?? CompressionSettings.FindPreset(presetName)
            ?? throw new InvalidDataException($"No compression preset is called {Compression}; there are Body, Fine and Crowd and the project's .slcompression files.");
        Dictionary<string, float> joints = new(chosen.Joints, StringComparer.Ordinal);
        foreach ((string joint, float multiplier) in Joints)
        {
            joints[joint] = multiplier;
        }

        CompressionSettings compression = chosen.Copy();
        compression.Joints = joints;
        List<ClipEvent> events = [.. Events.Select(static entry => new ClipEvent(entry.Name, entry.Time))];
        List<ClipWarp> warps = [.. Warps.Select(static entry => new ClipWarp(entry.Joint, entry.Target, entry.From, entry.To, entry.Warps))];
        Dictionary<string, IReadOnlyList<CurveKey>> curves = new(StringComparer.Ordinal);
        foreach ((string name, List<ClipFileKey> keys) in Curves)
        {
            List<CurveKey> values = [.. keys.Select(static key => new CurveKey(key.Time, key.Value, key.Shape))];
            curves.Add(name, values);
        }

        return new ClipOptions
        {
            Loop = Loop,
            RootMotion = RootMotion,
            Compression = compression,
            Speed = Speed,
            Tags = Tags,
            Events = events,
            Warps = warps,
            Curves = curves,
        };
    }
}
