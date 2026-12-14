using FlickerVoid.EditorLegacy.Core.Music;
using FlickerVoid.EditorLegacy.Core.Music.Arrangements;
using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music.Arrangements;

/// <summary>
/// Builds the choices of a clip on the Bass layer of an arrangement at 120 BPM, whose group <c>Sound.Bass</c> holds the sound files
/// given, each of whole bars.
/// </summary>
internal sealed class ClipChoicesViewModelTestsBuilder
{
    public static readonly Tag Bass = new("Sound.Bass");

    private readonly ArrangementEditsTestsBuilder _edits = new();
    private readonly SoundGroupsTestsBuilder _groups = new();
    private readonly List<string> _members = [];

    public ClipChoicesViewModelTestsBuilder()
    {
        _groups.WithGroups(Bass.Name);
        Layer = _edits.Arrangement.WithLayer("Bass");
        Layer.Group = Bass;
    }

    public MusicLayer Layer { get; }

    public int Edits => _edits.Edits;

    public ClipChoicesViewModelTestsBuilder InGroup(string file, double bars)
    {
        _edits.Arrangement.WithSound(file, bars);
        _groups.WithFile(file);
        _members.Add(file);
        return this;
    }

    /// <summary>A sound file of the project in no group.</summary>
    public ClipChoicesViewModelTestsBuilder Outside(string file, double bars)
    {
        _edits.Arrangement.WithSound(file, bars);
        _groups.WithFile(file);
        return this;
    }

    public MusicClip WithClip(string sound, double bar, double bars)
    {
        MusicClip clip = ArrangementTimelineTestsBuilder.Clip(sound, bar, bars);
        Layer.Clips.Add(clip);
        return clip;
    }

    public ClipChoicesViewModel Build(MusicClip clip) => Build(new ClipPass(Layer, clip, 0, clip.Bars));

    public ClipChoicesViewModel Build(ClipPass pass)
    {
        ArrangementEdits edits = _edits.Build();
        SoundGroups groups = _groups.Build();
        groups.SetGroup(_members, Bass);
        return new ClipChoicesViewModel(pass, _edits.Timeline, groups, edits);
    }
}
