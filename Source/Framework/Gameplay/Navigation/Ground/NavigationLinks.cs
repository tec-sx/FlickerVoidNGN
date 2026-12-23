using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Navigation.Ground;

/// <summary>
/// Ways between two points of the ground that are not walked: each has an owner that carries the walker across, as a lift does. A
/// path uses one when that is the shorter way; a walker that comes to its start stands there (<see cref="Movers.MoverTable.Linked"/>)
/// until its owner takes it. A link whose end has no ground, or that is shut, is not used. Pattern: Data-oriented table.
/// </summary>
public sealed class NavigationLinks
{
    // An end lies on the ground no further off than this.
    private const float Reach = 0.5f;

    // A number is a row's place and, over it, how often the place was given, so a link that is gone is not taken for the next one.
    private const int PlaceBits = 16;
    private const int MostGiven = 1 << 14;

    private readonly Stack<int> _free = new Stack<int>();
    private Row[] _rows = new Row[16];
    private int _used;
    private End[] _ends = new End[32];
    private int _endCount;
    private bool _changed;

    public int Count
    {
        get
        {
            return _used - _free.Count;
        }
    }

    /// <summary>
    /// A way from one point to the other, and back when it goes both ways, that costs as much as walking so many metres, at least the
    /// distance between them; its number. The user's number is the owner's own.
    /// </summary>
    public int Add(Entity owner, Vector3 from, Vector3 to, float cost, bool bothWays, int user)
    {
        int place;
        if (!_free.TryPop(out place))
        {
            if (_used == _rows.Length)
            {
                Array.Resize(ref _rows, _used * 2);
            }

            place = _used;
            _used++;
        }

        ref Row row = ref _rows[place];
        row.Given = (row.Given + 1) % MostGiven;
        row.Owner = owner;
        row.From = from;
        row.To = to;
        row.Cost = MathF.Max(cost, Vector3.Distance(from, to));
        row.BothWays = bothWays;
        row.User = user;
        row.IsOpen = true;
        _changed = true;
        return (row.Given << PlaceBits) | place;
    }

    public void RemoveAll(Entity owner)
    {
        for (int i = 0; i < _used; i++)
        {
            if (!owner.IsNone && _rows[i].Owner == owner)
            {
                _rows[i].Owner = Entity.None;
                _rows[i].IsOpen = false;
                _free.Push(i);
                _changed = true;
            }
        }
    }

    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length && Count > 0; i++)
        {
            RemoveAll(destroyed[i]);
        }
    }

    /// <summary>Whether paths may use it from now on; who waits at a link that is shut looks for another way.</summary>
    public void SetOpen(int link, bool open)
    {
        RowOf(link).IsOpen = open;
    }

    public bool IsOpen(int link)
    {
        ref Row row = ref RowOf(link);
        return row.IsOpen && row.Given == link >> PlaceBits;
    }

    public Entity GetOwner(int link)
    {
        return RowOf(link).Owner;
    }

    public int GetUser(int link)
    {
        return RowOf(link).User;
    }

    // A crossing is a link walked one way: twice its number, and one more for the way back.
    internal static int LinkOf(int crossing)
    {
        return crossing >> 1;
    }

    internal static bool IsBack(int crossing)
    {
        return (crossing & 1) != 0;
    }

    internal float GetCost(int crossing)
    {
        return RowOf(LinkOf(crossing)).Cost;
    }

    /// <summary>Where on the ground the crossing starts.</summary>
    internal Vector3 GetStart(int crossing)
    {
        ref Row row = ref RowOf(LinkOf(crossing));
        return IsBack(crossing) ? row.GroundTo : row.GroundFrom;
    }

    /// <summary>Where on the ground the crossing ends.</summary>
    internal Vector3 GetEnd(int crossing)
    {
        return GetStart(crossing ^ 1);
    }

    /// <summary>The first of the crossings that start on the polygon, for <see cref="TryGetCrossing"/> to go on from.</summary>
    internal int FindFirst(int polygon)
    {
        int low = 0;
        int high = _endCount;
        while (low < high)
        {
            int middle = (low + high) >> 1;
            if (_ends[middle].Polygon < polygon)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    /// <summary>The crossing at the place in the list and the polygon it leads to, while it starts on the polygon.</summary>
    internal bool TryGetCrossing(int at, int polygon, out int crossing, out int target)
    {
        crossing = PathFinder.None;
        target = PathFinder.None;
        if (at >= _endCount || _ends[at].Polygon != polygon)
        {
            return false;
        }

        crossing = _ends[at].Crossing;
        target = _ends[at].Target;
        return true;
    }

    /// <summary>Finds the ground under every end again, where links or the ground changed.</summary>
    internal void Tie(PathFinder paths, bool rebuilt)
    {
        if (!_changed && (!rebuilt || Count == 0))
        {
            return;
        }

        _changed = false;
        _endCount = 0;
        for (int i = 0; i < _used; i++)
        {
            ref Row row = ref _rows[i];
            if (row.Owner.IsNone)
            {
                continue;
            }

            int crossing = ((row.Given << PlaceBits) | i) << 1;
            int from;
            int to;
            bool starts = paths.FindPolygon(row.From, Reach, out from, out row.GroundFrom);
            if (!starts || !paths.FindPolygon(row.To, Reach, out to, out row.GroundTo))
            {
                continue;
            }

            AddEnd(from, crossing, to);
            if (row.BothWays)
            {
                AddEnd(to, crossing | 1, from);
            }
        }
    }

    private ref Row RowOf(int link)
    {
        return ref _rows[link & ((1 << PlaceBits) - 1)];
    }

    // Kept in the order of their polygons.
    private void AddEnd(int polygon, int crossing, int target)
    {
        if (_endCount == _ends.Length)
        {
            Array.Resize(ref _ends, _endCount * 2);
        }

        int at = _endCount;
        while (at > 0 && _ends[at - 1].Polygon > polygon)
        {
            _ends[at] = _ends[at - 1];
            at--;
        }

        _ends[at].Polygon = polygon;
        _ends[at].Crossing = crossing;
        _ends[at].Target = target;
        _endCount++;
    }

    private struct Row
    {
        public Entity Owner;
        public Vector3 From;
        public Vector3 To;
        public Vector3 GroundFrom;
        public Vector3 GroundTo;
        public float Cost;
        public int User;
        public int Given;
        public bool BothWays;
        public bool IsOpen;
    }

    private struct End
    {
        public int Polygon;
        public int Crossing;
        public int Target;
    }
}
