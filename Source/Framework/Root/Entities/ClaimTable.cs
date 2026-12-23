using System;
using System.Collections.Generic;

namespace Straylight.Framework.Entities;

/// <summary>
/// Who holds which place of a thing, and until when: a seat of a bench, a mark in a dance, a berth of a boat. It does not know what a
/// place is for, so whoever owns such places keeps a table of its own. A place has one holder and a holder one place; a claim whose
/// time is over holds nothing, and the place is the next one's who asks.
/// </summary>
public sealed class ClaimTable
{
    /// <summary>The time of a claim that lasts until it is given up.</summary>
    public const double Forever = double.PositiveInfinity;

    private readonly EntityMap _map = new EntityMap(16);
    private readonly Dictionary<ulong, Entity> _holders = new Dictionary<ulong, Entity>();
    private Claim[] _claims;

    public ClaimTable()
    {
        _claims = new Claim[_map.Capacity];
    }

    public int Count
    {
        get
        {
            return _map.Count;
        }
    }

    /// <summary>Whether nobody but <paramref name="who"/> holds the place now.</summary>
    public bool IsFree(Entity thing, int place, Entity who, double now)
    {
        Entity holder = GetHolder(thing, place, now);
        return holder.IsNone || holder == who;
    }

    /// <summary>Who holds the place now, or none.</summary>
    public Entity GetHolder(Entity thing, int place, double now)
    {
        Entity holder;
        ulong key = KeyOf(thing, place);
        if (!_holders.TryGetValue(key, out holder) || _claims[_map.GetRow(holder)].Until < now)
        {
            return Entity.None;
        }

        return holder;
    }

    /// <summary>Holds the place for them until the time, instead of any other they held; false, and all as it was, when it is another's.</summary>
    public bool Take(Entity thing, int place, Entity who, double now, double until)
    {
        if (thing.IsNone || who.IsNone || !IsFree(thing, place, who, now))
        {
            return false;
        }

        ulong key = KeyOf(thing, place);
        Entity late;
        if (_holders.TryGetValue(key, out late))
        {
            Release(late);
        }

        Release(who);
        int row = _map.Add(who);
        if (row == _claims.Length)
        {
            Array.Resize(ref _claims, _map.Capacity);
        }

        _claims[row].Key = key;
        _claims[row].Until = until;
        _holders.Add(key, who);
        return true;
    }

    /// <summary>Gives up the place they hold; false for one who holds none.</summary>
    public bool Release(Entity who)
    {
        int row = _map.GetRow(who);
        if (row < 0)
        {
            return false;
        }

        _holders.Remove(_claims[row].Key);
        int gap;
        int moved;
        _map.Remove(who, out gap, out moved);
        _claims[gap] = _claims[moved];
        return true;
    }

    private static ulong KeyOf(Entity thing, int place)
    {
        return ((ulong)thing.Value << 32) | (uint)place;
    }

    // The place as one number: the thing above, the place's number below.
    private struct Claim
    {
        public ulong Key;
        public double Until;
    }
}
