using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using FlickerVoid.EditorLegacy.Core.Music;
using FlickerVoid.EditorLegacy.Core.Music.Arrangements;
using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Audio.Serialization;
using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Runtime.Loop;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music;

/// <summary>
/// Builds the music editor over an arrangement at 240 BPM (a bar a second), reading its types as a game with audio does, with the
/// scene's music areas, the project's sounds and the dock's height kept, prompts the test answers and, when asked, a preview that
/// plays one-bar loops from a Content folder of its own.
/// </summary>
internal sealed class MusicEditorViewModelTestsBuilder : IDisposable
{
    private static readonly Lazy<JsonSerializerOptions> GameOptions = new(() =>
    {
        Game game = new(NullLoggerFactory.Instance);
        game.Data.AddResolver(AudioJsonContext.Default);
        return game.Data.Options;
    });

    private MusicTestContent? _content;

    public MusicArrangement Arrangement { get; } = new() { Tempo = 240 };

    public List<MusicAreaAsks> Areas { get; } = [];

    /// <summary>The name of the open level, or null for none.</summary>
    public string? Level { get; set; } = "Main";

    /// <summary>The project's sounds, their files and the groups declared.</summary>
    public SoundGroupsTestsBuilder Groups { get; } = new();

    public List<string> Sounds => Groups.Sounds;

    public IArrangementPrompts Prompts { get; } = Substitute.For<IArrangementPrompts>();

    public double DockHeight { get; set; } = MusicEditorViewModel.DefaultDockHeight;

    public int Edits { get; private set; }

    /// <summary>The content files deleted, in order.</summary>
    public List<string> Deleted { get; } = [];

    public MusicEditorViewModelTestsBuilder WithLayer(string name, params MusicClip[] clips)
    {
        Arrangement.Layers.Add(new MusicLayer { Name = name, Clips = [.. clips] });
        return this;
    }

    public MusicEditorViewModelTestsBuilder WithLayerOnRequest(string name, string tag, params MusicClip[] clips)
    {
        Arrangement.Layers.Add(new MusicLayer { Name = name, Clips = [.. clips], Triggers = [new Tag(tag)] });
        return this;
    }

    public MusicEditorViewModelTestsBuilder WithCue(string name, double bar, double bars)
    {
        Arrangement.Cues.Add(new MusicCue { Name = name, Bar = bar, Bars = bars });
        return this;
    }

    /// <summary>Plays through a preview whose Content holds <c>Loop.wav</c>, one bar long.</summary>
    public MusicEditorViewModelTestsBuilder WithPreview()
    {
        _content = new MusicTestContent().WithWav("Loop.wav", 1);
        return this;
    }

    public static MusicClip Clip(double bar, double bars, string sound = "Loop.wav") => new() { Sound = sound, Bar = bar, Bars = bars };

    public MusicEditorViewModel Build()
    {
        JsonSerializerOptions options = GameOptions.Value;
        JsonTypeInfo arrangementType = options.GetTypeInfo(typeof(MusicArrangement));
        JsonTypeInfo layerType = options.GetTypeInfo(typeof(MusicLayer));
        ClipCatalog catalog = new(_ => null);
        MusicEditorServices services = new()
        {
            Preview = _content is null ? null : _content.Preview,
            Areas = () => Areas,
            Level = () => Level,
            Sounds = () => Sounds,
            DockHeight = () => DockHeight,
            SetDockHeight = height => DockHeight = height,
            Cues = () => Groups.Arrangements,
            ReadFile = Groups.Read,
            WriteFile = Groups.Write,
            Tags = Groups.Tags,
            Delete = Deleted.Add,
        };
        MusicEditorViewModel editor = new("Music/Street.fvmusic", "Street", Arrangement, arrangementType, layerType, () => Edits++, catalog, services);
        editor.Prompts = Prompts;
        return editor;
    }

    /// <summary>Runs the editor for about as long as the ticks say, sleeping between them so the device plays on.</summary>
    public static void Pump(MusicEditorViewModel editor, int ticks)
    {
        for (int tick = 0; tick < ticks; tick++)
        {
            editor.Tick(TimeSpan.FromMilliseconds(10));
            Thread.Sleep(6);
        }
    }

    public void Dispose() => _content?.Dispose();
}
