using System.Diagnostics;
using FlickerVoid.EditorLegacy.Core.Music;
using FlickerVoid.EngineLegacy.Audio.Mixing;
using FlickerVoid.EngineLegacy.Audio.Music;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music;

/// <summary>
/// Builds the sound lists of an arrangement at 96 BPM over the project's files held in memory, with the lengths of the sound files
/// it reads and the project's sound groups; sounds made playable are also written to a Content folder a preview plays from.
/// </summary>
internal sealed class SoundListViewModelTestsBuilder : IDisposable
{
    private readonly Dictionary<string, double> _seconds = [];
    private MusicTestContent? _content;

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

    /// <summary>A sound file of the project some seconds long, which the list can play through a preview.</summary>
    public SoundListViewModelTestsBuilder WithPlayable(string path, double seconds)
    {
        Sounds.Add(path);
        _seconds[path] = seconds;
        _content ??= new MusicTestContent();
        _content.WithWav(path, seconds);
        return this;
    }

    /// <summary>
    /// Runs the preview and the list for about as long as the ticks say, as the editor's frames do, sleeping between them so a device
    /// plays on; where there is none the preview renders what it would have played.
    /// </summary>
    public void Pump(SoundListViewModel list, int ticks)
    {
        TimeSpan step = TimeSpan.FromMilliseconds(10);
        for (int tick = 0; tick < ticks; tick++)
        {
            _content?.Preview().Tick(step);
            list.Tick(step);
            Thread.Sleep(10);
        }
    }

    /// <summary>Runs the list until the condition holds or the time is up, for what the device must play to the end first.</summary>
    public void PumpUntil(SoundListViewModel list, Func<bool> done, TimeSpan limit)
    {
        Stopwatch clock = Stopwatch.StartNew();
        while (!done() && clock.Elapsed < limit)
        {
            Pump(list, 1);
        }
    }

    public SoundListViewModel Build()
    {
        ClipCatalog catalog = new(Load);
        Func<MusicPreview?>? preview = _content is null ? null : _content.Preview;
        MusicEditorServices services = Groups.Services(preview);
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

    public void Dispose() => _content?.Dispose();
}
