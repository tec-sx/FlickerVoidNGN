using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Common;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Mathematics;
using Straylight.Engine.Services.Time;
using Straylight.Engine.Threads;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Shapes;
using Straylight.Framework.Physics.Triggers;

namespace Straylight.Framework.Navigation.Ground;

/// <summary>
/// Finds ways over the walkable ground, round the bodies marked as obstacles. The ground is tiles on one grid over the world, each
/// built from the physics world's surfaces where they are, on background jobs while frames go by: ground that came, went or was put
/// elsewhere at once, ground that moves once it has stayed still a while; what was there is walked until the new tile is taken. A
/// tile whose last surface went is given up. A path is a search over the polygons, then the shortest
/// line through their openings, with a point wherever it crosses from one polygon into the next, so each stretch lies on one
/// polygon and its heights are true; it may cross a link (<see cref="NavigationLinks"/>), whose start and end are then two of its
/// points. Not safe to call from more than one thread.
/// </summary>
public sealed class PathFinder
{
    internal const int PolygonBits = 12;
    internal const int MaxPolygons = 1 << PolygonBits;
    internal const int None = -1;
    private const int PolygonMask = MaxPolygons - 1;
    private const float HeuristicScale = 0.999f;
    private const float Touching = 0.01f;
    private const int MaxMoveVisits = 16;
    private const int MaxTiles = 1 << (31 - PolygonBits);

    // About what a background thread builds in a frame of 60 Hz.
    private const int JobsPerThread = 24;

    private readonly PhysicsManager _physics;
    private readonly ThreadManager _threads;
    private readonly LogCategory _log;
    private readonly NavigationOptions _options;
    private readonly TileBuilder _builder;
    private readonly float _tileSize;
    private readonly Dictionary<long, int> _slots = new Dictionary<long, int>();
    private NavigationTile[] _tiles = new NavigationTile[64];
    private int _tileCount;
    private double _time;
    private int[] _waiting = new int[64];
    private int _waitingCount;
    private int[] _dirty = new int[64];
    private int _dirtyCount;
    private readonly Stack<int> _freeSlots = new Stack<int>();
    private readonly Stack<TileJob> _freeJobs = new Stack<TileJob>();
    private readonly List<TileJob> _jobs = new List<TileJob>();
    private Bounds[] _gathered = new Bounds[16];
    private TriangleList[] _inputs = new TriangleList[16];
    private int _started;
    private int _unbuilt;
    private bool _full;
    private int[] _changed = new int[16];
    private int _changedCount;
    private int[] _relinked = new int[64];
    private int _relinkCount;
    private int _relinkStamp;
    private int _search;
    private HeapEntry[] _heap = new HeapEntry[256];
    private int _heapCount;
    private int[] _route = new int[256];
    private Vector3[] _lefts = new Vector3[256];
    private Vector3[] _rights = new Vector3[256];
    private Vector3[] _found = new Vector3[64];
    private int[] _crossed = new int[64];
    private int _polygonCount;
    private int _builtLastUpdate;
    private double _buildMilliseconds;
    private int _searches;
    private double _searchMilliseconds;

    internal PathFinder(PhysicsManager physics, ThreadManager threads, NavigationOptions options, LogCategory log)
    {
        _physics = physics;
        _threads = threads;
        _options = options;
        _log = log;
        _builder = new TileBuilder(options);
        _tileSize = options.TileSize;
        Areas = new NavigationAreas();
        Links = new NavigationLinks();
    }

    /// <summary>The kinds of ground and what covers it.</summary>
    public NavigationAreas Areas { get; }

    /// <summary>The ways between two points that somebody carries walkers over.</summary>
    public NavigationLinks Links { get; }

    /// <summary>For each point of the way last found, the crossing that starts there (<see cref="NavigationLinks"/>), or <see cref="None"/>.</summary>
    internal ReadOnlySpan<int> WayCrossings
    {
        get
        {
            return _crossed;
        }
    }

    /// <summary>Tiles with ground on them or near it, built or waiting to be.</summary>
    public int TileCount
    {
        get
        {
            return _tileCount - _freeSlots.Count;
        }
    }

    /// <summary>False while ground that came waits for its first build, as after a travel: movers look for no way until it is there.</summary>
    public bool IsReady
    {
        get
        {
            return _unbuilt == 0;
        }
    }

    public int PolygonCount
    {
        get
        {
            return _polygonCount;
        }
    }

    /// <summary>True while a tile waits to be built for the first time or again, or is being built.</summary>
    public bool IsBuilding
    {
        get
        {
            return WaitingTiles > 0;
        }
    }

    internal int WaitingTiles
    {
        get
        {
            return _waitingCount + _dirtyCount + _jobs.Count;
        }
    }

    internal int BuiltLastUpdate
    {
        get
        {
            return _builtLastUpdate;
        }
    }

    internal double BuildMilliseconds
    {
        get
        {
            return _buildMilliseconds;
        }
    }

    internal int Searches
    {
        get
        {
            return _searches;
        }
    }

    internal double SearchMilliseconds
    {
        get
        {
            return _searchMilliseconds;
        }
    }

    /// <summary>The slots of the tiles built in the last update; paths over them are found again.</summary>
    internal ReadOnlySpan<int> ChangedSlots
    {
        get
        {
            return new ReadOnlySpan<int>(_changed, 0, _changedCount);
        }
    }

    /// <summary>
    /// The way from one point to another as points to walk through, the first where the walk starts and the last where it ends, as
    /// many as <paramref name="points"/> holds; 0 when there is no ground near either point. When the end cannot be reached the way
    /// ends at the nearest point that can.
    /// </summary>
    public int FindPath(Vector3 from, Vector3 to, Span<Vector3> points)
    {
        return FindPath(from, to, 0, points);
    }

    /// <summary>The same for one that refuses some kinds of ground, bit k for kind k: it goes round them, and only out of one it stands on.</summary>
    public int FindPath(Vector3 from, Vector3 to, uint refused, Span<Vector3> points)
    {
        ReadOnlySpan<Vector3> way = FindWay(from, to, refused);
        int written = Math.Min(way.Length, points.Length);
        way.Slice(0, written).CopyTo(points);
        return written;
    }

    /// <summary>True when the ground lies under or over the point within half a walker's height.</summary>
    public bool IsWalkable(Vector3 point)
    {
        float reach = _options.WalkerHeight * 0.5f;
        int first = TileOf(point.X - Touching);
        int last = TileOf(point.X + Touching);
        int firstZ = TileOf(point.Z - Touching);
        int lastZ = TileOf(point.Z + Touching);
        for (int z = firstZ; z <= lastZ; z++)
        {
            for (int x = first; x <= last; x++)
            {
                NavigationTile? tile = TileAt(x, z);
                if (tile is null)
                {
                    continue;
                }

                for (int p = 0; p < tile.PolygonCount; p++)
                {
                    Vector3 low = tile.Lows[p];
                    Vector3 high = tile.Highs[p];
                    if (point.X < low.X - Touching || point.X > high.X + Touching || point.Z < low.Z - Touching || point.Z > high.Z + Touching)
                    {
                        continue;
                    }

                    if (low.Y > point.Y + reach || high.Y < point.Y - reach)
                    {
                        continue;
                    }

                    Vector3 closest = GetClosestPoint(tile, p, point);
                    if (DistanceSquaredAcross(closest, point) <= Touching * Touching && MathF.Abs(closest.Y - point.Y) <= reach)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>The nearest point of the ground within the range of the point, across and up or down.</summary>
    public bool FindNearest(Vector3 point, float range, out Vector3 walkable)
    {
        return FindPolygon(point, range, out _, out walkable);
    }

    /// <summary>The kind of the ground nearest the point, within half a walker's height; false where there is none.</summary>
    public bool TryGetKind(Vector3 point, out byte kind)
    {
        int polygon;
        if (!FindPolygon(point, _options.WalkerHeight * 0.5f, out polygon, out _))
        {
            kind = 0;
            return false;
        }

        kind = _tiles[polygon >> PolygonBits].Kinds[polygon & PolygonMask];
        return true;
    }

    /// <summary>Builds the tiles over the area again at the next update, all of them, without waiting for their ground to settle.</summary>
    public void Rebuild(in Bounds area)
    {
        MarkTiles(in area, false);
    }

    internal void Update(float seconds)
    {
        _time += seconds;
        _changedCount = 0;
        _builtLastUpdate = 0;
        _buildMilliseconds = 0;
        _searches = 0;
        _searchMilliseconds = 0;
        ReadOnlySpan<Bounds> changes = _physics.SurfaceChanges;
        int placed = _physics.SurfacesPlaced;
        for (int i = 0; i < changes.Length; i++)
        {
            // What came, went or was put somewhere is ground at once, as after a travel; what moves, such as a door, settles first.
            MarkTiles(in changes[i], i >= placed);
        }

        ReadOnlySpan<Bounds> covered = Areas.Changes;
        for (int i = 0; i < covered.Length; i++)
        {
            MarkCovered(in covered[i]);
        }

        Areas.ClearChanges();

        if (!IsBuilding)
        {
            return;
        }

        long start = TimeManager.GetTimestamp();
        _relinkStamp++;
        _relinkCount = 0;
        TakeBuilt();
        StartBuilds();
        TakeBuilt();
        for (int i = 0; i < _relinkCount; i++)
        {
            Link(_tiles[_relinked[i]]);
        }

        Links.Tie(this, _relinkCount > 0);

        _buildMilliseconds = TimeManager.GetMilliseconds(start, TimeManager.GetTimestamp());
    }

    /// <summary>As <see cref="FindPath"/>, the whole way, in points the next search writes over.</summary>
    internal ReadOnlySpan<Vector3> FindWay(Vector3 from, Vector3 to, uint refused)
    {
        long start = TimeManager.GetTimestamp();
        int count = Search(from, to, refused);
        _searches++;
        _searchMilliseconds += TimeManager.GetMilliseconds(start, TimeManager.GetTimestamp());
        return new ReadOnlySpan<Vector3>(_found, 0, count);
    }

    /// <summary>The polygon nearest the point within the range, and the nearest point on it.</summary>
    internal bool FindPolygon(Vector3 point, float range, out int polygon, out Vector3 nearest)
    {
        polygon = None;
        nearest = point;
        float best = float.MaxValue;
        int first = TileOf(point.X - range);
        int last = TileOf(point.X + range);
        int firstZ = TileOf(point.Z - range);
        int lastZ = TileOf(point.Z + range);
        if (GridCell.Count(first, last, firstZ, lastZ) > _tileCount)
        {
            for (int slot = 0; slot < _tileCount; slot++)
            {
                NavigationTile tile = _tiles[slot];
                if (tile.X >= first && tile.X <= last && tile.Z >= firstZ && tile.Z <= lastZ)
                {
                    SearchTile(tile, point, range, ref best, ref polygon, ref nearest);
                }
            }

            return polygon != None && best <= range * range;
        }

        for (int z = firstZ; z <= lastZ; z++)
        {
            for (int x = first; x <= last; x++)
            {
                NavigationTile? tile = TileAt(x, z);
                if (tile is not null)
                {
                    SearchTile(tile, point, range, ref best, ref polygon, ref nearest);
                }
            }
        }

        return polygon != None && best <= range * range;
    }

    private static void SearchTile(NavigationTile tile, Vector3 point, float range, ref float best, ref int polygon, ref Vector3 nearest)
    {
        for (int p = 0; p < tile.PolygonCount; p++)
        {
            Vector3 low = tile.Lows[p];
            Vector3 high = tile.Highs[p];
            if (low.X > point.X + range || high.X < point.X - range || low.Z > point.Z + range || high.Z < point.Z - range)
            {
                continue;
            }

            if (low.Y > point.Y + range || high.Y < point.Y - range)
            {
                continue;
            }

            Vector3 closest = GetClosestPoint(tile, p, point);
            float distance = Vector3.DistanceSquared(closest, point);
            if (distance < best)
            {
                best = distance;
                polygon = MakeRef(tile.Slot, p);
                nearest = closest;
            }
        }
    }

    /// <summary>The build stamp of the polygon's tile, which changes when the tile is built again; -1 for no polygon.</summary>
    internal int GetStamp(int polygon)
    {
        if (polygon == None)
        {
            return -1;
        }

        return _tiles[polygon >> PolygonBits].Stamp;
    }

    /// <summary>The height of the ground of the polygon under or over the point.</summary>
    internal float GetHeight(int polygon, Vector3 point)
    {
        NavigationTile tile = _tiles[polygon >> PolygonBits];
        return GetHeight(tile, polygon & PolygonMask, point);
    }

    /// <summary>
    /// As far toward the point as the ground allows from where a walker stands, sliding along walls: the polygons near are searched
    /// out from the one it is on, and the point is kept where it lies on one of them, else the nearest point of a wall; ground of a
    /// refused kind is a wall to one that is not on it.
    /// </summary>
    internal Vector3 MoveAlong(int polygon, Vector3 from, Vector3 to, uint refused, out int reached)
    {
        Span<int> visited = stackalloc int[MaxMoveVisits];
        int visitedCount = 1;
        visited[0] = polygon;
        Vector3 best = from;
        float bestDistance = float.MaxValue;
        reached = polygon;
        Vector3 middle = (from + to) * 0.5f;
        float reach = Vector2.Distance(new Vector2(from.X, from.Z), new Vector2(to.X, to.Z)) * 0.5f + 0.001f;
        float reachSquared = reach * reach;
        if (IsRefused(polygon, refused))
        {
            refused = 0;
        }

        for (int v = 0; v < visitedCount; v++)
        {
            int current = visited[v];
            NavigationTile tile = _tiles[current >> PolygonBits];
            int p = current & PolygonMask;
            if (IsInside(tile, p, to))
            {
                reached = current;
                best = to;
                break;
            }

            int corners = tile.CornerCounts[p];
            int firstLink = tile.FirstLinks[p];
            int linkCount = tile.LinkCounts[p];
            for (int j = 0; j < corners; j++)
            {
                bool open = false;
                for (int l = firstLink; l < firstLink + linkCount; l++)
                {
                    ref NavigationLink link = ref tile.Links[l];
                    if (link.Edge != j || IsRefused(link.Target, refused))
                    {
                        continue;
                    }

                    open = true;
                    if (visitedCount == MaxMoveVisits || Contains(visited.Slice(0, visitedCount), link.Target))
                    {
                        continue;
                    }

                    if (DistanceToSegmentSquared(middle, link.Left, link.Right) > reachSquared)
                    {
                        continue;
                    }

                    visited[visitedCount] = link.Target;
                    visitedCount++;
                }

                if (open)
                {
                    continue;
                }

                Vector3 a = tile.GetCorner(p, j);
                Vector3 b = tile.GetCorner(p, (j + 1) % corners);
                float t = ClosestOnSegment(to, a, b);
                Vector3 onWall = Vector3.Lerp(a, b, t);
                float distance = DistanceSquaredAcross(onWall, to);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = onWall;
                    reached = current;
                }
            }
        }

        NavigationTile reachedTile = _tiles[reached >> PolygonBits];
        best.Y = GetHeight(reachedTile, reached & PolygonMask, best);
        return best;
    }

    private bool IsRefused(int polygon, uint refused)
    {
        if (refused == 0)
        {
            return false;
        }

        byte kind = _tiles[polygon >> PolygonBits].Kinds[polygon & PolygonMask];
        return (refused >> kind & 1) != 0;
    }

    internal void GetTile(int slot, out int x, out int z)
    {
        NavigationTile tile = _tiles[slot];
        x = tile.X;
        z = tile.Z;
    }

    /// <summary>The tile of a coordinate along x or z.</summary>
    internal int TileOf(float coordinate)
    {
        return GridCell.Of(coordinate, _tileSize);
    }

    private static int MakeRef(int slot, int polygon)
    {
        return (slot << PolygonBits) | polygon;
    }

    private NavigationTile? TileAt(int x, int z)
    {
        int slot;
        if (!_slots.TryGetValue(PairKey.Of(x, z), out slot))
        {
            return null;
        }

        return _tiles[slot];
    }

    // A change of the ground touches the tiles within reach of it; tiles never built wait to be built at once, built ones settle first.
    private void MarkTiles(in Bounds area, bool settle)
    {
        float margin = _builder.Margin;
        int first = TileOf(area.Min.X - margin);
        int last = TileOf(area.Max.X + margin);
        int firstZ = TileOf(area.Min.Z - margin);
        int lastZ = TileOf(area.Max.Z + margin);
        for (int z = firstZ; z <= lastZ; z++)
        {
            for (int x = first; x <= last; x++)
            {
                long key = PairKey.Of(x, z);
                int slot;
                if (!_slots.TryGetValue(key, out slot))
                {
                    if (_tileCount == MaxTiles)
                    {
                        TellFull();
                        return;
                    }

                    slot = AddTile(x, z);
                    _slots.Add(key, slot);
                }

                MarkTile(_tiles[slot], settle);
            }
        }
    }

    private void MarkTile(NavigationTile tile, bool settle)
    {
        if (tile.IsQueued)
        {
            return;
        }

        if (!tile.IsBuilt || !settle)
        {
            tile.IsQueued = true;
            Append(ref _waiting, ref _waitingCount, tile.Slot);
            return;
        }

        tile.ChangedAt = _time;
        if (!tile.IsDirty)
        {
            tile.IsDirty = true;
            Append(ref _dirty, ref _dirtyCount, tile.Slot);
        }
    }

    // A cover makes no ground: it touches the tiles that are there.
    private void MarkCovered(in Bounds area)
    {
        float margin = _builder.Margin;
        int first = TileOf(area.Min.X - margin);
        int last = TileOf(area.Max.X + margin);
        int firstZ = TileOf(area.Min.Z - margin);
        int lastZ = TileOf(area.Max.Z + margin);
        for (int slot = 0; slot < _tileCount; slot++)
        {
            NavigationTile tile = _tiles[slot];
            if (tile.X >= first && tile.X <= last && tile.Z >= firstZ && tile.Z <= lastZ && _slots.ContainsKey(PairKey.Of(tile.X, tile.Z)))
            {
                MarkTile(tile, false);
            }
        }
    }

    private void TellFull()
    {
        if (!_full)
        {
            _full = true;
            _log.Write(LogLevel.Warning, "The ground has more tiles than a path can name (524,288); what lies beyond them is not walkable.");
        }
    }

    private int AddTile(int x, int z)
    {
        int slot;
        if (!_freeSlots.TryPop(out slot))
        {
            if (_tileCount == _tiles.Length)
            {
                Array.Resize(ref _tiles, _tiles.Length * 2);
            }

            slot = _tileCount;
            _tiles[slot] = new NavigationTile(slot);
            _tileCount++;
        }

        NavigationTile tile = _tiles[slot];
        tile.X = x;
        tile.Z = z;
        tile.IsBuilt = false;
        _unbuilt++;
        return slot;
    }

    // Starts a job for each tile that came, went or was put elsewhere, then for the changed ones that settled, as many as there is
    // room for; the rest, and those a job is building already, wait for the next update.
    private void StartBuilds()
    {
        int room = int.MaxValue;
        if (_threads.BackgroundCount > 0)
        {
            room = (_threads.BackgroundCount * JobsPerThread) - _jobs.Count;
        }

        _started = 0;
        int kept = 0;
        for (int i = 0; i < _waitingCount; i++)
        {
            int slot = _waiting[i];
            NavigationTile tile = _tiles[slot];
            if (_started == room || tile.Job is not null)
            {
                _waiting[kept] = slot;
                kept++;
                continue;
            }

            tile.IsQueued = false;
            tile.IsDirty = false;
            Gather(tile);
        }

        _waitingCount = kept;
        kept = 0;
        double settle = _options.SettleSeconds;
        for (int i = 0; i < _dirtyCount; i++)
        {
            int slot = _dirty[i];
            NavigationTile tile = _tiles[slot];
            if (!tile.IsDirty)
            {
                continue;
            }

            if (_started == room || tile.Job is not null || _time - tile.ChangedAt < settle)
            {
                _dirty[kept] = slot;
                kept++;
                continue;
            }

            tile.IsDirty = false;
            Gather(tile);
        }

        _dirtyCount = kept;
        if (_started == 0)
        {
            return;
        }

        ReadOnlySpan<Bounds> areas = new ReadOnlySpan<Bounds>(_gathered, 0, _started);
        ReadOnlySpan<TriangleList> inputs = new ReadOnlySpan<TriangleList>(_inputs, 0, _started);
        _physics.GetSurfaces(areas, inputs);
        for (int i = _jobs.Count - _started; i < _jobs.Count; i++)
        {
            _threads.Start(_jobs[i]);
        }
    }

    // Gives the tile a job and notes the area its ground is read over, a little past its sides.
    private void Gather(NavigationTile tile)
    {
        TileJob? job;
        if (!_freeJobs.TryPop(out job))
        {
            job = new TileJob(_builder);
        }

        job.Tile = tile;
        job.Input.Clear();
        tile.Job = job;
        _jobs.Add(job);
        if (_started == _gathered.Length)
        {
            Array.Resize(ref _gathered, _started * 2);
            Array.Resize(ref _inputs, _started * 2);
        }

        float margin = _builder.Margin;
        Vector3 min = new Vector3((tile.X * _tileSize) - margin, float.MinValue, (tile.Z * _tileSize) - margin);
        Vector3 max = new Vector3(((tile.X + 1) * _tileSize) + margin, float.MaxValue, ((tile.Z + 1) * _tileSize) + margin);
        Areas.Gather(min.X, min.Z, max.X, max.Z, job.Covers);
        _gathered[_started] = new Bounds(min, max);
        _inputs[_started] = job.Input;
        _started++;
    }

    // Takes the polygons of every job that is done, and notes the tiles to be linked anew.
    private void TakeBuilt()
    {
        int kept = 0;
        for (int i = 0; i < _jobs.Count; i++)
        {
            TileJob job = _jobs[i];
            if (!job.IsDone)
            {
                _jobs[kept] = job;
                kept++;
                continue;
            }

            Take(job);
            _freeJobs.Push(job);
            _builtLastUpdate++;
        }

        _jobs.RemoveRange(kept, _jobs.Count - kept);
    }

    private void Take(TileJob job)
    {
        NavigationTile tile = job.Tile!;
        NavigationTileData output = job.Output;
        if (job.Failure is not null)
        {
            string place = string.Format(CultureInfo.InvariantCulture, "x {0:0.#}, z {1:0.#}", (tile.X + 0.5f) * _tileSize, (tile.Z + 0.5f) * _tileSize);
            _log.Write(LogLevel.Warning, "The walkable ground round " + place + " could not be built; it is left without polygons.", job.Failure);
            output.PolygonCount = 0;
            output.PointCount = 0;
        }

        if (output.PolygonCount > MaxPolygons)
        {
            _log.Write(LogLevel.Warning, "A tile of the walkable ground has more polygons than a path can name; it is left without them.");
            output.PolygonCount = 0;
            output.PointCount = 0;
        }

        if (!tile.IsBuilt)
        {
            _unbuilt--;
        }

        _polygonCount -= tile.PolygonCount;
        tile.Take(output);
        _polygonCount += tile.PolygonCount;
        tile.Job = null;
        job.Tile = null;
        Append(ref _changed, ref _changedCount, tile.Slot);
        AddRelink(tile);
        AddRelink(TileAt(tile.X - 1, tile.Z));
        AddRelink(TileAt(tile.X + 1, tile.Z));
        AddRelink(TileAt(tile.X, tile.Z - 1));
        AddRelink(TileAt(tile.X, tile.Z + 1));
        if (job.Input.TriangleCount == 0 && !tile.IsQueued && !tile.IsDirty)
        {
            long key = PairKey.Of(tile.X, tile.Z);
            _slots.Remove(key);
            _freeSlots.Push(tile.Slot);
        }
    }

    private void AddRelink(NavigationTile? tile)
    {
        if (tile is null || !tile.IsBuilt || tile.RelinkStamp == _relinkStamp)
        {
            return;
        }

        tile.RelinkStamp = _relinkStamp;
        Append(ref _relinked, ref _relinkCount, tile.Slot);
    }

    // The links of every polygon of the tile: across its inner edges, and across its openings onto the tiles beside it.
    private void Link(NavigationTile tile)
    {
        tile.LinkCount = 0;
        for (int p = 0; p < tile.PolygonCount; p++)
        {
            tile.FirstLinks[p] = tile.LinkCount;
            int corners = tile.CornerCounts[p];
            for (int j = 0; j < corners; j++)
            {
                int neighbour = tile.Neighbours[p * NavigationTile.MaxCorners + j];
                Vector3 a = tile.GetCorner(p, j);
                Vector3 b = tile.GetCorner(p, (j + 1) % corners);
                if (neighbour >= 0)
                {
                    AddLink(tile, MakeRef(tile.Slot, neighbour), j, a, b);
                }
                else if (neighbour <= NavigationTile.FirstOpening)
                {
                    LinkAcross(tile, p, j, NavigationTile.FirstOpening - neighbour, a, b);
                }
            }

            tile.LinkCounts[p] = tile.LinkCount - tile.FirstLinks[p];
        }
    }

    private void LinkAcross(NavigationTile tile, int polygon, int edge, int side, Vector3 a, Vector3 b)
    {
        int x = tile.X;
        int z = tile.Z;
        switch (side)
        {
            case 0:
                x--;
                break;
            case 1:
                z++;
                break;
            case 2:
                x++;
                break;
            default:
                z--;
                break;
        }

        NavigationTile? other = TileAt(x, z);
        if (other is null || other.PolygonCount == 0)
        {
            return;
        }

        int facing = NavigationTile.FirstOpening - ((side + 2) & 3);
        bool alongZ = side == 0 || side == 2;
        float aAlong = alongZ ? a.Z : a.X;
        float bAlong = alongZ ? b.Z : b.X;
        float low = MathF.Min(aAlong, bAlong);
        float high = MathF.Max(aAlong, bAlong);
        float climb = _options.StepHeight;
        for (int q = 0; q < other.PolygonCount; q++)
        {
            int corners = other.CornerCounts[q];
            for (int k = 0; k < corners; k++)
            {
                if (other.Neighbours[q * NavigationTile.MaxCorners + k] != facing)
                {
                    continue;
                }

                Vector3 c = other.GetCorner(q, k);
                Vector3 d = other.GetCorner(q, (k + 1) % corners);
                float cAlong = alongZ ? c.Z : c.X;
                float dAlong = alongZ ? d.Z : d.X;
                float from = MathF.Max(low, MathF.Min(cAlong, dAlong));
                float to = MathF.Min(high, MathF.Max(cAlong, dAlong));
                if (to - from < Touching)
                {
                    continue;
                }

                Vector3 fromHere = PointAlong(a, b, aAlong, bAlong, from);
                Vector3 toHere = PointAlong(a, b, aAlong, bAlong, to);
                Vector3 fromThere = PointAlong(c, d, cAlong, dAlong, from);
                Vector3 toThere = PointAlong(c, d, cAlong, dAlong, to);
                if (MathF.Abs(fromHere.Y - fromThere.Y) > climb || MathF.Abs(toHere.Y - toThere.Y) > climb)
                {
                    continue;
                }

                if (aAlong < bAlong)
                {
                    AddLink(tile, MakeRef(other.Slot, q), edge, fromHere, toHere);
                }
                else
                {
                    AddLink(tile, MakeRef(other.Slot, q), edge, toHere, fromHere);
                }
            }
        }
    }

    private static Vector3 PointAlong(Vector3 a, Vector3 b, float aAlong, float bAlong, float along)
    {
        float span = bAlong - aAlong;
        if (MathF.Abs(span) < 1e-6f)
        {
            return a;
        }

        return Vector3.Lerp(a, b, (along - aAlong) / span);
    }

    private static void AddLink(NavigationTile tile, int target, int edge, Vector3 left, Vector3 right)
    {
        if (tile.LinkCount == tile.Links.Length)
        {
            int size = Math.Max(tile.PolygonCount * 4, tile.Links.Length * 2);
            Array.Resize(ref tile.Links, Math.Max(size, 16));
        }

        ref NavigationLink link = ref tile.Links[tile.LinkCount];
        link.Target = target;
        link.Edge = edge;
        link.Left = left;
        link.Right = right;
        tile.LinkCount++;
    }

    // A* over the polygons, each entered at the middle of the opening it was reached through.
    private int Search(Vector3 from, Vector3 to, uint refused)
    {
        Links.Tie(this, false);
        float range = _options.SearchRange;
        int start;
        Vector3 startPoint;
        int end;
        Vector3 endPoint;
        if (!FindPolygon(from, range, out start, out startPoint) || !FindPolygon(to, range, out end, out endPoint))
        {
            return 0;
        }

        _search++;
        int search = _search;
        _heapCount = 0;
        NavigationTile startTile = _tiles[start >> PolygonBits];
        int startIndex = start & PolygonMask;
        startTile.SearchStamps[startIndex] = search;
        startTile.Costs[startIndex] = 0;
        float startHeuristic = Vector3.Distance(startPoint, endPoint) * HeuristicScale;
        startTile.Totals[startIndex] = startHeuristic;
        startTile.Parents[startIndex] = None;
        startTile.Crossings[startIndex] = None;
        startTile.Entries[startIndex] = startPoint;
        startTile.Closed[startIndex] = false;
        Push(startHeuristic, start);
        int nearest = start;
        float nearestHeuristic = startHeuristic;
        bool reached = false;
        int visits = 0;
        int maxVisits = _options.MaxSearchNodes;
        ReadOnlySpan<float> costs = Areas.Costs;
        while (_heapCount > 0)
        {
            HeapEntry entry = Pop();
            int current = entry.Polygon;
            NavigationTile tile = _tiles[current >> PolygonBits];
            int index = current & PolygonMask;
            if (tile.Closed[index] || entry.Total > tile.Totals[index])
            {
                continue;
            }

            tile.Closed[index] = true;
            if (current == end)
            {
                reached = true;
                break;
            }

            visits++;
            if (visits >= maxVisits)
            {
                break;
            }

            int parent = tile.Parents[index];
            float cost = tile.Costs[index];
            Vector3 entryPoint = tile.Entries[index];
            float metreCost = costs[tile.Kinds[index]];
            bool leaves = IsRefused(current, refused);
            int firstLink = tile.FirstLinks[index];
            int lastLink = firstLink + tile.LinkCounts[index];
            for (int l = firstLink; l < lastLink; l++)
            {
                ref NavigationLink link = ref tile.Links[l];
                int target = link.Target;
                if (target == parent)
                {
                    continue;
                }

                if (!leaves && IsRefused(target, refused))
                {
                    continue;
                }

                Vector3 middle = (link.Left + link.Right) * 0.5f;
                float newCost = cost + (Vector3.Distance(entryPoint, middle) * metreCost);
                Reach(current, target, None, middle, newCost, end, endPoint, ref nearest, ref nearestHeuristic);
            }

            int crossing;
            int across;
            for (int at = Links.FindFirst(current); Links.TryGetCrossing(at, current, out crossing, out across); at++)
            {
                if (Links.IsOpen(NavigationLinks.LinkOf(crossing)) && (leaves || !IsRefused(across, refused)))
                {
                    Vector3 crossed = Links.GetEnd(crossing);
                    float toLink = Vector3.Distance(entryPoint, Links.GetStart(crossing)) * metreCost;
                    Reach(current, across, crossing, crossed, cost + toLink + Links.GetCost(crossing), end, endPoint, ref nearest, ref nearestHeuristic);
                }
            }
        }

        if (!reached)
        {
            end = nearest;
            NavigationTile nearestTile = _tiles[end >> PolygonBits];
            endPoint = GetClosestPoint(nearestTile, end & PolygonMask, to);
        }

        int routeCount = 0;
        int step = end;
        while (step != None)
        {
            Append(ref _route, ref routeCount, step);
            NavigationTile stepTile = _tiles[step >> PolygonBits];
            step = stepTile.Parents[step & PolygonMask];
        }

        Array.Reverse(_route, 0, routeCount);
        int count = 0;
        int first = 0;
        for (int i = 1; i < routeCount; i++)
        {
            int crossing = _tiles[_route[i] >> PolygonBits].Crossings[_route[i] & PolygonMask];
            if (crossing == None)
            {
                continue;
            }

            Pull(startPoint, Links.GetStart(crossing), first, i - first, ref count);
            _crossed[count - 1] = crossing;
            startPoint = Links.GetEnd(crossing);
            first = i;
        }

        Pull(startPoint, endPoint, first, routeCount - first, ref count);
        return count;
    }

    // Enters the polygon from the current one at the point, when no cheaper way into it is known; the crossing is the link's it is
    // entered by, or none.
    private void Reach(int current, int target, int crossing, Vector3 entry, float cost, int end, Vector3 endPoint, ref int nearest, ref float nearestHeuristic)
    {
        NavigationTile tile = _tiles[target >> PolygonBits];
        int index = target & PolygonMask;
        bool fresh = tile.SearchStamps[index] != _search;
        if (!fresh && tile.Closed[index])
        {
            return;
        }

        float heuristic = 0;
        if (target == end)
        {
            cost += Vector3.Distance(entry, endPoint) * Areas.Costs[tile.Kinds[index]];
        }
        else
        {
            heuristic = Vector3.Distance(entry, endPoint) * HeuristicScale;
        }

        if (!fresh && cost >= tile.Costs[index])
        {
            return;
        }

        tile.SearchStamps[index] = _search;
        tile.Costs[index] = cost;
        tile.Totals[index] = cost + heuristic;
        tile.Parents[index] = current;
        tile.Crossings[index] = crossing;
        tile.Entries[index] = entry;
        tile.Closed[index] = false;
        Push(cost + heuristic, target);
        if (heuristic < nearestHeuristic)
        {
            nearestHeuristic = heuristic;
            nearest = target;
        }
    }

    // The shortest line through the openings of a stretch of the route (the funnel), with a point where it crosses each opening
    // between two corners, put behind the points found before.
    private void Pull(Vector3 start, Vector3 end, int first, int routeCount, ref int count)
    {
        int portals = routeCount + 1;
        if (_lefts.Length < portals)
        {
            int size = Math.Max(portals, _lefts.Length * 2);
            Array.Resize(ref _lefts, size);
            Array.Resize(ref _rights, size);
        }

        _lefts[0] = start;
        _rights[0] = start;
        for (int i = 0; i < routeCount - 1; i++)
        {
            GetPortal(_route[first + i], _route[first + i + 1], out _lefts[i + 1], out _rights[i + 1]);
        }

        _lefts[routeCount] = end;
        _rights[routeCount] = end;
        Add(ref count, start);
        Vector3 apex = start;
        Vector3 left = start;
        Vector3 right = start;
        int apexIndex = 0;
        int leftIndex = 0;
        int rightIndex = 0;
        for (int i = 1; i < portals; i++)
        {
            Vector3 nextLeft = _lefts[i];
            Vector3 nextRight = _rights[i];
            if (i == 1 && i < portals - 1 && DistanceToSegmentSquared(apex, nextLeft, nextRight) < 0.000001f)
            {
                continue;
            }

            if (TriangleArea(apex, right, nextRight) <= 0)
            {
                if (IsSameAcross(apex, right) || TriangleArea(apex, left, nextRight) > 0)
                {
                    right = nextRight;
                    rightIndex = i;
                }
                else
                {
                    AddCrossings(ref count, apexIndex, leftIndex, apex, left);
                    Add(ref count, left);
                    apex = left;
                    apexIndex = leftIndex;
                    right = apex;
                    rightIndex = apexIndex;
                    i = apexIndex;
                    continue;
                }
            }

            if (TriangleArea(apex, left, nextLeft) >= 0)
            {
                if (IsSameAcross(apex, left) || TriangleArea(apex, right, nextLeft) < 0)
                {
                    left = nextLeft;
                    leftIndex = i;
                }
                else
                {
                    AddCrossings(ref count, apexIndex, rightIndex, apex, right);
                    Add(ref count, right);
                    apex = right;
                    apexIndex = rightIndex;
                    left = apex;
                    leftIndex = apexIndex;
                    i = apexIndex;
                    continue;
                }
            }
        }

        AddCrossings(ref count, apexIndex, portals - 1, apex, end);
        Add(ref count, end);
    }

    // Where the line from a to b crosses each opening after the first index and before the last, with the opening's height there.
    private void AddCrossings(ref int count, int first, int last, Vector3 a, Vector3 b)
    {
        for (int k = first + 1; k < last; k++)
        {
            Vector3 left = _lefts[k];
            Vector3 right = _rights[k];
            float t = CrossingOf(a, b, left, right);
            Vector3 crossing = Vector3.Lerp(left, right, t);
            Add(ref count, crossing);
        }
    }

    private void Add(ref int count, Vector3 point)
    {
        if (count > 0 && DistanceSquaredAcross(_found[count - 1], point) < 0.000001f && MathF.Abs(_found[count - 1].Y - point.Y) < 0.001f)
        {
            return;
        }

        if (count == _found.Length)
        {
            Array.Resize(ref _found, _found.Length * 2);
            Array.Resize(ref _crossed, _found.Length);
        }

        _found[count] = point;
        _crossed[count] = None;
        count++;
    }

    private void GetPortal(int from, int to, out Vector3 left, out Vector3 right)
    {
        NavigationTile tile = _tiles[from >> PolygonBits];
        int index = from & PolygonMask;
        int firstLink = tile.FirstLinks[index];
        int lastLink = firstLink + tile.LinkCounts[index];
        for (int l = firstLink; l < lastLink; l++)
        {
            ref NavigationLink link = ref tile.Links[l];
            if (link.Target == to)
            {
                left = link.Left;
                right = link.Right;
                return;
            }
        }

        throw new InvalidOperationException("A path's polygons are not linked.");
    }

    private void Push(float total, int polygon)
    {
        if (_heapCount == _heap.Length)
        {
            Array.Resize(ref _heap, _heap.Length * 2);
        }

        int child = _heapCount;
        _heapCount++;
        while (child > 0)
        {
            int parent = (child - 1) >> 1;
            if (_heap[parent].Total <= total)
            {
                break;
            }

            _heap[child] = _heap[parent];
            child = parent;
        }

        _heap[child].Total = total;
        _heap[child].Polygon = polygon;
    }

    private HeapEntry Pop()
    {
        HeapEntry top = _heap[0];
        _heapCount--;
        HeapEntry last = _heap[_heapCount];
        int parent = 0;
        int count = _heapCount;
        while (true)
        {
            int child = parent * 2 + 1;
            if (child >= count)
            {
                break;
            }

            if (child + 1 < count && _heap[child + 1].Total < _heap[child].Total)
            {
                child++;
            }

            if (_heap[child].Total >= last.Total)
            {
                break;
            }

            _heap[parent] = _heap[child];
            parent = child;
        }

        if (count > 0)
        {
            _heap[parent] = last;
        }

        return top;
    }

    private static bool Contains(ReadOnlySpan<int> values, int value)
    {
        for (int i = 0; i < values.Length; i++)
        {
            if (values[i] == value)
            {
                return true;
            }
        }

        return false;
    }

    private static void Append(ref int[] values, ref int count, int value)
    {
        if (count == values.Length)
        {
            Array.Resize(ref values, values.Length * 2);
        }

        values[count] = value;
        count++;
    }

    private static Vector3 GetClosestPoint(NavigationTile tile, int polygon, Vector3 point)
    {
        if (IsInside(tile, polygon, point))
        {
            return new Vector3(point.X, GetHeight(tile, polygon, point), point.Z);
        }

        int corners = tile.CornerCounts[polygon];
        float best = float.MaxValue;
        Vector3 closest = point;
        for (int j = 0; j < corners; j++)
        {
            Vector3 a = tile.GetCorner(polygon, j);
            Vector3 b = tile.GetCorner(polygon, (j + 1) % corners);
            float t = ClosestOnSegment(point, a, b);
            Vector3 onEdge = Vector3.Lerp(a, b, t);
            float distance = DistanceSquaredAcross(onEdge, point);
            if (distance < best)
            {
                best = distance;
                closest = onEdge;
            }
        }

        return closest;
    }

    // Seen from above, by the crossings of a line from the point.
    private static bool IsInside(NavigationTile tile, int polygon, Vector3 point)
    {
        int corners = tile.CornerCounts[polygon];
        bool inside = false;
        int previous = corners - 1;
        for (int i = 0; i < corners; i++)
        {
            Vector3 a = tile.GetCorner(polygon, i);
            Vector3 b = tile.GetCorner(polygon, previous);
            if ((a.Z > point.Z) != (b.Z > point.Z))
            {
                float x = (b.X - a.X) * (point.Z - a.Z) / (b.Z - a.Z) + a.X;
                if (point.X < x)
                {
                    inside = !inside;
                }
            }

            previous = i;
        }

        return inside;
    }

    // The polygon's height at the point, over the fan of triangles from its first corner; the nearest triangle's at its edge.
    private static float GetHeight(NavigationTile tile, int polygon, Vector3 point)
    {
        int corners = tile.CornerCounts[polygon];
        Vector3 first = tile.GetCorner(polygon, 0);
        float bestOutside = float.MaxValue;
        float bestHeight = first.Y;
        for (int k = 1; k < corners - 1; k++)
        {
            Vector3 b = tile.GetCorner(polygon, k);
            Vector3 c = tile.GetCorner(polygon, k + 1);
            float v0x = c.X - first.X;
            float v0z = c.Z - first.Z;
            float v1x = b.X - first.X;
            float v1z = b.Z - first.Z;
            float v2x = point.X - first.X;
            float v2z = point.Z - first.Z;
            float denominator = v0x * v1z - v0z * v1x;
            if (MathF.Abs(denominator) < 1e-9f)
            {
                continue;
            }

            float u = (v2x * v1z - v2z * v1x) / denominator;
            float v = (v0x * v2z - v0z * v2x) / denominator;
            float height = first.Y + (c.Y - first.Y) * u + (b.Y - first.Y) * v;
            float outside = MathF.Max(0, -u) + MathF.Max(0, -v) + MathF.Max(0, u + v - 1);
            if (outside <= 1e-4f)
            {
                return height;
            }

            if (outside < bestOutside)
            {
                bestOutside = outside;
                bestHeight = height;
            }
        }

        return bestHeight;
    }

    // Twice the signed area of the triangle seen from above; the funnel's sides are told apart by its sign.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float TriangleArea(Vector3 a, Vector3 b, Vector3 c)
    {
        float abx = b.X - a.X;
        float abz = b.Z - a.Z;
        float acx = c.X - a.X;
        float acz = c.Z - a.Z;
        return acx * abz - abx * acz;
    }

    private static bool IsSameAcross(Vector3 a, Vector3 b)
    {
        return DistanceSquaredAcross(a, b) < 0.000001f;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float DistanceSquaredAcross(Vector3 a, Vector3 b)
    {
        float x = a.X - b.X;
        float z = a.Z - b.Z;
        return x * x + z * z;
    }

    // Along a to b, seen from above, 0 to 1, where it comes nearest the point.
    private static float ClosestOnSegment(Vector3 point, Vector3 a, Vector3 b)
    {
        float x = b.X - a.X;
        float z = b.Z - a.Z;
        float length = x * x + z * z;
        if (length < 1e-12f)
        {
            return 0;
        }

        float t = ((point.X - a.X) * x + (point.Z - a.Z) * z) / length;
        return Math.Clamp(t, 0, 1);
    }

    private static float DistanceToSegmentSquared(Vector3 point, Vector3 a, Vector3 b)
    {
        float t = ClosestOnSegment(point, a, b);
        Vector3 closest = Vector3.Lerp(a, b, t);
        return DistanceSquaredAcross(closest, point);
    }

    // Along the opening from left to right, 0 to 1, where the line from a to b crosses it, seen from above; for a line along the
    // opening, as between two points on the seam of two tiles, where it comes nearest to a.
    private static float CrossingOf(Vector3 a, Vector3 b, Vector3 left, Vector3 right)
    {
        float ux = b.X - a.X;
        float uz = b.Z - a.Z;
        float vx = right.X - left.X;
        float vz = right.Z - left.Z;
        float denominator = ux * vz - uz * vx;
        if (MathF.Abs(denominator) < 1e-9f)
        {
            return ClosestOnSegment(a, left, right);
        }

        float wx = left.X - a.X;
        float wz = left.Z - a.Z;
        float t = (uz * wx - ux * wz) / denominator;
        return Math.Clamp(t, 0, 1);
    }

    private struct HeapEntry
    {
        public float Total;
        public int Polygon;
    }
}
