using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Straylight.Extensions.Gameplay.Architect.Making;
using Straylight.Extensions.Gameplay.Architect.Plans;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Presentation.Graphics;
using Straylight.Framework.Presentation.Solids;

namespace Straylight.Extensions.Gameplay.Architect;

/// <summary>
/// The buildings of the loaded scenes: each entity's plan and the parts made from it. A part is an entity under its building with a
/// solid (the floor, each wall open where its openings are, a ceiling) or an indoor volume (a room); its id is the building's combined
/// with the part's own, the same on every run, and its name says what it is (<c>wall.9</c>, <c>floor</c>, <c>room.Hall</c>). Parts are
/// made when the plan is read and never saved. Each fitting is kept in its opening. Changing the plan remakes the parts, keeping the
/// entities of those still there.
/// </summary>
public sealed class BuildingTable
{
    private const ulong FloorPart = 1;
    private const ulong CeilingPart = 2;
    private const ulong WallPart = 3;
    private const ulong RoomPart = 4;

    private readonly Game _game;
    private readonly FittingKind _fittings;
    private readonly Dictionary<Entity, Building> _buildings = new Dictionary<Entity, Building>();
    private readonly Dictionary<Entity, Entity> _owners = new Dictionary<Entity, Entity>();
    private readonly List<Building> _released = new List<Building>();
    private readonly WallMaker _walls = new WallMaker();
    private readonly FloorMaker _floors = new FloorMaker();
    private readonly RoomFinder _rooms = new RoomFinder();
    private readonly List<OpeningShape> _cut = new List<OpeningShape>();
    private readonly List<Entity> _kept = new List<Entity>();
    private readonly List<Entity> _dead = new List<Entity>();
    private OpeningShape[] _cutArray = new OpeningShape[8];
    private EntityId _buildingId;

    public BuildingTable(Game game, FittingKind fittings)
    {
        _game = game;
        _fittings = fittings;
    }

    public int Count
    {
        get
        {
            return _buildings.Count;
        }
    }

    public bool Has(Entity building)
    {
        return _buildings.ContainsKey(building);
    }

    /// <summary>The building's plan, as it was last made; change it and call <see cref="Set"/> to remake the parts.</summary>
    public BuildingPlan GetPlan(Entity building)
    {
        return _buildings[building].Plan;
    }

    /// <summary>The building's parts in the order they were made: each storey's floor, ceiling, walls, then rooms.</summary>
    public IReadOnlyList<Entity> GetParts(Entity building)
    {
        return _buildings[building].Parts;
    }

    /// <summary>The building a part belongs to, or <see cref="Entity.None"/> for an entity that is no part.</summary>
    public Entity FindBuilding(Entity part)
    {
        Entity owner;
        if (_owners.TryGetValue(part, out owner))
        {
            return owner;
        }

        return Entity.None;
    }

    /// <summary>The entity of a fitting an opening of the building owns, or <see cref="Entity.None"/>.</summary>
    public Entity FindFitting(Entity building, int opening)
    {
        Building record = _buildings[building];
        int at = record.OpeningIds.IndexOf(opening);
        if (at < 0)
        {
            return Entity.None;
        }

        return record.Fittings[at];
    }

    /// <summary>
    /// Makes the building's parts from the plan, its openings' fittings given in the order of the openings, storey by storey (none for
    /// an opening without one); what could not be made is added to <paramref name="problems"/>.
    /// </summary>
    public void Add(Entity building, BuildingPlan plan, ReadOnlySpan<Entity> fittings, List<string> problems)
    {
        if (_buildings.ContainsKey(building))
        {
            throw new InvalidOperationException("The entity is a building already.");
        }

        DestroyDead();
        Building record = TakeReleased(building);
        record.Plan = plan;
        record.Fittings.Clear();
        for (int i = 0; i < fittings.Length; i++)
        {
            record.Fittings.Add(fittings[i]);
        }

        _buildings[building] = record;
        Make(building, record, problems);
    }

    /// <summary>Remakes the building's parts from its plan, changed in place or given anew; fittings are found again by their ids.</summary>
    public void Set(Entity building, BuildingPlan plan, List<string> problems)
    {
        Building record = _buildings[building];
        record.Plan = plan;
        record.Fittings.Clear();
        for (int s = 0; s < plan.Storeys.Count; s++)
        {
            List<PlanOpening> openings = plan.Storeys[s].Openings;
            for (int i = 0; i < openings.Count; i++)
            {
                Entity found = Entity.None;
                if (!openings[i].Fitting.IsNone)
                {
                    found = _game.Names.Find(openings[i].Fitting);
                }

                record.Fittings.Add(found);
            }
        }

        Make(building, record, problems);
    }

    /// <summary>
    /// Forgets the building, keeping its parts a moment for a plan read again at once (the editor's live edit); parts not taken
    /// back are destroyed at <see cref="DestroyReleased"/>.
    /// </summary>
    public void Remove(Entity building)
    {
        Building? record;
        if (!_buildings.TryGetValue(building, out record))
        {
            return;
        }

        _buildings.Remove(building);
        _released.Add(record);
    }

    /// <summary>Destroys the parts of buildings removed and not read again.</summary>
    public void DestroyReleased()
    {
        for (int i = 0; i < _released.Count; i++)
        {
            DestroyParts(_released[i]);
        }

        _released.Clear();
    }

    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        if (_buildings.Count == 0 && _released.Count == 0)
        {
            return;
        }

        for (int i = 0; i < destroyed.Length; i++)
        {
            Entity entity = destroyed[i];
            Building? record;
            if (_buildings.TryGetValue(entity, out record))
            {
                _buildings.Remove(entity);
                DestroyParts(record);
                continue;
            }

            Entity owner;
            if (_owners.TryGetValue(entity, out owner))
            {
                _owners.Remove(entity);
                if (_buildings.TryGetValue(owner, out record))
                {
                    int at = record.Parts.IndexOf(entity);
                    record.Parts.RemoveAt(at);
                    record.PartIds.RemoveAt(at);
                }
            }
        }

        for (int i = 0; i < _released.Count; i++)
        {
            Building released = _released[i];
            for (int d = 0; d < destroyed.Length; d++)
            {
                if (destroyed[d] == released.Entity)
                {
                    DestroyParts(released);
                    _released.RemoveAt(i);
                    i--;
                    break;
                }
            }
        }
    }

    // Destroys now the parts of buildings destroyed this frame, freeing their ids, as a scene unloaded and loaded again at once
    // makes the same buildings again before the frame's end.
    private void DestroyDead()
    {
        _dead.Clear();
        foreach (KeyValuePair<Entity, Building> pair in _buildings)
        {
            if (!_game.Entities.IsAlive(pair.Key))
            {
                _dead.Add(pair.Key);
            }
        }

        for (int i = 0; i < _dead.Count; i++)
        {
            Entity dead = _dead[i];
            Building record = _buildings[dead];
            _buildings.Remove(dead);
            DestroyParts(record);
        }

        for (int i = _released.Count - 1; i >= 0; i--)
        {
            Building released = _released[i];
            if (!_game.Entities.IsAlive(released.Entity))
            {
                DestroyParts(released);
                _released.RemoveAt(i);
            }
        }
    }

    private Building TakeReleased(Entity building)
    {
        for (int i = 0; i < _released.Count; i++)
        {
            if (_released[i].Entity == building)
            {
                Building found = _released[i];
                _released.RemoveAt(i);
                return found;
            }
        }

        Building made = new Building();
        made.Entity = building;
        return made;
    }

    private void DestroyParts(Building record)
    {
        for (int i = 0; i < record.Parts.Count; i++)
        {
            Entity part = record.Parts[i];
            _owners.Remove(part);
            _game.Entities.Destroy(part);
            _game.Names.Remove(part);
        }

        record.Parts.Clear();
        record.PartIds.Clear();
    }

    private void Make(Entity building, Building record, List<string> problems)
    {
        _kept.Clear();
        record.OpeningIds.Clear();
        _buildingId = _game.Names.GetId(building);
        BuildingPlan plan = record.Plan;
        int fitting = 0;
        for (int s = 0; s < plan.Storeys.Count; s++)
        {
            PlanStorey storey = plan.Storeys[s];
            ulong storeyNumber = (ulong)s;
            Solid? floor = _floors.Make(plan, storey, false);
            if (floor is null)
            {
                problems.Add("its outside walls close no loop, so storey " + s + " has no floor.");
            }
            else
            {
                PlaceSolid(building, record, PartId(FloorPart, storeyNumber, 0), PartName("floor", s, string.Empty), floor);
            }

            if (storey.Ceiling)
            {
                Solid? ceiling = _floors.Make(plan, storey, true);
                if (ceiling is not null)
                {
                    PlaceSolid(building, record, PartId(CeilingPart, storeyNumber, 0), PartName("ceiling", s, string.Empty), ceiling);
                }
            }

            int first = fitting;
            for (int i = 0; i < storey.Openings.Count; i++)
            {
                record.OpeningIds.Add(storey.Openings[i].Id);
            }

            for (int w = 0; w < storey.Walls.Count; w++)
            {
                PlanWall wall = storey.Walls[w];
                ReadOnlySpan<OpeningShape> cut = CutOpenings(building, record, storey, wall, first);
                Solid? made = _walls.Make(plan, storey, wall, cut, problems);
                if (made is not null)
                {
                    string number = wall.Id.ToString(CultureInfo.InvariantCulture);
                    PlaceSolid(building, record, PartId(WallPart, storeyNumber, (ulong)wall.Id), PartName("wall", s, number), made);
                }
            }

            fitting += storey.Openings.Count;
            for (int r = 0; r < storey.Rooms.Count; r++)
            {
                PlaceRoom(building, record, storey, storey.Rooms[r], s, r, problems);
            }
        }

        // Parts the plan no longer makes go.
        for (int i = record.Parts.Count - 1; i >= 0; i--)
        {
            Entity part = record.Parts[i];
            if (!_kept.Contains(part))
            {
                _owners.Remove(part);
                _game.Entities.Destroy(part);
                record.Parts.RemoveAt(i);
                record.PartIds.RemoveAt(i);
            }
        }
    }

    // The openings of the wall as cut, each fitting placed in its own; fittings are numbered across the building from first.
    private ReadOnlySpan<OpeningShape> CutOpenings(Entity building, Building record, PlanStorey storey, PlanWall wall, int first)
    {
        _cut.Clear();
        float wallHeight = BuildingPlan.GetHeight(storey, wall);
        for (int i = 0; i < storey.Openings.Count; i++)
        {
            PlanOpening opening = storey.Openings[i];
            if (opening.Wall != wall.Id)
            {
                continue;
            }

            Entity fitting = Entity.None;
            if (first + i < record.Fittings.Count)
            {
                fitting = record.Fittings[first + i];
            }

            FittingDescription? fits = null;
            if (!fitting.IsNone && _game.Entities.IsAlive(fitting))
            {
                fits = _fittings.Find(fitting);
            }

            float width = opening.Width;
            float height = opening.Height;
            OpeningCorner[] corners = opening.Corners;
            if (fits is not null && !fits.Resize)
            {
                width = fits.Width;
                height = fits.Height;
            }

            if (fits is not null)
            {
                corners = fits.Corners;
            }

            OpeningShape shape = WallMaker.Resolve(opening, width, height, corners, wallHeight);
            _cut.Add(shape);
            if (fits is not null)
            {
                PlaceFitting(building, storey, wall, fitting, fits, in shape, height);
            }
        }

        if (_cutArray.Length < _cut.Count)
        {
            _cutArray = new OpeningShape[_cut.Count * 2];
        }

        _cut.CopyTo(_cutArray);
        return new ReadOnlySpan<OpeningShape>(_cutArray, 0, _cut.Count);
    }

    // A fitting stands under the building at its opening's middle and foot, its X along the wall, stretched to a resized hole.
    private void PlaceFitting(Entity building, PlanStorey storey, PlanWall wall, Entity fitting, FittingDescription fits, in OpeningShape shape, float height)
    {
        Vector2 start;
        Vector2 end;
        if (!PlanGeometry.TryGetLine(storey, wall, out start, out end) || Vector2.DistanceSquared(start, end) < 1e-8f)
        {
            return;
        }

        Vector2 way = Vector2.Normalize(end - start);
        Vector2 middle = start + (way * shape.Along);
        float turn = MathF.Atan2(-way.Y, way.X);
        Transform place = Transform.Identity;
        place.Position = new Vector3(middle.X, storey.Level + shape.Bottom, middle.Y);
        place.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn);
        if (fits.Resize)
        {
            place.Scale = new Vector3(shape.Width / fits.Width, height / fits.Height, 1);
        }

        TransformManager transforms = _game.Transforms;
        if (!transforms.Has(fitting))
        {
            return;
        }

        if (transforms.GetParent(fitting) != building)
        {
            transforms.SetParent(fitting, building);
        }

        transforms.SetLocal(fitting, in place);
    }

    private void PlaceSolid(Entity building, Building record, EntityId id, string name, Solid solid)
    {
        Entity part = FindPart(record, id);
        SolidTable solids = _game.Solids;
        if (!part.IsNone && solids.Has(part))
        {
            solids.Set(part, solid);
            _kept.Add(part);
            return;
        }

        part = MakePart(building, record, id, name, Transform.Identity);
        SolidDescription description = SolidDescription.Of(solid);
        description.Material = record.Plan.Material;
        solids.Add(part, in description);
        _kept.Add(part);
    }

    // A room is an indoor volume over the smallest loop of walls around its point, as high as the storey.
    private void PlaceRoom(Entity building, Building record, PlanStorey storey, PlanRoom room, int storeyIndex, int index, List<string> problems)
    {
        Vector2 min;
        Vector2 max;
        if (!_rooms.TryFind(storey, room, out min, out max))
        {
            problems.Add("its room " + room.Name + " is closed by no walls.");
            return;
        }

        Vector2 middle = (min + max) / 2;
        Vector2 across = max - min;
        Transform place = Transform.Identity;
        place.Position = new Vector3(middle.X, storey.Level + (storey.Height / 2), middle.Y);
        EntityId id = PartId(RoomPart, (ulong)storeyIndex, (ulong)index);
        Entity part = FindPart(record, id);
        if (part.IsNone)
        {
            part = MakePart(building, record, id, PartName("room", storeyIndex, room.Name), place);
        }
        else
        {
            _game.Transforms.SetLocal(part, in place);
        }

        _kept.Add(part);
        RenderManager? graphics = _game.Graphics;
        if (graphics is null)
        {
            return;
        }

        if (graphics.Volumes.Has(part))
        {
            graphics.Volumes.Remove(part);
        }

        Vector3 size = new Vector3(across.X, storey.Height, across.Y);
        IndoorDescription indoor = new IndoorDescription(size, room.Ambient, room.OutsideMuted);
        graphics.Volumes.AddIndoor(part, in indoor);
    }

    private Entity MakePart(Entity building, Building record, EntityId id, string name, in Transform place)
    {
        Entity part = _game.Entities.Create();
        _game.Transforms.Add(part, in place, building);
        _game.Names.Set(part, id, name);
        record.Parts.Add(part);
        record.PartIds.Add(id);
        _owners[part] = building;
        return part;
    }

    private static Entity FindPart(Building record, EntityId id)
    {
        int at = record.PartIds.IndexOf(id);
        if (at < 0)
        {
            return Entity.None;
        }

        return record.Parts[at];
    }

    private EntityId PartId(ulong kind, ulong storey, ulong number)
    {
        ulong local = (kind << 48) | (storey << 32) | (number & 0xFFFFFFFF);
        EntityId part = new EntityId(local);
        return _buildingId.Combine(part);
    }

    private static string PartName(string kind, int storey, string what)
    {
        string name = kind;
        if (storey > 0)
        {
            string level = storey.ToString(CultureInfo.InvariantCulture);
            name = kind + "." + level;
        }

        if (what.Length > 0)
        {
            name = name + "." + what;
        }

        return name;
    }

    /// <summary>One building: its entity, plan, parts with their ids, and the fitting of each opening.</summary>
    private sealed class Building
    {
        public Entity Entity;
        public BuildingPlan Plan = new BuildingPlan();
        public readonly List<Entity> Parts = new List<Entity>();
        public readonly List<EntityId> PartIds = new List<EntityId>();
        public readonly List<Entity> Fittings = new List<Entity>();
        public readonly List<int> OpeningIds = new List<int>();
    }
}
