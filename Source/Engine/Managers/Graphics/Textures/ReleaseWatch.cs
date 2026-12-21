namespace Straylight.Engine.Managers.Graphics.Textures;

/// <summary>
/// Watches the oldest wait for an importer's release that the GPU's queue has not finished: held for longer than the limit, the
/// importer is taken to have stopped releasing. Times are in any one unit, as the caller's clock counts them.
/// </summary>
internal struct ReleaseWatch
{
    private ulong _value;
    private long _since;
    private bool _told;

    /// <summary>Whether a wait is watched.</summary>
    public readonly bool IsWatching
    {
        get { return _value != 0; }
    }

    /// <summary>Watches the wait that ends at the timeline value, unless an older one is watched still.</summary>
    public void Watch(ulong value, long now)
    {
        if (_value != 0)
        {
            return;
        }

        _value = value;
        _since = now;
    }

    /// <summary>
    /// Whether the watched wait has been held for longer than the limit. A wait the GPU has finished is let go, and with it that
    /// its holder was told of.
    /// </summary>
    public bool IsHeld(ulong completed, long now, long limit)
    {
        if (_value == 0)
        {
            return false;
        }

        if (completed >= _value)
        {
            _value = 0;
            _told = false;
            return false;
        }

        return now - _since > limit;
    }

    /// <summary>True the first time it is asked while one wait is held, so the log has one line for it.</summary>
    public bool TakeTold()
    {
        if (_told)
        {
            return false;
        }

        _told = true;
        return true;
    }
}
