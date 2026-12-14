namespace FlickerVoid.EngineLegacy.Audio.Music;

/// <summary>Picks which of a scatter layer's sounds plays next, in the layer's order.</summary>
public sealed class MusicScatterPicker(MusicScatterOrder order, int count, Random random)
{
    private int _last = -1;
    private int _step = 1;

    /// <summary>The index of the next sound; 0 while there is one or none.</summary>
    public int Next()
    {
        if (count <= 1)
        {
            return 0;
        }

        _last = order switch
        {
            MusicScatterOrder.Forward => (_last + 1) % count,
            MusicScatterOrder.Backward => _last <= 0 ? count - 1 : _last - 1,
            MusicScatterOrder.PingPong => Bounce(),
            _ => PickOther(),
        };
        return _last;
    }

    private int Bounce()
    {
        if (_last < 0)
        {
            return 0;
        }

        int next = _last + _step;
        if (next < 0 || next >= count)
        {
            _step = -_step;
            next = _last + _step;
        }

        return next;
    }

    /// <summary>A random sound other than the last one.</summary>
    private int PickOther()
    {
        if (_last < 0)
        {
            return random.Next(count);
        }

        int pick = random.Next(count - 1);
        if (pick >= _last)
        {
            pick++;
        }

        return pick;
    }
}
