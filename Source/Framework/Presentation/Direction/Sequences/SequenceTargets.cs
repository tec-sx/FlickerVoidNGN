using System;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Presentation.Direction.Sequences;

/// <summary>The values tracks can drive, by the tag a track names; looked up once when a play starts. Pattern: Registry.</summary>
public sealed class SequenceTargets
{
    private SequenceTarget?[] _targets = new SequenceTarget?[64];
    private int _count;

    public int Count
    {
        get
        {
            return _count;
        }
    }

    /// <summary>Puts the target under the tag, in place of the one there was.</summary>
    public void Register(Tag name, SequenceTarget target)
    {
        if (name.IsNone)
        {
            throw new ArgumentException("A sequence target is registered under a tag.", nameof(name));
        }

        if (name.Index >= _targets.Length)
        {
            int size = _targets.Length * 2;
            while (size <= name.Index)
            {
                size *= 2;
            }

            Array.Resize(ref _targets, size);
        }

        if (_targets[name.Index] is null)
        {
            _count++;
        }

        _targets[name.Index] = target;
    }

    public SequenceTarget? Find(Tag name)
    {
        if (name.IsNone || name.Index >= _targets.Length)
        {
            return null;
        }

        return _targets[name.Index];
    }
}
