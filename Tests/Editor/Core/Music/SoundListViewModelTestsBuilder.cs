using FlickerVoid.Editor.Core.Music;
using FlickerVoid.Engine.Audio.Music;
using FlickerVoid.Engine.Audio.Mixing;

namespace FlickerVoid.Editor.Core.Tests.Music;

/// <summary>Builds the sound lists of an arrangement at 96 BPM over the project's files, with the lengths of the sound files it reads.</summary>
internal sealed class SoundListViewModelTestsBuilder
{
    private readonly Dictionary<string, double> _seconds = [];

    public MusicArrangement Arrangement { get; } = new() { Tempo = 96 };

    public List<string> Sounds { get; } = [];

    public List<string> Arrangements { get; } = [];

    /// <summary>A sound file of the project, as long as some bars at a tempo.</summary>
    public SoundListViewModelTestsBuilder WithSound(string path, double bars, double tempo)
    {
        Sounds.Add(path);
        _seconds[path] = bars * 4 * 60 / tempo;
        return this;
    }

    public SoundListViewModel Build()
    {
        ClipCatalog catalog = new(Load);
        MusicEditorServices services = new() { Sounds = () => Sounds, Cues = () => Arrangements };
        return new SoundListViewModel(Arrangement, catalog, services);
    }

    private SoundClip? Load(string path)
    {
        if (!_seconds.TryGetValue(path, out double seconds))
        {
            return null;
        }

        int frames = (int)(seconds * 48000);
        return new SoundClip(new float[frames], 1, 48000);
    }
}
