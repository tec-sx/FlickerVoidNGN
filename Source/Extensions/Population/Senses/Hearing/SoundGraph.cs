using System;
using System.Numerics;
using Straylight.Engine.Graphics.Rendering.Lights;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Layers;

namespace Straylight.Extensions.Senses.Hearing;

/// <summary>
/// How far a sound has to go from one place to another: straight in one room, by the portals between two (a shut door longer than an
/// open one), else through the walls, whichever is shortest; and what drowns it at an ear. Rooms are the trigger areas Audio's
/// rooms are; where there are none everywhere is one room. A search from a place is kept, so many ears cost it once.
/// </summary>
public sealed class SoundGraph
{
    public const int MostPortals = 128;
    public const int MostMasks = 32;

    /// <summary>A leaf is open wide at this turn from shut, in radians, or this way slid, in metres.</summary>
    private const float LeafTurn = 0.5f;
    private const float LeafSlide = 0.3f;

    // How far before and behind a portal its rooms are looked for.
    private const float RoomStep = 0.5f;
    private const float MostFloor = 0.9f;

    // Steps and knocks sound at the ground, which must not stand in their own way.
    private const float FloorLift = 0.2f;

    private static readonly LayerMask Walls = LayerMask.Of(PhysicsLayerType.Static);

    private readonly Game _game;
    private readonly SensesSettings _settings;
    private readonly EntityMap _portals = new EntityMap(16);
    private readonly SoundPortal[] _portalRows = new SoundPortal[MostPortals];
    private readonly EntityMap _masks = new EntityMap(16);
    private readonly SoundMask[] _maskRows = new SoundMask[MostMasks];
    private LightingMood? _mood;
    private bool _dirty;
    private long _areas;
    private Vector3 _from;
    private Entity _fromRoom;
    private bool _hasSearch;

    internal SoundGraph(Game game, SensesSettings settings)
    {
        _game = game;
        _settings = settings;
    }

    public int PortalCount
    {
        get
        {
            return _portals.Count;
        }
    }

    public ReadOnlySpan<Entity> Portals
    {
        get
        {
            return _portals.Entities;
        }
    }

    /// <summary>False when there are as many as there may be, <see cref="MostPortals"/>.</summary>
    public bool AddPortal(Entity portal, in SoundPortalDescription description)
    {
        int row = _portals.GetRow(portal);
        if (row < 0)
        {
            if (_portals.Count == MostPortals)
            {
                return false;
            }

            row = _portals.Add(portal);
        }

        SoundPortal added = new SoundPortal();
        added.Description = description;
        FindLeaf(ref added);
        _portalRows[row] = added;
        _dirty = true;
        return true;
    }

    public bool RemovePortal(Entity portal)
    {
        int row;
        int moved;
        if (!_portals.Remove(portal, out row, out moved))
        {
            return false;
        }

        _portalRows[row] = _portalRows[moved];
        _hasSearch = false;
        return true;
    }

    public bool HasPortal(Entity portal)
    {
        return _portals.Has(portal);
    }

    public SoundPortalDescription GetPortal(Entity portal)
    {
        return _portalRows[_portals.GetRow(portal)].Description;
    }

    /// <summary>How open a portal with no leaf is from now on, 0 to 1.</summary>
    public void SetOpen(Entity portal, float open)
    {
        int row = _portals.GetRow(portal);
        if (row >= 0)
        {
            _portalRows[row].Description.Open = Math.Clamp(open, 0, 1);
            _portalRows[row].WasSet = true;
            _hasSearch = false;
        }
    }

    /// <summary>How open the portal is now, by its leaf when it has one; 0 for an entity that is none.</summary>
    public float GetOpen(Entity portal)
    {
        int row = _portals.GetRow(portal);
        if (row < 0)
        {
            return 0;
        }

        return GetOpen(ref _portalRows[row]);
    }

    /// <summary>The rooms on the portal's two sides, none for outside; the same one twice when it leads nowhere.</summary>
    public void GetRooms(Entity portal, out Entity before, out Entity behind)
    {
        FindRooms();
        int row = _portals.GetRow(portal);
        before = _portalRows[row].RoomA;
        behind = _portalRows[row].RoomB;
    }

    /// <summary>False when there are as many as there may be, <see cref="MostMasks"/>. <paramref name="whilePlaying"/>: only while the entity's emitter plays.</summary>
    public bool AddMask(Entity source, float loudness, float range, bool whilePlaying)
    {
        int row = _masks.GetRow(source);
        if (row < 0)
        {
            if (_masks.Count == MostMasks)
            {
                return false;
            }

            row = _masks.Add(source);
        }

        ref SoundMask mask = ref _maskRows[row];
        mask.Loudness = loudness;
        mask.Range = range;
        mask.WhilePlaying = whilePlaying;
        return true;
    }

    public bool RemoveMask(Entity source)
    {
        int row;
        int moved;
        if (!_masks.Remove(source, out row, out moved))
        {
            return false;
        }

        _maskRows[row] = _maskRows[moved];
        return true;
    }

    public bool HasMask(Entity source)
    {
        return _masks.Has(source);
    }

    internal SoundMask GetMask(Entity source)
    {
        return _maskRows[_masks.GetRow(source)];
    }

    internal bool WasSet(Entity portal)
    {
        return _portalRows[_portals.GetRow(portal)].WasSet;
    }

    /// <summary>At the pass's start: doors and people may have moved since the last search.</summary>
    internal void Begin(LightingMood? mood)
    {
        _mood = mood;
        _hasSearch = false;
    }

    /// <summary>The share of hearing that is drowned at the ear by the rain and the masks about it, from 0 to 0.9.</summary>
    public float GetFloor(Vector3 ear)
    {
        Entity room = FindRoom(ear);
        float floor = 0;
        if (_mood is not null)
        {
            floor = _mood.Rain * _settings.RainMask;
            if (!room.IsNone)
            {
                floor *= _settings.IndoorRain;
            }
        }

        ReadOnlySpan<Entity> masks = _masks.Entities;
        for (int i = 0; i < masks.Length; i++)
        {
            ref readonly SoundMask mask = ref _maskRows[i];
            if (!_game.Transforms.Has(masks[i]) || (mask.WhilePlaying && !IsPlaying(masks[i])))
            {
                continue;
            }

            Vector3 place = _game.Transforms.GetWorldPosition(masks[i]);
            float near = 1 - (Vector3.Distance(place, ear) / mask.Range);
            if (near <= 0)
            {
                continue;
            }

            float drowns = mask.Loudness * near;
            if (FindRoom(place) != room)
            {
                drowns *= 0.5f;
            }

            floor = MathF.Max(floor, drowns);
        }

        return MathF.Min(floor, MostFloor);
    }

    /// <summary>The metres a sound goes from one place to the other. Called again from the same place it costs only the last stretch.</summary>
    public float GetPath(Vector3 from, Vector3 to)
    {
        if (!_hasSearch || _from != from)
        {
            Search(from);
        }

        float straight = Vector3.Distance(from, to);
        Entity room = FindRoom(to);
        if (room == _fromRoom)
        {
            return straight * GetObstruction(from, to, straight);
        }

        float shortest = straight * _settings.ThroughWalls;
        for (int i = 0; i < _portals.Count; i++)
        {
            ref readonly SoundPortal portal = ref _portalRows[i];
            if (portal.RoomA == room || portal.RoomB == room)
            {
                shortest = MathF.Min(shortest, portal.Distance + portal.Loss + Vector3.Distance(portal.Place, to));
            }
        }

        return shortest;
    }

    private float GetObstruction(Vector3 from, Vector3 to, float distance)
    {
        if (distance < 0.1f)
        {
            return 1;
        }

        Vector3 start = from + new Vector3(0, FloorLift, 0);
        Vector3 way = to - start;
        float length = way.Length();
        if (length < 0.1f)
        {
            return 1;
        }

        Ray ray = new Ray(start, way / length);
        RayHit hit;
        if (_game.Physics.Raycast(in ray, length - 0.05f, Walls, out hit))
        {
            return _settings.Occluded;
        }

        return 1;
    }

    // Dijkstra over the portals, from the place's room outward: each portal's distance is the way to it, its own loss not in it.
    private void Search(Vector3 from)
    {
        FindRooms();
        _from = from;
        _fromRoom = FindRoom(from);
        _hasSearch = true;
        int count = _portals.Count;
        for (int i = 0; i < count; i++)
        {
            ref SoundPortal portal = ref _portalRows[i];
            portal.IsDone = false;
            portal.Distance = float.PositiveInfinity;
            portal.Loss = portal.Description.ClosedLoss * (1 - GetOpen(ref portal));
            if (portal.RoomA == _fromRoom || portal.RoomB == _fromRoom)
            {
                portal.Distance = Vector3.Distance(from, portal.Place);
            }
        }

        while (true)
        {
            int nearest = -1;
            for (int i = 0; i < count; i++)
            {
                if (!_portalRows[i].IsDone && (nearest < 0 || _portalRows[i].Distance < _portalRows[nearest].Distance))
                {
                    nearest = i;
                }
            }

            if (nearest < 0 || float.IsPositiveInfinity(_portalRows[nearest].Distance))
            {
                return;
            }

            ref SoundPortal done = ref _portalRows[nearest];
            done.IsDone = true;
            float reached = done.Distance + done.Loss;
            for (int i = 0; i < count; i++)
            {
                ref SoundPortal next = ref _portalRows[i];
                bool meets = next.RoomA == done.RoomA || next.RoomA == done.RoomB || next.RoomB == done.RoomA || next.RoomB == done.RoomB;
                if (!next.IsDone && meets)
                {
                    next.Distance = MathF.Min(next.Distance, reached + Vector3.Distance(done.Place, next.Place));
                }
            }
        }
    }

    // Found again when an area came, went or moved, or a portal came.
    private void FindRooms()
    {
        long areas = _game.Physics.Triggers.Changes;
        if (!_dirty && areas == _areas)
        {
            return;
        }

        _dirty = false;
        _areas = areas;
        ReadOnlySpan<Entity> portals = _portals.Entities;
        for (int i = 0; i < portals.Length; i++)
        {
            ref SoundPortal portal = ref _portalRows[i];
            Quaternion rotation;
            if (!_game.Transforms.TryGetWorld(portals[i], out portal.Place, out rotation))
            {
                continue;
            }

            Vector3 through = Vector3.Transform(Vector3.UnitZ, rotation) * RoomStep;
            portal.RoomA = FindRoom(portal.Place + through);
            portal.RoomB = FindRoom(portal.Place - through);
        }
    }

    private Entity FindRoom(Vector3 point)
    {
        return _game.Physics.Triggers.FindAt(point, _settings.RoomKind);
    }

    // A building's door is there only once the building was made, so a leaf not found yet is looked for again.
    private float GetOpen(ref SoundPortal portal)
    {
        if (portal.Description.Leaf.IsNone)
        {
            return portal.Description.Open;
        }

        if (portal.Leaf.IsNone || !_game.Transforms.Has(portal.Leaf))
        {
            portal.Leaf = Entity.None;
            FindLeaf(ref portal);
        }

        if (portal.Leaf.IsNone)
        {
            return 1;
        }

        Vector3 place = _game.Transforms.GetWorldPosition(portal.Leaf);
        Quaternion rotation = _game.Transforms.GetWorldRotation(portal.Leaf);
        float same = MathF.Min(MathF.Abs(Quaternion.Dot(rotation, portal.LeafRotation)), 1);
        float turned = 2 * MathF.Acos(same) / LeafTurn;
        float slid = Vector3.Distance(place, portal.LeafPlace) / LeafSlide;
        return Math.Clamp(MathF.Max(turned, slid), 0, 1);
    }

    private void FindLeaf(ref SoundPortal portal)
    {
        if (portal.Description.Leaf.IsNone)
        {
            return;
        }

        Entity leaf = _game.Names.Find(portal.Description.Leaf);
        if (!leaf.IsNone && _game.Transforms.Has(leaf))
        {
            portal.Leaf = leaf;
            portal.LeafPlace = _game.Transforms.GetWorldPosition(leaf);
            portal.LeafRotation = _game.Transforms.GetWorldRotation(leaf);
        }
    }

    // In a game that plays no sound nobody knows, and what would play is taken to.
    private bool IsPlaying(Entity source)
    {
        return _game.Audio is null || (_game.Audio.Emitters.Has(source) && _game.Audio.Emitters.IsPlaying(source));
    }
}
