using FlickerVoid.Editor.Core.Music;
using FlickerVoid.Engine.Audio.Mixing;
using FlickerVoid.Engine.Audio.Music;

namespace FlickerVoid.Editor.Core.Tests.Music;

/// <summary>
/// Builds the sound lists of an arrangement at 96 BPM over the project's files held in memory, with the lengths of the sound files
/// it reads and the project's sound groups.
/// </summary>
internal sealed class SoundListViewModelTestsBuilder
{
    private readonly Dictionary<string, double> _seconds = [];

    public MusicArrangement Arrangement { get; } = new() { Tempo = 96 };

    public SoundGroupsTestsBuilder Groups { get; } = new();

    public List<string> Sounds => Groups.Sounds;

    public List<string> Arrangements => Groups.Arrangements;

    public SoundGroups SoundGroups { get; private set; } = null!;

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
        MusicEditorServices services = Groups.Services();
        SoundGroups = new SoundGroups(services);
        return new SoundListViewModel(Arrangement, catalog, services, SoundGroups);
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
