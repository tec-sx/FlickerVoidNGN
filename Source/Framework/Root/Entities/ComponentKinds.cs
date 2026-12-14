using System;

namespace Straylight.Framework.Entities;

/// <summary>Every kind of component there is, by name, each declared once by the part that owns its table. Looked up while loading, never in a frame.</summary>
public sealed class ComponentKinds
{
    private ComponentKind[] _kinds = new ComponentKind[16];
    private int _count;

    /// <summary>Every kind, in reading order; kinds of the same order in the order they were declared.</summary>
    public ReadOnlySpan<ComponentKind> All
    {
        get
        {
            return new ReadOnlySpan<ComponentKind>(_kinds, 0, _count);
        }
    }

    public void Register(ComponentKind kind)
    {
        if (Find(kind.Name) != null)
        {
            throw new InvalidOperationException("The component kind '" + kind.Name + "' was declared twice.");
        }

        if (_count == _kinds.Length)
        {
            Array.Resize(ref _kinds, _kinds.Length * 2);
        }

        int place = _count;
        while (place > 0 && _kinds[place - 1].Order > kind.Order)
        {
            _kinds[place] = _kinds[place - 1];
            place--;
        }

        _kinds[place] = kind;
        _count++;
    }

    public ComponentKind? Find(string name)
    {
        for (int i = 0; i < _count; i++)
        {
            if (string.Equals(_kinds[i].Name, name, StringComparison.Ordinal))
            {
                return _kinds[i];
            }
        }

        return null;
    }
}
