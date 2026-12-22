using Straylight.Editor.Assets;
using Straylight.Editor.Assets.BlendSpaces;
using Straylight.Editor.Assets.Tests.Clips;
using Straylight.Extensions.Gameplay.Character.Tests.Feet;
using Straylight.Framework.Gameplay.Animation.Clips;

namespace Straylight.Editor.Assets.Tests.BlendSpaces;

/// <summary>Builds a blend space over built clips in a temporary content folder, edited through the editor's unsaved content; deleted when disposed.</summary>
internal sealed class BlendSpaceToolViewModelTestsBuilder : IDisposable
{
    public const string Locomotion = "Animations/Locomotion.slblend";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "fv-blend-" + Guid.NewGuid().ToString("N"));

    public BlendSpaceToolViewModelTestsBuilder()
    {
        Directory.CreateDirectory(_folder);
        Disk = new ContentManager(_folder);
        Content = new UnsavedContent(Disk);
    }

    public ContentManager Disk { get; }

    public UnsavedContent Content { get; }

    /// <summary>A built clip at the path, a second of the feet stepping.</summary>
    public BlendSpaceToolViewModelTestsBuilder WithClip(string path)
    {
        Clip clip = new ClipFootstepsTestsBuilder().WithStep().Build();
        string fullPath = Path.Combine(_folder, path + ".bin");
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        using FileStream stream = File.Create(fullPath);
        ClipBinary.Write(clip, stream);
        File.WriteAllText(Path.Combine(_folder, path), "{}");
        return this;
    }

    /// <summary>Turn and speed, with Idle, Walk, the two turns and Run placed by hand around them.</summary>
    public BlendSpaceToolViewModelTestsBuilder WithLocomotion()
    {
        return WithLocomotion("""[ { "name": "Turn.Speed" }, { "name": "Move.Speed" } ]""");
    }

    /// <summary>The locomotion with its axes measuring turn and speed, the speed's range reaching 6.</summary>
    public BlendSpaceToolViewModelTestsBuilder WithMeasuredLocomotion()
    {
        return WithLocomotion("""[ { "name": "Turn.Speed", "measure": "turn" }, { "name": "Move.Speed", "measure": "speed", "maximum": 6 } ]""");
    }

    /// <summary>The locomotion over direction and speed, Run going backwards, so the back is copied to both ends of the direction axis.</summary>
    public BlendSpaceToolViewModelTestsBuilder WithDirections()
    {
        string[] clips = ["Idle", "Walk", "TurnLeft", "TurnRight", "Run"];
        foreach (string clip in clips)
        {
            WithClip($"Animations/{clip}.slclip");
        }

        string fullPath = Path.Combine(_folder, Locomotion);
        File.WriteAllText(fullPath, """
            {
              "axes": [ { "name": "Move.Direction", "measure": "direction" }, { "name": "Move.Speed" } ],
              "examples": [
                { "clip": "Animations/Idle.slclip", "position": [0, 0] },
                { "clip": "Animations/Walk.slclip", "position": [0, 1.4] },
                { "clip": "Animations/TurnLeft.slclip", "position": [90, 1.4] },
                { "clip": "Animations/TurnRight.slclip", "position": [-90, 1.4] },
                { "clip": "Animations/Run.slclip", "position": [180, 1.4] }
              ]
            }
            """);
        return this;
    }

    /// <summary>The blend space's file as the text given.</summary>
    public BlendSpaceToolViewModelTestsBuilder WithText(string text)
    {
        string fullPath = Path.Combine(_folder, Locomotion);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllText(fullPath, text);
        return this;
    }

    /// <summary>Idle and Walk over turn, speed and a lean axis, Walk leaning by 0.5.</summary>
    public BlendSpaceToolViewModelTestsBuilder WithLean()
    {
        WithClip("Animations/Idle.slclip");
        WithClip("Animations/Walk.slclip");
        string fullPath = Path.Combine(_folder, Locomotion);
        File.WriteAllText(fullPath, """
            {
              "axes": [ { "name": "Turn.Speed" }, { "name": "Move.Speed" }, { "name": "Lean", "minimum": -1, "maximum": 1 } ],
              "examples": [
                { "clip": "Animations/Idle.slclip", "position": [0, 0, 0] },
                { "clip": "Animations/Walk.slclip", "position": [0, 1.4, 0.5] }
              ]
            }
            """);
        return this;
    }

    private BlendSpaceToolViewModelTestsBuilder WithLocomotion(string axes)
    {
        string[] clips = ["Idle", "Walk", "TurnLeft", "TurnRight", "Run"];
        foreach (string clip in clips)
        {
            WithClip($"Animations/{clip}.slclip");
        }

        string fullPath = Path.Combine(_folder, Locomotion);
        File.WriteAllText(fullPath, $$"""
            {
              "axes": {{axes}},
              "examples": [
                { "clip": "Animations/Idle.slclip", "position": [0, 0] },
                { "clip": "Animations/Walk.slclip", "position": [0, 1.4] },
                { "clip": "Animations/TurnLeft.slclip", "position": [-180, 0] },
                { "clip": "Animations/TurnRight.slclip", "position": [180, 0] },
                { "clip": "Animations/Run.slclip", "position": [0, 4.6] }
              ]
            }
            """);
        return this;
    }

    public BlendSpaceToolViewModel Open() => new(Content, Locomotion);

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }
}
