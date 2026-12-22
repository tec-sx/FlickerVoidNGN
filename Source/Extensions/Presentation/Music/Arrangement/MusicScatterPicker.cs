using Straylight.Engine.Services.Mathematics;

namespace Straylight.Extensions.Presentation.Music.Arrangement;

/// <summary>Picks which of a scatter layer's sounds plays next, in the layer's order, rolling the layer's own random when at random.</summary>
public struct MusicScatterPicker
{
    public readonly MusicScatterOrderType Order;
    public readonly int Count;
    private int _last;
    private int _step;

    public MusicScatterPicker(MusicScatterOrderType order, int count)
    {
        Order = order;
        Count = count;
        _last = -1;
        _step = 1;
    }

    /// <summary>The index of the next sound; 0 while there is one or none.</summary>
    public int Next(ref SeededRandom random)
    {
        if (Count <= 1)
        {
            return 0;
        }

        switch (Order)
        {
            case MusicScatterOrderType.Forward:
                _last = (_last + 1) % Count;
                break;
            case MusicScatterOrderType.Backward:
                if (_last <= 0)
                {
                    _last = Count - 1;
                }
                else
                {
                    _last--;
                }

                break;
            case MusicScatterOrderType.PingPong:
                _last = Bounce();
                break;
            default:
                _last = PickOther(ref random);
                break;
        }

        return _last;
    }

    private int Bounce()
    {
        if (_last < 0)
        {
            return 0;
        }

        int next = _last + _step;
        if (next < 0 || next >= Count)
        {
            _step = -_step;
            next = _last + _step;
        }

        return next;
    }

    /// <summary>A random sound other than the last one.</summary>
    private int PickOther(ref SeededRandom random)
    {
        if (_last < 0)
        {
            return random.Next(0, Count);
        }

        int pick = random.Next(0, Count - 1);
        if (pick >= _last)
        {
            pick++;
        }

        return pick;
    }
}
