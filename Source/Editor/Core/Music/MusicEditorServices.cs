using Straylight.Editor.Core.Tags;
using Straylight.Editor.Music.Files;
using Straylight.Engine.Managers.Sound;

namespace Straylight.Editor.Core.Music;

/// <summary>What the music editor asks of the editor around it: the preview to listen through, the game's areas, the project's files and its mix.</summary>
public sealed class MusicEditorServices
{
    /// <summary>Opens the preview game the first time a cue is played; null where nothing can be played.</summary>
    public Func<MusicPreview?>? Preview { get; init; }

    /// <summary>The music areas of the open scene and what they ask for.</summary>
    public Func<IReadOnlyList<MusicAreaAsks>> Areas { get; init; } = () => [];

    /// <summary>The name of the level open in the viewport, or null when none is.</summary>
    public Func<string?> Level { get; init; } = () => null;

    /// <summary>The project's scripts that ask the music for tags.</summary>
    public Func<IReadOnlyList<MusicScriptAsks>> Scripts { get; init; } = () => [];

    /// <summary>The content paths of the sound files and sounds of the project.</summary>
    public Func<IReadOnlyList<string>> Sounds { get; init; } = () => [];

    /// <summary>The content paths of the music cues of the project.</summary>
    public Func<IReadOnlyList<string>> Cues { get; init; } = () => [];

    /// <summary>Copies sound files from the disk into the project's Content and returns their content paths.</summary>
    public Func<IReadOnlyList<string>, IReadOnlyList<string>>? Import { get; init; }

    /// <summary>The frames the preview's sound device takes at a time.</summary>
    public Func<int> BufferFrames { get; init; } = () => MusicPreview.DefaultBufferFrames;

    /// <summary>Keeps the buffer chosen and opens the preview's device with it.</summary>
    public Action<int>? SetBufferFrames { get; init; }

    /// <summary>The height of the dock under the lanes.</summary>
    public Func<double> DockHeight { get; init; } = () => MusicEditorViewModel.DefaultDockHeight;

    /// <summary>Keeps the dock's height as its grip drags it.</summary>
    public Action<double>? SetDockHeight { get; init; }

    public Func<MixSet> Mix { get; init; } = MixSet.Default;

    /// <summary>Opens the project's mix file in the data editor, making it first when the project has none.</summary>
    public Action? OpenMix { get; init; }

    public Action<string>? Open { get; init; }

    /// <summary>Shows a content file in the Content drawer.</summary>
    public Action<string>? Reveal { get; init; }

    /// <summary>Reads a content file as it is now, saved or not; null when there is none.</summary>
    public Func<string, byte[]?> ReadFile { get; init; } = _ => null;

    /// <summary>Deletes a content file from the project, for good.</summary>
    public Action<string>? Delete { get; init; }

    /// <summary>Writes a content file, as the sound groups do to sounds.</summary>
    public Action<string, byte[]>? WriteFile { get; init; }

    /// <summary>The project's tags, among them the sound groups under <c>Sound</c>.</summary>
    public TagCatalog Tags { get; init; } = new();
}
