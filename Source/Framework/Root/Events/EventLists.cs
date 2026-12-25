using System;
using System.Collections.Generic;

namespace Straylight.Framework.Events;

/// <summary>
/// The event lists kits share, by the type of their rows: declared by the one kit that fills it, taken once by any kit that reads it,
/// so two kits that do not know each other meet here. Pattern: Registry.
/// </summary>
public sealed class EventLists
{
    private readonly Dictionary<Type, Entry> _lists = new Dictionary<Type, Entry>();

    /// <summary>The list its owner fills; one owner per type of row.</summary>
    public EventList<T> Declare<T>(object owner) where T : struct
    {
        Entry entry;
        EventList<T> list = Find<T>(out entry);
        if (entry.Owner != null && !ReferenceEquals(entry.Owner, owner))
        {
            throw new InvalidOperationException("An event list of that type already has an owner.");
        }

        entry.Owner = owner;
        return list;
    }

    /// <summary>A reader takes it once, when its kit starts, and keeps it; a list nobody fills stays empty.</summary>
    public EventList<T> Get<T>() where T : struct
    {
        return Find<T>(out _);
    }

    /// <summary>Empties every list the owner declared, when the owner's turn comes round.</summary>
    public void Clear(object owner)
    {
        foreach (Entry entry in _lists.Values)
        {
            if (ReferenceEquals(entry.Owner, owner))
            {
                entry.Clear();
            }
        }
    }

    private EventList<T> Find<T>(out Entry entry) where T : struct
    {
        Entry? found;
        if (_lists.TryGetValue(typeof(T), out found))
        {
            entry = found;
            return (EventList<T>)found.List;
        }

        EventList<T> list = new EventList<T>();
        entry = new Entry(list, list.Clear);
        _lists.Add(typeof(T), entry);
        return list;
    }

    private sealed class Entry
    {
        public readonly object List;
        public readonly Action Clear;
        public object? Owner;

        public Entry(object list, Action clear)
        {
            List = list;
            Clear = clear;
        }
    }
}
