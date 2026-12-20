using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Straylight.Extensions.Gameplay.Architect.Making;
using Straylight.Extensions.Gameplay.Architect.Plans;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Physics;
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
    private const ulong LeafPart = 5;
    private const ulong LeafGlassPart = 6;
    private const ulong FramePart = 7;
    private const ulong PanePart = 8;
    private const ulong PillarPart = 9;
    private const ulong CornerPillarPart = 10;

    /// <summary>The glass a window's pane and a leaf's window are drawn with.</summary>
    public const string GlassMaterial = "Engine/Rendering/Materials/Window.slmat";

    private const float LeafDensity = 600;
    private const float HingeTorque = 400;
    private const float SlideForce = 600;

    private readonly Game _game;
    private readonly FittingKind _fittings;
    private readonly Dictionary<Entity, Building> _buildings = new Dictionary<Entity, Building>();
    private readonly Dictionary<Entity, Entity> _owners = new Dictionary<Entity, Entity>();
    private readonly List<Building> _released = new List<Building>();
    private readonly WallMaker _walls = new WallMaker();
    private readonly FloorMaker _floors = new FloorMaker();
    private readonly List<Solid> _slabs = new List<Solid>();
    private readonly DoorMaker _doors = new DoorMaker();
    private readonly DoorLeaf[] _leaves = new DoorLeaf[2];
    private readonly RoomFinder _rooms = new RoomFinder();
    private readonly PillarMaker _pillars = new PillarMaker();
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

    /// <summary>The door's leaves of the opening, as made last; none for an opening without a door.</summary>
    public int GetLeaves(Entity building, int opening, List<Entity> into)
    {
        into.Clear();
        Building record = _buildings[building];
        for (int i = 0; i < record.Doors.Count; i++)
        {
            if (record.Doors[i].Opening == opening)
            {
                into.Add(record.Doors[i].Leaf);
            }
        }

        return into.Count;
    }

    /// <summary>Opens or shuts the door of the opening: its leaves turn or slide to their open place or back, at their speed.</summary>
    public void OpenDoor(Entity building, int opening, bool open)
    {
        Building record = _buildings[building];
        JointTable joints = _game.Physics.Joints;
        for (int i = 0; i < record.Doors.Count; i++)
        {
            DoorPart door = record.Doors[i];
            if (door.Opening != opening || !joints.Contains(door.Joint))
            {
                continue;
            }

            float target = 0;
            if (open)
            {
                target = door.Open;
            }

            joints.SetTarget(door.Joint, target, door.Speed);
        }
    }

    /// <summary>Opens or shuts the door a fitting stands in, as the game's own door logic does; false when the fitting is in no door.</summary>
    public bool OpenDoor(Entity fitting, bool open)
    {
        foreach (KeyValuePair<Entity, Building> pair in _buildings)
        {
            List<DoorPart> doors = pair.Value.Doors;
            for (int i = 0; i < doors.Count; i++)
            {
                if (doors[i].Fitting == fitting)
                {
                    OpenDoor(pair.Key, doors[i].Opening, open);
                    return true;
                }
            }
        }

        return false;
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
        record.Doors.Clear();
        _buildingId = _game.Names.GetId(building);
        BuildingPlan plan = record.Plan;
        int fitting = 0;
        for (int s = 0; s < plan.Storeys.Count; s++)
        {
            PlanStorey storey = plan.Storeys[s];
            ulong storeyNumber = (ulong)s;
            _floors.Make(plan, storey, false, _slabs);
            if (_slabs.Count == 0)
            {
                problems.Add("its walls close no area, so storey " + s + " has no floor.");
            }

            for (int f = 0; f < _slabs.Count; f++)
            {
                PlaceSolid(building, record, PartId(FloorPart, storeyNumber, (ulong)f), PartName("floor", s, SlabNumber(f)), _slabs[f]);
            }

            if (storey.Ceiling)
            {
                _floors.Make(plan, storey, true, _slabs);
                for (int c = 0; c < _slabs.Count; c++)
                {
                    PlaceSolid(building, record, PartId(CeilingPart, storeyNumber, (ulong)c), PartName("ceiling", s, SlabNumber(c)), _slabs[c]);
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
                ReadOnlySpan<OpeningShape> cut = CutOpenings(building, record, storey, s, wall, first, problems);
                Solid? made = _walls.Make(plan, storey, wall, cut, problems);
                if (made is not null)
                {
                    string number = wall.Id.ToString(CultureInfo.InvariantCulture);
                    PlaceSolid(building, record, PartId(WallPart, storeyNumber, (ulong)wall.Id), PartName("wall", s, number), made);
                }
            }

            fitting += storey.Openings.Count;
            PlacePillars(building, record, storey, s);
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

    // The openings of the wall as cut, each fitting placed in its own with the door, frame and glass of the opening; fittings are
    // numbered across the building from first.
    private ReadOnlySpan<OpeningShape> CutOpenings(Entity building, Building record, PlanStorey storey, int storeyIndex, PlanWall wall, int first, List<string> problems)
    {
        _cut.Clear();
        float wallHeight = BuildingPlan.GetHeight(storey, wall);
        float thickness = record.Plan.GetThickness(wall);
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

            if (fits is null)
            {
                fitting = Entity.None;
            }

            // An opening placed before openings had a look of their own takes its fitting's.
            PlanOpening look = opening;
            if (!opening.HasLook && fits is not null)
            {
                look = fits.Opening;
            }

            OpeningShape shape = WallMaker.Resolve(opening, opening.Width, opening.Height, opening.Corners, wallHeight);
            _cut.Add(shape);
            Transform place;
            if (!PlanGeometry.TryGetOpeningPlace(storey, wall, in shape, out place))
            {
                continue;
            }

            if (fits is not null)
            {
                PlaceFitting(building, fitting, fits, in place, in shape, look.Door is null);
            }

            MakeLook(building, record, storeyIndex, opening.Id, look, in shape, thickness, fitting, in place, problems);
        }

        if (_cutArray.Length < _cut.Count)
        {
            _cutArray = new OpeningShape[_cut.Count * 2];
        }

        _cut.CopyTo(_cutArray);
        return new ReadOnlySpan<OpeningShape>(_cutArray, 0, _cut.Count);
    }

    // A fitting stands under the building at its opening's place, stretched to the hole when it may be and has no door.
    private void PlaceFitting(Entity building, Entity fitting, FittingDescription fits, in Transform place, in OpeningShape shape, bool stretch)
    {
        TransformManager transforms = _game.Transforms;
        if (!transforms.Has(fitting))
        {
            return;
        }

        Transform local = place;
        if (fits.Resize && stretch)
        {
            float height = shape.Top - shape.Bottom;
            local.Scale = new Vector3(shape.Width / fits.Opening.Width, height / fits.Opening.Height, 1);
        }

        if (transforms.GetParent(fitting) != building)
        {
            transforms.SetParent(fitting, building);
        }

        transforms.SetLocal(fitting, in local);
    }

    // The frame round the opening, a window's pane, and a door's leaves with their hinges or slides and the glass in their windows, all
    // under the opening's fitting when it has one, so they pick and show as the fitting's, else under the building.
    private void MakeLook(Entity building, Building record, int storeyIndex, int openingId, PlanOpening look, in OpeningShape shape, float thickness, Entity fitting,
        in Transform place, List<string> problems)
    {
        ulong storey = (ulong)storeyIndex;
        ulong number = (ulong)openingId;
        string what = openingId.ToString(CultureInfo.InvariantCulture);
        string material = record.Plan.Material;
        Entity parent = building;
        Transform framePlace = place;
        if (!fitting.IsNone)
        {
            parent = fitting;
            Transform stood = _game.Transforms.GetLocal(fitting);
            framePlace = Transform.Identity;
            framePlace.Scale = Vector3.One / stood.Scale;
        }

        Solid? frame = _doors.MakeFrame(in shape, look.Frame, thickness);
        if (frame is not null)
        {
            EntityId id = PartId(FramePart, storey, number);
            PlacePart(building, record, parent, id, PartName("frame", storeyIndex, what), frame, in framePlace, material, SolidBodyType.None, 0);
        }

        if (look.Window && look.Glass && look.Door is null)
        {
            Solid? pane = _doors.MakePane(in shape);
            if (pane is not null)
            {
                EntityId id = PartId(PanePart, storey, number);
                PlacePart(building, record, parent, id, PartName("glass", storeyIndex, what), pane, in framePlace, GlassMaterial, SolidBodyType.None, 0);
            }
        }

        PlanDoor? door = look.Door;
        if (door is null)
        {
            return;
        }

        Span<DoorLeaf> leaves = new Span<DoorLeaf>(_leaves);
        int count = DoorMaker.GetLeaves(in shape, thickness, door, leaves);

        for (int i = 0; i < count; i++)
        {
            DoorLeaf leaf = leaves[i];
            Solid? made = _doors.MakeLeaf(in shape, door, in leaf);
            if (made is null)
            {
                problems.Add("its opening " + openingId + "'s door leaf is too small to make.");
                continue;
            }

            Transform local = Transform.Identity;
            local.Position = leaf.Pivot;
            if (parent == building)
            {
                local.Position = place.Position + Vector3.Transform(leaf.Pivot, place.Rotation);
                local.Rotation = place.Rotation;
            }

            ulong leafNumber = (number * 4) + (ulong)i;
            string leafName = what + ".leaf";
            if (i > 0)
            {
                leafName = leafName + "." + i.ToString(CultureInfo.InvariantCulture);
            }

            float volume = (leaf.High - leaf.Low) * (leaf.Top - leaf.Bottom) * (leaf.Far - leaf.Near);
            EntityId leafId = PartId(LeafPart, storey, leafNumber);
            Entity part = PlacePart(building, record, parent, leafId, PartName("door", storeyIndex, leafName), made, in local, material, SolidBodyType.Dynamic,
                volume * LeafDensity);
            JointHandle joint = AddJoint(part, in leaf);
            DoorPart kept = new DoorPart();
            kept.Opening = openingId;
            kept.Fitting = fitting;
            kept.Leaf = part;
            kept.Joint = joint;
            kept.Open = leaf.Open;
            kept.Speed = PlanDoor.Speed;
            if (leaf.Slides)
            {
                kept.Speed = PlanDoor.SlideSpeed;
            }

            record.Doors.Add(kept);
            Solid? glass = _doors.MakeLeafGlass(door, in leaf);
            if (glass is not null)
            {
                EntityId glassId = PartId(LeafGlassPart, storey, leafNumber);
                PlacePart(building, record, part, glassId, PartName("door", storeyIndex, leafName + ".glass"), glass, Transform.Identity, GlassMaterial,
                    SolidBodyType.None, 0);
            }
        }
    }

    private JointHandle AddJoint(Entity leaf, in DoorLeaf made)
    {
        JointTable joints = _game.Physics.Joints;
        if (made.Slides)
        {
            SliderDescription slider = new SliderDescription();
            slider.Axis = made.Axis;
            slider.Min = 0;
            slider.Max = made.Open;
            slider.MaxForce = SlideForce;
            return joints.AddSlider(leaf, Entity.None, slider);
        }

        HingeDescription hinge = new HingeDescription();
        hinge.Point = Vector3.Zero;
        hinge.Axis = made.Axis;
        hinge.Min = 0;
        hinge.Max = made.Open;
        hinge.MaxTorque = HingeTorque;
        return joints.AddHinge(leaf, Entity.None, hinge);
    }

    // A part of the opening with a solid of its own, under the parent at the place: made anew in its kept entity, so a body and its
    // joint start again from the place.
    private Entity PlacePart(Entity building, Building record, Entity parent, EntityId id, string name, Solid solid, in Transform place, string material,
        SolidBodyType body, float mass)
    {
        SolidTable solids = _game.Solids;
        TransformManager transforms = _game.Transforms;
        Entity part = FindPart(record, id);
        if (part.IsNone)
        {
            part = MakePart(parent, record, building, id, name, in place);
        }
        else
        {
            solids.Remove(part);
            if (transforms.GetParent(part) != parent)
            {
                transforms.SetParent(part, parent);
            }

            transforms.SetLocal(part, in place);
        }

        SolidDescription description = SolidDescription.Of(solid);
        description.Material = material;
        description.Body = body;
        description.Mass = mass;
        description.IsObstacle = false;
        solids.Add(part, in description);
        _kept.Add(part);
        return part;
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

    // The storey's pillars, and a square one at each outside corner when it has corner pillars.
    private void PlacePillars(Entity building, Building record, PlanStorey storey, int storeyIndex)
    {
        ulong storeyNumber = (ulong)storeyIndex;
        for (int i = 0; i < storey.Pillars.Count; i++)
        {
            PlanPillar pillar = storey.Pillars[i];
            Vector2 at = new Vector2(pillar.X, pillar.Z);
            Solid? made = _pillars.Make(storey, at, pillar.Size, pillar.Round);
            if (made is not null)
            {
                string number = pillar.Id.ToString(CultureInfo.InvariantCulture);
                PlaceSolid(building, record, PartId(PillarPart, storeyNumber, (ulong)pillar.Id), PartName("pillar", storeyIndex, number), made);
            }
        }

        if (!storey.CornerPillars)
        {
            return;
        }

        for (int i = 0; i < storey.Corners.Count; i++)
        {
            PlanCorner corner = storey.Corners[i];
            if (!PillarMaker.IsOutsideCorner(storey, corner))
            {
                continue;
            }

            Vector2 at = PlanGeometry.PointOf(corner);
            Solid? made = _pillars.Make(storey, at, storey.CornerPillarSize, false);
            if (made is not null)
            {
                string number = corner.Id.ToString(CultureInfo.InvariantCulture);
                PlaceSolid(building, record, PartId(CornerPillarPart, storeyNumber, (ulong)corner.Id), PartName("corner", storeyIndex, number), made);
            }
        }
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
        return MakePart(building, record, building, id, name, in place);
    }

    private Entity MakePart(Entity parent, Building record, Entity building, EntityId id, string name, in Transform place)
    {
        Entity part = _game.Entities.Create();
        _game.Transforms.Add(part, in place, parent);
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

    // The first area's slab is the plain floor or ceiling, the others numbered on from 1.
    private static string SlabNumber(int area)
    {
        if (area == 0)
        {
            return string.Empty;
        }

        return area.ToString(CultureInfo.InvariantCulture);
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
        public readonly List<DoorPart> Doors = new List<DoorPart>();
    }

    /// <summary>A door's leaf as made: its opening, the fitting it is under (or none), its joint and how far it opens, at what speed.</summary>
    private struct DoorPart
    {
        public int Opening;
        public Entity Fitting;
        public Entity Leaf;
        public JointHandle Joint;
        public float Open;
        public float Speed;
    }
}
