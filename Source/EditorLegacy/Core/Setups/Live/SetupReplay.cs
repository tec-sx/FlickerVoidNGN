namespace FlickerVoid.EditorLegacy.Core.Setups.Live;

/// <summary>The last seconds of a live character, frame by frame, which the replay plays back; older frames fall off.</summary>
public sealed class SetupReplay
{
    /// <summary>The rounding a frame's time may carry from the frames' seconds added up.</summary>
    private const float TimeSlop = 1e-4f;

    private readonly List<LiveFrame> _frames = [];

    /// <summary>How many seconds it keeps.</summary>
    public float Keeps { get; set; } = 10;

    public IReadOnlyList<LiveFrame> Frames => _frames;

    public LiveFrame? Newest => _frames.Count > 0 ? _frames[^1] : null;

    /// <summary>How many seconds the kept frames cover.</summary>
    public float Length => _frames.Count > 1 ? _frames[^1].Time - _frames[0].Time : 0;

    public void Add(LiveFrame frame)
    {
        _frames.Add(frame);
        float oldest = frame.Time - Keeps - TimeSlop;
        int gone = 0;
        while (gone < _frames.Count - 1 && _frames[gone].Time < oldest)
        {
            gone++;
        }

        _frames.RemoveRange(0, gone);
    }

    public void Clear() => _frames.Clear();

    /// <summary>The index of the last frame at or before <paramref name="time"/>, the first for an earlier time; -1 when empty.</summary>
    public int FindIndex(float time)
    {
        if (_frames.Count == 0)
        {
            return -1;
        }

        int low = 0;
        int high = _frames.Count - 1;
        while (low < high)
        {
            int middle = (low + high + 1) / 2;
            if (_frames[middle].Time <= time)
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        return low;
    }
}
