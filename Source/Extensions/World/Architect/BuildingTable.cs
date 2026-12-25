using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Straylight.Extensions.Architect.Elevators;
using Straylight.Extensions.Architect.Making;
using Straylight.Extensions.Architect.Plans;
using Straylight.Extensions.Architect.Seeing;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics;
using Straylight.Framework.Graphics.Solids;
using Straylight.Framework.Graphics.Volumes;
using Straylight.Framework.Physics.Joints;

namespace Straylight.Extensions.Architect;

/// <summary>
/// The buildings of the loaded scenes: each entity's plan and the parts made from it. A part is an entity under its building with a
/// solid (the floor, each wall open where its openings are, a ceiling, stairs, railings) or an indoor volume (a room); its id is the building's combined
/// with the part's own, the same on every run, and its name says what it is (<c>wall.9</c>, <c>floor</c>, <c>room.Hall</c>). Parts are
/// made when the plan is read and never saved. Each fitting is kept in its opening. Changing the plan remakes the parts that come out
/// otherwise than before, in the entities they had; the others stay as they are, a door open that was, and a storey or a roof made from
/// the same as before is not looked through at all.
/// </summary>
public sealed partial class BuildingTable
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
    private const ulong LiningPart = 18;
    private const ulong FinishPart = 19;
    private const ulong PaintPart = 21;
    private const ulong SkirtingPart = 24;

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
    private readonly LiningMaker _linings = new LiningMaker();
    private readonly SlabMaker _slabMaker = new SlabMaker();
    private readonly List<Solid?> _slabs = new List<Solid?>();
    private readonly List<StoreyWork> _work = new List<StoreyWork>();
    private readonly DoorMaker _doors = new DoorMaker();
    private readonly DoorLeaf[] _leaves = new DoorLeaf[2];
    private readonly RoomFinder _rooms = new RoomFinder();
    private readonly PillarMaker _pillars = new PillarMaker();
    private readonly List<OpeningShape> _cut = new List<OpeningShape>();
    private readonly List<Entity> _dead = new List<Entity>();
    private TextureBend[]? _bends;
    private OpeningShape[] _cutArray = new OpeningShape[8];
    private EntityId _buildingId;

    public BuildingTable(Game game, FittingKind fittings)
    {
        _game = game;
        _fittings = fittings;
        _roomKind = game.Tags.Declare("Room");
        _sourceWriter = new Utf8JsonWriter(_source);
        Elevators = new ElevatorTable(game);
        Ground = new BuildingGround(game);
    }

    /// <summary>What the buildings do to the terrain under them.</summary>
    internal BuildingGround Ground { get; }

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

    /// <summary>
    /// The building a place is in and the number of the storey, or <see cref="Entity.None"/> and -1 out of doors. Who was in one is in it
    /// still while he may be, on <paramref name="lastStorey"/> a little below its floor too.
    /// </summary>
    public Entity FindInside(Vector3 place, Entity last, int lastStorey, out int storey)
    {
        Building? record;
        if (_buildings.TryGetValue(last, out record))
        {
            storey = FindStorey(record, place, lastStorey);
            if (storey >= 0)
            {
                return last;
            }
        }

        foreach (Building other in _buildings.Values)
        {
            storey = FindStorey(other, place, -1);
            if (storey >= 0)
            {
                return other.Entity;
            }
        }

        storey = -1;
        return Entity.None;
    }

    private int FindStorey(Building record, Vector3 place, int last)
    {
        Vector3 position = _game.Transforms.GetWorldPosition(record.Entity);
        Quaternion rotation = _game.Transforms.GetWorldRotation(record.Entity);
        Quaternion back = Quaternion.Conjugate(rotation);
        Vector3 local = Vector3.Transform(place - position, back);
        return record.Space.FindStorey(local, last);
    }

    internal BuildingSpace GetSpace(Entity building)
    {
        return _buildings[building].Space;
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

    /// <summary>The openings of the building whose doors were opened last, one with two leaves twice.</summary>
    internal void FindOpenDoors(Entity building, List<int> openings)
    {
        openings.Clear();
        List<DoorPart> doors = _buildings[building].Doors;
        JointTable joints = _game.Physics.Joints;
        for (int i = 0; i < doors.Count; i++)
        {
            if (joints.Contains(doors[i].Joint) && joints.GetTarget(doors[i].Joint) != 0)
            {
                openings.Add(doors[i].Opening);
            }
        }
    }

    /// <summary>The door of the opening stands open at once, as in a loaded game.</summary>
    internal void StandOpen(Entity building, int opening)
    {
        OpenDoor(building, opening, true);
        Building record = _buildings[building];
        for (int i = 0; i < record.Doors.Count; i++)
        {
            Entity leaf = record.Doors[i].Leaf;
            int at = record.Parts.IndexOf(leaf);
            if (record.Doors[i].Opening != opening || at < 0)
            {
                continue;
            }

            MadePart made = record.Made[at];
            Transform place = made.Place;
            if (made.Slides)
            {
                place.Position += Vector3.Transform(made.Axis * made.Open, place.Rotation);
            }
            else
            {
                place.Rotation *= Quaternion.CreateFromAxisAngle(made.Axis, made.Open);
            }

            _game.Transforms.SetLocal(leaf, in place);
            Vector3 position = _game.Transforms.GetWorldPosition(leaf);
            Quaternion rotation = _game.Transforms.GetWorldRotation(leaf);
            _game.Physics.SetPlace(leaf, position, rotation);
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
        Elevators.RemoveAll(building);
        RemovePortals(building);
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
                    MadePiece? piece = record.Made[at].Piece;
                    if (piece is not null)
                    {
                        piece.Source = Array.Empty<byte>();
                    }

                    record.Parts.RemoveAt(at);
                    record.Made.RemoveAt(at);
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
        Elevators.RemoveAll(record.Entity);
        Ground.Forget(record.Entity);
        RemovePortals(record.Entity);
        for (int i = 0; i < record.Parts.Count; i++)
        {
            Entity part = record.Parts[i];
            _owners.Remove(part);
            _game.Entities.Destroy(part);
            _game.Names.Remove(part);
        }

        record.Parts.Clear();
        record.Made.Clear();
        record.Storeys.Clear();
        record.Roofs.Clear();
    }

    private void Make(Entity building, Building record, List<string> problems)
    {
        for (int i = 0; i < record.Made.Count; i++)
        {
            record.Made[i].Kept = false;
        }

        record.Next = 0;
        RemovePortals(building);
        _buildingId = _game.Names.GetId(building);
        BuildingPlan plan = record.Plan;
        Prepare(building, plan, problems);
        if (plan.Storeys.Count > 0)
        {
            Ground.Change(building, plan, _work[plan.GetGround()].Outlines);
        }

        record.Space.Begin();
        int fitting = 0;
        for (int s = 0; s < plan.Storeys.Count; s++)
        {
            PlanStorey storey = plan.Storeys[s];
            StoreyWork work = _work[s];
            int number = storey.Id;
            if (work.Areas.Count == 0)
            {
                problems.Add("its walls close no area, so " + plan.GetName(s) + " has no floor.");
            }

            record.Space.AddStorey(storey, work.Outlines);
            WriteStoreySource(record, s, fitting);
            MadePiece piece = TakePiece(record.Storeys, number);
            if (!TryKeep(record, piece, problems))
            {
                _making = piece;
                MakeStorey(building, record, s, fitting, piece.Problems);
                _making = null;
                problems.AddRange(piece.Problems);
            }

            fitting += storey.Openings.Count;
            for (int r = 0; r < storey.Rooms.Count; r++)
            {
                PlaceRoom(building, record, s, storey.Rooms[r], r, work.Areas, problems);
            }
        }

        ForgetGone(record, record.Storeys);
        PlaceElevators(building, record);
        PlaceRoofs(building, record, problems);
        for (int i = 0; i < record.Portals.Count; i++)
        {
            _portals.Add(record.Portals[i].Portal);
        }

        // Parts the plan no longer makes go.
        for (int i = record.Parts.Count - 1; i >= 0; i--)
        {
            if (!record.Made[i].Kept)
            {
                Entity part = record.Parts[i];
                _owners.Remove(part);
                _game.Entities.Destroy(part);
                _game.Names.Remove(part);
                record.Parts.RemoveAt(i);
                record.Made.RemoveAt(i);
            }
        }

        if (record.ShownStorey >= 0)
        {
            ShowParts(record);
        }
    }

    // All of a storey but its rooms; its openings' fittings are numbered across the building from fitting.
    private void MakeStorey(Entity building, Building record, int s, int fitting, List<string> problems)
    {
        BuildingPlan plan = record.Plan;
        PlanStorey storey = plan.Storeys[s];
        StoreyWork work = _work[s];
        int number = storey.Id;
        _bends = FindBends(plan, storey);
        PlaceSlabs(building, record, work, work.FloorCuts, FloorPart, "floor", number, s == 0, storey.Level - plan.Floor);
        if (storey.Ceiling)
        {
            PlaceSlabs(building, record, work, work.CeilingCuts, CeilingPart, "ceiling", number, s == 0, storey.Level + storey.Height);
        }

        for (int w = 0; w < storey.Walls.Count; w++)
        {
            PlanWall wall = storey.Walls[w];
            ReadOnlySpan<OpeningShape> cut = CutOpenings(building, record, storey, number, wall, fitting, problems);
            Solid? made = _walls.Make(plan, storey, wall, cut, problems);
            if (made is null)
            {
                continue;
            }

            string what = wall.Id.ToString(CultureInfo.InvariantCulture);
            EntityId id = PartId(WallPart, (ulong)number, (ulong)wall.Id);
            string material = plan.Material;
            if (!wall.Outside)
            {
                material = plan.GetMaterial(plan.InsideMaterial);
            }

            PlaceSolid(building, record, id, "wall", number, what, made, material);
            PlaceLining(building, record, storey, wall, made, work);
        }

        PlacePillars(building, record, storey, number);
        PlaceStairs(building, record, s);
        PlaceFloorPortals(building, record, storey, work.Holes);
    }

    // The openings of the wall as cut, each fitting placed in its own with the door, frame and glass of the opening; fittings are
    // numbered across the building from first.
    private ReadOnlySpan<OpeningShape> CutOpenings(Entity building, Building record, PlanStorey storey, int storeyId, PlanWall wall, int first, List<string> problems)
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

            FittingDescription? fits = FindFits(fitting);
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

            int doors = record.Doors.Count;
            MakeLook(building, record, storeyId, opening.Id, look, in shape, thickness, fitting, in place, problems);
            Entity leaf = Entity.None;
            if (record.Doors.Count > doors)
            {
                leaf = record.Doors[doors].Leaf;
            }

            PlacePortal(building, record, storeyId, opening.Id, look, in shape, in place, leaf);
        }

        if (_cutArray.Length < _cut.Count)
        {
            _cutArray = new OpeningShape[_cut.Count * 2];
        }

        _cut.CopyTo(_cutArray);
        return new ReadOnlySpan<OpeningShape>(_cutArray, 0, _cut.Count);
    }

    // The storey's round walls, along which its walls, their paper and the edges of its floors share their texture; null for none.
    private static TextureBend[]? FindBends(BuildingPlan plan, PlanStorey storey)
    {
        List<TextureBend>? bends = null;
        for (int i = 0; i < storey.Walls.Count; i++)
        {
            PlanWall wall = storey.Walls[i];
            Vector2 start;
            Vector2 end;
            if (!wall.IsArc || !PlanGeometry.TryGetLine(storey, wall, out start, out end) || Vector2.DistanceSquared(start, end) < 1e-6f)
            {
                continue;
            }

            if (bends is null)
            {
                bends = new List<TextureBend>();
            }

            TextureBend bend = PlanGeometry.GetBend(start, end, wall.Bulge, wall.Segments, plan.GetThickness(wall));
            bends.Add(bend);
        }

        return bends?.ToArray();
    }

    private FittingDescription? FindFits(Entity fitting)
    {
        if (fitting.IsNone || !_game.Entities.IsAlive(fitting))
        {
            return null;
        }

        return _fittings.Find(fitting);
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
    private void MakeLook(Entity building, Building record, int storeyId, int openingId, PlanOpening look, in OpeningShape shape, float thickness, Entity fitting,
        in Transform place, List<string> problems)
    {
        ulong storey = (ulong)storeyId;
        ulong number = (ulong)openingId;
        string what = openingId.ToString(CultureInfo.InvariantCulture);
        string material = record.Plan.GetMaterial(record.Plan.TrimMaterial);
        Entity parent = building;
        Transform framePlace = place;
        if (!fitting.IsNone)
        {
            parent = fitting;
            Transform stood = _game.Transforms.GetLocal(fitting);
            framePlace = Transform.Identity;
            framePlace.Scale = Vector3.One / stood.Scale;
        }

        Solid? frame = _doors.MakeFrame(in shape, look.Frame, thickness, look.Window && look.Door is null);
        if (frame is not null)
        {
            EntityId id = PartId(FramePart, storey, number);
            SolidDescription description = LookOf(frame, material);
            PlacePart(building, record, parent, id, "frame", storeyId, what, in framePlace, in description);
        }

        if (look.Window && look.Glass && look.Door is null)
        {
            Solid? pane = _doors.MakePane(in shape);
            if (pane is not null)
            {
                EntityId id = PartId(PanePart, storey, number);
                SolidDescription description = LookOf(pane, GlassMaterial);
                PlacePart(building, record, parent, id, "glass", storeyId, what, in framePlace, in description);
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
            SolidDescription body = LookOf(made, material);
            body.Body = SolidBodyType.Dynamic;
            body.Mass = volume * LeafDensity;
            MadePart hung = PlaceLeaf(building, record, parent, leafId, storeyId, leafName, in place, in local, in body, in leaf);
            Entity part = hung.Entity;
            DoorPart kept = new DoorPart();
            kept.Piece = _making;
            kept.Opening = openingId;
            kept.Fitting = fitting;
            kept.Leaf = part;
            kept.Joint = hung.Joint;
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
                SolidDescription description = LookOf(glass, GlassMaterial);
                PlacePart(building, record, part, glassId, "door", storeyId, leafName + ".glass", Transform.Identity, in description);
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

    // A leaf hangs by its joint, which goes with its body: it is hung again when either comes out otherwise than before, or its opening
    // stands elsewhere.
    private MadePart PlaceLeaf(Entity building, Building record, Entity parent, EntityId id, int storey, string what, in Transform opening, in Transform place,
        in SolidDescription body, in DoorLeaf leaf)
    {
        JointTable joints = _game.Physics.Joints;
        MadePart? before = FindPart(record, id);
        if (before is not null)
        {
            bool hangs = joints.Contains(before.Joint) && before.Axis == leaf.Axis && before.Open == leaf.Open && before.Slides == leaf.Slides;
            if (!hangs || !IsSame(in before.Opening, in opening))
            {
                _game.Solids.Remove(before.Entity);
            }
        }

        MadePart part = PlacePart(building, record, parent, id, "door", storey, what, in place, in body);
        if (!joints.Contains(part.Joint))
        {
            part.Joint = AddJoint(part.Entity, in leaf);
            part.Opening = opening;
            part.Axis = leaf.Axis;
            part.Open = leaf.Open;
            part.Slides = leaf.Slides;
        }

        return part;
    }

    // A part with a solid of its own, under the parent at the place. One that comes out as it was stays as it is; another is made
    // anew in its entity, so a body starts again from the place.
    private MadePart PlacePart(Entity building, Building record, Entity parent, EntityId id, string kind, int storey, string what, in Transform place, in SolidDescription description)
    {
        SolidTable solids = _game.Solids;
        TransformManager transforms = _game.Transforms;
        MadePart? part = FindPart(record, id);
        if (part is null)
        {
            string name = PartName(kind, storey, what);
            part = MakePart(parent, record, building, id, name, in place);
            part.Storey = storey;
            part.IsCeiling = kind == "ceiling";
            solids.Add(part.Entity, in description);
            return part;
        }

        part.Kept = true;
        Entity entity = part.Entity;
        bool moved = transforms.GetParent(entity) != parent;
        if (moved)
        {
            transforms.SetParent(entity, parent);
        }

        bool alike = false;
        if (solids.Has(entity))
        {
            SolidDescription made = solids.GetDescription(entity);
            alike = made.Material == description.Material && made.Body == description.Body && made.Mass == description.Mass && IsSame(made.BodyShape, description.BodyShape)
                && made.Bends.AsSpan().SequenceEqual(description.Bends);
            if (alike && !moved && IsSame(in part.Place, in place) && made.Shape.IsSame(description.Shape))
            {
                return part;
            }
        }

        part.Place = place;
        transforms.SetLocal(entity, in place);
        if (alike && description.BodyShape is null)
        {
            solids.Set(entity, description.Shape);
            return part;
        }

        solids.Remove(entity);
        solids.Add(entity, in description);
        return part;
    }

    private void PlaceSolid(Entity building, Building record, EntityId id, string kind, int storey, string what, Solid solid, string material)
    {
        SolidDescription description = SolidDescription.Of(solid);
        description.Material = material;
        description.SharesTexture = true;
        description.Bends = _bends;
        PlacePart(building, record, building, id, kind, storey, what, Transform.Identity, in description);
    }

    // The paper on an outside wall's room side and the skirting along any wall, where the plan names a material for them.
    private void PlaceLining(Entity building, Building record, PlanStorey storey, PlanWall wall, Solid made, StoreyWork work)
    {
        Solid? paper = null;
        if (wall.Outside && record.Plan.InsideMaterial.Length > 0)
        {
            paper = _linings.MakePaper(storey, wall, made, work);
        }

        string what = wall.Id.ToString(CultureInfo.InvariantCulture);
        if (paper is not null)
        {
            EntityId id = PartId(LiningPart, (ulong)storey.Id, (ulong)wall.Id);
            SolidDescription description = LookOf(paper, record.Plan.InsideMaterial);
            description.SharesTexture = true;
            description.Bends = _bends;
            PlacePart(building, record, building, id, "lining", storey.Id, what, Transform.Identity, in description);
        }

        Solid? skirting = null;
        if (record.Plan.TrimMaterial.Length > 0)
        {
            skirting = _linings.MakeSkirting(storey, wall, made, work);
        }

        if (skirting is not null)
        {
            EntityId id = PartId(SkirtingPart, (ulong)storey.Id, (ulong)wall.Id);
            SolidDescription description = LookOf(skirting, record.Plan.TrimMaterial);
            PlacePart(building, record, building, id, "skirting", storey.Id, what, Transform.Identity, in description);
        }
    }

    private static bool IsSame(Solid? shape, Solid? other)
    {
        if (shape is null || other is null)
        {
            return shape is null && other is null;
        }

        return shape.IsSame(other);
    }

    private static bool IsSame(in Transform place, in Transform other)
    {
        return place.Position == other.Position && place.Rotation == other.Rotation && place.Scale == other.Scale;
    }

    // A solid that is only seen: nothing stands on it or walks round it.
    private static SolidDescription LookOf(Solid solid, string material)
    {
        SolidDescription description = SolidDescription.Of(solid);
        description.Material = material;
        description.Body = SolidBodyType.None;
        description.IsObstacle = false;
        return description;
    }

    // The storey's pillars, and a square one at each outside corner when it has corner pillars.
    private void PlacePillars(Entity building, Building record, PlanStorey storey, int storeyId)
    {
        ulong storeyNumber = (ulong)storeyId;
        for (int i = 0; i < storey.Pillars.Count; i++)
        {
            PlanPillar pillar = storey.Pillars[i];
            Vector2 at = new Vector2(pillar.X, pillar.Z);
            Solid? made = _pillars.Make(storey, at, pillar.Size, pillar.Round);
            if (made is not null)
            {
                string number = pillar.Id.ToString(CultureInfo.InvariantCulture);
                PlaceSolid(building, record, PartId(PillarPart, storeyNumber, (ulong)pillar.Id), "pillar", storeyId, number, made, record.Plan.GetMaterial(record.Plan.InsideMaterial));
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
                PlaceSolid(building, record, PartId(CornerPillarPart, storeyNumber, (ulong)corner.Id), "corner", storeyId, number, made, record.Plan.Material);
            }
        }
    }

    // A room is an indoor volume over the smallest loop of walls around its point, as high as the storey.
    private void PlaceRoom(Entity building, Building record, int storeyIndex, PlanRoom room, int index, List<RoomArea> areas, List<string> problems)
    {
        PlanStorey storey = record.Plan.Storeys[storeyIndex];
        int storeyId = storey.Id;
        Vector2 min;
        Vector2 max;
        if (!RoomFinder.TryFind(areas, room, out min, out max))
        {
            problems.Add("its room " + room.Name + " is closed by no walls.");
            return;
        }

        Vector2 middle = (min + max) / 2;
        Vector2 across = max - min;
        Transform place = Transform.Identity;
        place.Position = new Vector3(middle.X, storey.Level + (storey.Height / 2), middle.Y);
        EntityId id = PartId(RoomPart, (ulong)storeyId, (ulong)index);
        MadePart? part = FindPart(record, id);
        if (part is null)
        {
            string name = PartName("room", storeyId, room.Name);
            part = MakePart(building, record, building, id, name, in place);
        }
        else
        {
            part.Kept = true;
            _game.Transforms.SetLocal(part.Entity, in place);
        }

        Vector3 size = new Vector3(across.X, storey.Height, across.Y);
        IndoorDescription indoor = new IndoorDescription(size, room.Ambient, room.OutsideMuted);
        _game.Lighting.Indoors.Add(part.Entity, in indoor);
        PlaceSoundRoom(part.Entity, room, size);
        RoomPlace space = new RoomPlace();
        space.Storey = storeyIndex;
        space.Min = place.Position - (size / 2);
        space.Max = place.Position + (size / 2);
        space.OutsideMuted = room.OutsideMuted;
        record.Space.AddRoom(in space);
    }

    private MadePart MakePart(Entity parent, Building record, Entity building, EntityId id, string name, in Transform place)
    {
        Entity part = _game.Entities.Create();
        _game.Transforms.Add(part, in place, parent);
        _game.Names.Set(part, id, name);
        MadePart made = new MadePart();
        made.Entity = part;
        made.Id = id;
        made.Place = place;
        made.Kept = true;
        made.Piece = _making;
        record.Parts.Add(part);
        record.Made.Add(made);
        _owners[part] = building;
        return made;
    }

    // Parts are asked for in the order they were made, so the one after the last found is looked at first.
    private static MadePart? FindPart(Building record, EntityId id)
    {
        List<MadePart> made = record.Made;
        for (int i = 0; i < made.Count; i++)
        {
            int at = (record.Next + i) % made.Count;
            if (made[at].Id == id)
            {
                record.Next = at + 1;
                return made[at];
            }
        }

        return null;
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

    /// <summary>One building: its entity, plan, parts with what they were made with, and the fitting of each opening.</summary>
    private sealed class Building
    {
        public Entity Entity;
        public BuildingPlan Plan = new BuildingPlan();
        public readonly List<Entity> Parts = new List<Entity>();
        public readonly List<MadePart> Made = new List<MadePart>();
        public readonly List<Entity> Fittings = new List<Entity>();
        public readonly List<DoorPart> Doors = new List<DoorPart>();
        public readonly List<MadePortal> Portals = new List<MadePortal>();
        public readonly List<MadePiece> Storeys = new List<MadePiece>();
        public readonly List<MadePiece> Roofs = new List<MadePiece>();
        public readonly BuildingSpace Space = new BuildingSpace();

        /// <summary>The number among the parts the next is looked for at first.</summary>
        public int Next;

        /// <summary>The storey it is shown up to; -1 for all of it.</summary>
        public int ShownStorey = -1;
    }

    /// <summary>A part as it was made: the place it was given, which a door's leaf leaves as it opens, and a leaf's joint and its opening's place; kept while the plan still makes it.</summary>
    private sealed class MadePart
    {
        public Entity Entity;
        public EntityId Id;

        /// <summary>The storey or the roof it was made with; none for a room's and a lift's.</summary>
        public MadePiece? Piece;

        public int Storey;

        public bool IsCeiling;
        public bool IsRoof;
        public Transform Place;
        public bool Kept;
        public JointHandle Joint;
        public Transform Opening;
        public Vector3 Axis;
        public float Open;
        public bool Slides;
    }

    /// <summary>A door's leaf as made: its opening, the fitting it is under (or none), its joint and how far it opens, at what speed.</summary>
    private struct DoorPart
    {
        public MadePiece? Piece;
        public int Opening;
        public Entity Fitting;
        public Entity Leaf;
        public JointHandle Joint;
        public float Open;
        public float Speed;
    }
}
