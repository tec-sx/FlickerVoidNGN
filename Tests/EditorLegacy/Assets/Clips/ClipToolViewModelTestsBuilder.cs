using FlickerVoid.EditorLegacy.Assets.Clips;
using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Tests.Clips;
using FlickerVoid.EngineLegacy.Runtime.Content;

namespace FlickerVoid.EditorLegacy.Assets.Tests.Clips;

/// <summary>Builds clip files in a temporary content folder, edited through the editor's unsaved content; deleted when disposed.</summary>
internal sealed class ClipToolViewModelTestsBuilder : IDisposable
{
    public const string OpenDoor = "Animations/Hero/OpenDoor.fvclip";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "fv-clip-" + Guid.NewGuid().ToString("N"));

    public ClipToolViewModelTestsBuilder()
    {
        Directory.CreateDirectory(_folder);
        Disk = new ContentManager(_folder);
        Content = new UnsavedContent(Disk);
    }

    public ContentManager Disk { get; }

    public UnsavedContent Content { get; }

    /// <summary>A door opening, from a take of the hero's model, not looping, with a footstep and a curve.</summary>
    public ClipToolViewModelTestsBuilder WithOpenDoor()
    {
        string fullPath = Path.Combine(_folder, OpenDoor);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllText(fullPath, """
            {
              "source": "Characters/Hero.glb#OpenDoor",
              "loop": false,
              "events": [ { "name": "Footstep.Left", "time": 1.5 }, { "name": "Footstep.Right", "time": 0.2 } ],
              "curves": { "IK.Arm.Right": [ { "time": 0, "value": 0 }, { "time": 1.05, "value": 1 } ] }
            }
            """);
        return this;
    }

    /// <summary>The door opening as the builder baked it: a second of the feet stepping, left then right.</summary>
    public ClipToolViewModelTestsBuilder WithBuilt()
    {
        Clip clip = new ClipFootstepsTestsBuilder().WithStep().Build();
        string fullPath = Path.Combine(_folder, OpenDoor + ".bin");
        using FileStream stream = File.Create(fullPath);
        ClipBinary.Write(clip, stream);
        return this;
    }

    /// <summary>Writes a compression preset file into the content folder.</summary>
    public ClipToolViewModelTestsBuilder WithPreset(string path, string json)
    {
        string fullPath = Path.Combine(_folder, path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllText(fullPath, json);
        return this;
    }

    public ClipToolViewModel Open() => new(Content, OpenDoor);

    /// <summary>The Compression dock over the door opening, its source take being the swing of <see cref="ClipCompressionMeasureTestsBuilder"/>.</summary>
    public ClipCompressionViewModel OpenCompression(ClipToolViewModel clip) => new(Content, clip, static () => ClipCompressionMeasureTestsBuilder.MakeSwing());

    /// <summary>The Compression dock over the door opening, its presets' masks naming the joints given.</summary>
    public ClipCompressionViewModel OpenCompression(ClipToolViewModel clip, Func<string, IReadOnlyCollection<string>> maskJoints) => new(Content, clip, static () => ClipCompressionMeasureTestsBuilder.MakeSwing(), maskJoints);

    /// <summary>The Preset tab over a preset file of the content folder, offering the Hands and Feet masks.</summary>
    public CompressionPresetViewModel OpenPreset(string path) => new(Content, path, ["Hands", "Feet"]);

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }
}
