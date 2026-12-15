using System;
using Straylight.Framework.Rules;

namespace Straylight.Framework;

/// <summary>Who holds the game paused, by tag. The game runs when the list is empty.</summary>
public sealed class PauseList
{
    private Tag[] _reasons = new Tag[4];
    private int _count;

    public bool IsPaused
    {
        get
        {
            return _count > 0;
        }
    }

    public void Set(Tag reason, bool paused)
    {
        int place = Find(reason);
        if (paused && place < 0)
        {
            if (_count == _reasons.Length)
            {
                Array.Resize(ref _reasons, _count * 2);
            }

            _reasons[_count] = reason;
            _count++;
        }
        else if (!paused && place >= 0)
        {
            _count--;
            _reasons[place] = _reasons[_count];
        }
    }

    public bool Has(Tag reason)
    {
        return Find(reason) >= 0;
    }

    private int Find(Tag reason)
    {
        for (int i = 0; i < _count; i++)
        {
            if (_reasons[i] == reason)
            {
                return i;
            }
        }

        return -1;
    }
}
