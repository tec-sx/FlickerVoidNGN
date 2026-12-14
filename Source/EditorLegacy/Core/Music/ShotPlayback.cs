using FlickerVoid.EngineLegacy.Audio.Music;

namespace FlickerVoid.EditorLegacy.Core.Music;

/// <summary>
/// What the shot layers of an arrangement do in the preview, followed from the sequencer's shot events: the block each has queued,
/// which pulses on its lane, and the blocks playing, which fill as they play.
/// </summary>
public sealed class ShotPlayback
{
    private readonly MusicArrangement _arrangement;
    private readonly string _path;
    private readonly Func<string, double?> _measure;
    private readonly Dictionary<MusicShot, int> _queued = [];
    private readonly List<Run> _playing = [];

    /// <param name="measure">A sound's length in units of the timeline, for the shots the music tells no length of (without a tempo).</param>
    public ShotPlayback(MusicArrangement arrangement, string path, Func<string, double?>? measure = null)
    {
        _arrangement = arrangement;
        _path = path;
        _measure = measure ?? (_ => null);
    }

    /// <summary>Follows a block of a shot of this arrangement being queued, starting, ending or dropped.</summary>
    public void Handle(MusicShotEvent shot)
    {
        if (!string.Equals(shot.Arrangement, _path, StringComparison.OrdinalIgnoreCase) || Find(shot.Shot) is not { } definition)
        {
            return;
        }

        switch (shot.Kind)
        {
            case MusicShotEventKind.Queued:
                _queued[definition] = shot.Block;
                break;
            case MusicShotEventKind.Dropped:
                _queued.Remove(definition);
                break;
            case MusicShotEventKind.Started:
                _queued.Remove(definition);
                _playing.RemoveAll(run => run.Shot == definition);
                double length = shot.Length > 0 ? shot.Length : _measure(definition.Sound) ?? 1;
                _playing.Add(new Run(definition, shot.Block, length));
                break;
            case MusicShotEventKind.Ended:
                _playing.RemoveAll(run => run.Shot == definition && run.Block == shot.Block);
                break;
        }
    }

    /// <summary>Moves the playing blocks on by the units of the timeline passed.</summary>
    public void Tick(double units)
    {
        foreach (Run run in _playing)
        {
            run.Played += units;
        }
    }

    /// <summary>Lets every block go, as the music stops.</summary>
    public void Clear()
    {
        _queued.Clear();
        _playing.Clear();
    }

    public bool IsQueued(MusicShot shot, int block) => _queued.TryGetValue(shot, out int queued) && queued == block;

    /// <summary>The blocks queued, a shot's at most one each.</summary>
    public IEnumerable<(MusicShot Shot, int Block)> GetQueued() => _queued.Select(pair => (pair.Key, pair.Value));

    /// <summary>The share of a block played, 0 to 1; NaN when it is not playing.</summary>
    public double GetProgress(MusicShot shot, int block)
    {
        Run? run = _playing.FirstOrDefault(each => each.Shot == shot && each.Block == block);
        if (run is null)
        {
            return double.NaN;
        }

        return Math.Clamp(run.Played / Math.Max(run.Length, 1e-9), 0, 1);
    }

    private MusicShot? Find(string name) => _arrangement.Shots.FirstOrDefault(shot => string.Equals(shot.Name, name, StringComparison.OrdinalIgnoreCase));

    private sealed class Run(MusicShot shot, int block, double length)
    {
        public MusicShot Shot { get; } = shot;

        public int Block { get; } = block;

        public double Length { get; } = length;

        public double Played { get; set; }
    }
}
