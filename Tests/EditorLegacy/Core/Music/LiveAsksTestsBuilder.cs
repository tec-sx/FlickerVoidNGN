using FlickerVoid.EditorLegacy.Core.Music;
using FlickerVoid.EditorLegacy.Core.Tags;
using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music;

/// <summary>
/// Builds the Live dock's asks over a street arrangement (cues Street and Inn on Music.Street.Inn, a Drums layer on Music.Drums, a
/// KeyFound shot on Music.KeyFound) with the project's tags, recording the tags it asks for and lets go.
/// </summary>
internal sealed class LiveAsksTestsBuilder
{
    public MusicArrangement Arrangement { get; } = new() { Tempo = 96 };

    public TagCatalog Tags { get; } = new();

    public List<MusicAreaAsks> Areas { get; } = [];

    public List<MusicScriptAsks> Scripts { get; } = [];

    public List<(string Tag, bool On)> Asked { get; } = [];

    public LiveAsksTestsBuilder()
    {
        Arrangement.Cues.Add(new MusicCue { Name = "Street", Bar = 1, Bars = 8 });
        Arrangement.Cues.Add(new MusicCue { Name = "Inn", Bar = 9, Bars = 4, Triggers = [new Tag("Music.Street.Inn")] });
        Arrangement.Layers.Add(new MusicLayer { Name = "Drums", Triggers = [new Tag("Music.Drums")] });
        Arrangement.Shots.Add(new MusicShot { Name = "KeyFound", Triggers = [new Tag("Music.KeyFound")] });
        Tags.Load(["Music.Street.Inn", "Music.Drums", "Music.KeyFound", "Music.Hub", "Sound.Bass"]);
    }

    public LiveAsksTestsBuilder WithArea(string name, params string[] asks)
    {
        Areas.Add(new MusicAreaAsks(name, "Main", asks));
        return this;
    }

    public LiveAsksTestsBuilder WithScript(string name, params string[] asks)
    {
        Scripts.Add(new MusicScriptAsks(name, asks));
        return this;
    }

    public LiveAsks Build() => new(Arrangement, Tags, (tag, on) => Asked.Add((tag.Name, on)));
}
