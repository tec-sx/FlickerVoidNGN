using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Vehicles.Boats;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Extensions.Vehicles.Lamps;
using Straylight.Extensions.Vehicles.Making;
using Straylight.Extensions.Vehicles.Marks;
using Straylight.Extensions.Vehicles.Seats;
using Straylight.Extensions.Vehicles.Sounds;
using Straylight.Extensions.Vehicles.Towing;
using Straylight.Extensions.Vehicles.Wading;
using Straylight.Extensions.Vehicles.Wear;
using Straylight.Framework;
using Straylight.Framework.Animation.Timelines;
using Straylight.Framework.Entities;
using Straylight.Framework.Events;
using Straylight.Framework.Graphics;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Layers;
using Straylight.Framework.Physics.Wheels;

namespace Straylight.Extensions.Vehicles;

/// <summary>
/// The vehicles of the loaded scenes. Each is one dynamic body of its file's hull standing on wheels, with a child entity for every
/// part and every wheel that only draws; their ids are the vehicle's combined with their own, the same on every run. What they are
/// drawn with is shared by all vehicles of a file.
/// </summary>
public sealed class VehicleTable
{
    /// <summary>In metres a second: what nobody drives is parked under it.</summary>
    internal const float ParkedSpeed = 0.2f;

    /// <summary>Who sits where.</summary>
    public readonly VehicleSeats Seats;

    /// <summary>What knocks have done to them.</summary>
    public readonly VehicleWear Wear;

    public readonly VehicleLamps Lamps;

    /// <summary>Which tows which.</summary>
    public readonly VehicleTowing Towing;

    internal readonly VehicleVoices Voices;
    internal readonly WheelMarks Marks;
    internal readonly BoatDriver Boats;
    internal readonly VehicleWading Wading;

    /// <summary>In metres: one that falls so far under where it was parked is put back there.</summary>
    internal const float FallDepth = 200;

    // A door is open or shut in this many seconds.
    private const float DoorSeconds = 0.35f;

    private readonly Game _game;
    private readonly VehicleLibrary _library;
    private readonly PartMaker _maker = new PartMaker();
    private readonly EntityMap _map = new EntityMap(32);
    private readonly Dictionary<Entity, Entity> _owners = new Dictionary<Entity, Entity>();
    private readonly Dictionary<VehicleFile, VehicleModel> _models = new Dictionary<VehicleFile, VehicleModel>();
    private readonly List<Entity> _changed = new List<Entity>();
    private readonly List<Vehicle> _running = new List<Vehicle>();
    private readonly List<Vehicle> _afloat = new List<Vehicle>();
    private readonly List<Vehicle> _opening = new List<Vehicle>();
    private readonly List<VehicleEvent> _told = new List<VehicleEvent>();
    private readonly EventList<VehicleEvent> _events;
    private Vehicle[] _vehicles;
    private Material[] _painted = new Material[16];
    private int _made;
    private int _version;

    internal VehicleTable(Game game, VehicleLibrary library)
    {
        _game = game;
        _library = library;
        _vehicles = new Vehicle[_map.Capacity];
        _events = game.Events.Declare<VehicleEvent>(this);
        Seats = new VehicleSeats(game, this);
        Wear = new VehicleWear(game, this);
        Lamps = new VehicleLamps(game, this);
        Towing = new VehicleTowing(game, this);
        Voices = new VehicleVoices(game, this, _events);
        Marks = new WheelMarks(game);
        Boats = new BoatDriver(game, this, library);
        Wading = new VehicleWading(game, this);
    }

    public int Count
    {
        get
        {
            return _map.Count;
        }
    }

    public ReadOnlySpan<Entity> Entities
    {
        get
        {
            return _map.Entities;
        }
    }

    /// <summary>Those whose engine runs.</summary>
    internal List<Vehicle> Running
    {
        get
        {
            return _running;
        }
    }

    /// <summary>The boats.</summary>
    internal List<Vehicle> Afloat
    {
        get
        {
            return _afloat;
        }
    }

    public bool Has(Entity vehicle)
    {
        return _map.Has(vehicle);
    }

    public VehicleFile GetFile(Entity vehicle)
    {
        return Get(vehicle).File;
    }

    /// <summary>Makes a vehicle of the file on an entity with a place and no body, parked where it stands.</summary>
    public void Add(Entity entity, VehicleFile file)
    {
        if (_map.Has(entity))
        {
            throw new InvalidOperationException("The entity is a vehicle already.");
        }

        if (!_game.Transforms.Has(entity) || _game.Physics.HasBody(entity))
        {
            throw new ArgumentException("A vehicle's entity has a transform and no body of its own.", nameof(entity));
        }

        DestroyDead();
        Vehicle vehicle = new Vehicle();
        vehicle.Entity = entity;
        vehicle.Model = TakeModel(file);
        vehicle.ParkedPosition = _game.Transforms.GetWorldPosition(entity);
        vehicle.ParkedRotation = _game.Transforms.GetWorldRotation(entity);
        vehicle.MadePosition = vehicle.ParkedPosition;
        int row = _map.Add(entity);
        if (row == _vehicles.Length)
        {
            Array.Resize(ref _vehicles, _map.Capacity);
        }

        _vehicles[row] = vehicle;
        Make(vehicle);
    }

    /// <summary>Makes the vehicle again from another file, or from its own as it was changed, where it stands and as fast as it goes.</summary>
    public void Set(Entity entity, VehicleFile file)
    {
        Vehicle vehicle = Get(entity);
        Seats.Empty(vehicle, file);
        Entity[] occupants = vehicle.Occupants;
        VehicleControls controls = vehicle.Controls;
        bool[] open = vehicle.Open;
        Entity[] parts = vehicle.Parts;
        Entity trailer = vehicle.Trailer;
        Entity tractor = vehicle.Tractor;
        _running.Remove(vehicle);
        PhysicsManager physics = _game.Physics;
        Vector3 velocity = physics.GetVelocity(entity);
        Vector3 turning = physics.GetAngularVelocity(entity);
        VehicleModel before = vehicle.Model;
        Unmake(vehicle);
        vehicle.Model = TakeModel(file);
        LeaveModel(before);
        Make(vehicle);
        Seats.SitAgain(vehicle, before.File, occupants);
        if (vehicle.IsDriven)
        {
            vehicle.Controls = controls;
        }

        for (int i = 0; i < parts.Length; i++)
        {
            string id = before.File.Parts[i].Id;
            int part = file.FindPart(id);
            if (part >= 0 && parts[i].IsNone)
            {
                Entity lost = vehicle.Parts[part];
                TakeOff(vehicle, part);
                DestroyPart(lost);
            }
            else if (open[i])
            {
                OpenDoor(entity, id, true);
            }
        }

        StartOrStop(vehicle);
        if (velocity != Vector3.Zero || turning != Vector3.Zero)
        {
            physics.SetVelocity(entity, velocity);
            physics.SetAngularVelocity(entity, turning);
        }

        if (!trailer.IsNone)
        {
            Towing.HitchStraight(trailer, entity);
        }
        else if (!tractor.IsNone)
        {
            Towing.HitchStraight(entity, tractor);
        }
    }

    /// <summary>Takes the vehicle away, its parts, wheels and body with it; the entity stays. One that is no vehicle is skipped.</summary>
    public void Remove(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return;
        }

        Vehicle vehicle = _vehicles[row];
        Seats.Empty(vehicle, null);
        _opening.Remove(vehicle);
        _running.Remove(vehicle);
        Unmake(vehicle);
        LeaveModel(vehicle.Model);
        int gap;
        int moved;
        _map.Remove(entity, out gap, out moved);
        _vehicles[gap] = _vehicles[moved];
        _vehicles[moved] = null!;
    }

    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            Remove(destroyed[i]);
            Seats.Forget(destroyed[i]);
            ForgetPart(destroyed[i]);
        }
    }

    /// <summary>
    /// What its driver asks, until asked again or the driving seat empties; kept to nothing while nobody sits there. A player, a
    /// state tree and a script drive by the same call.
    /// </summary>
    public void SetControls(Entity vehicle, in VehicleControls controls)
    {
        Vehicle row = Get(vehicle);
        if (row.IsDriven)
        {
            row.Controls = controls;
        }
    }

    /// <summary>Metres a second along its nose, less than 0 backwards.</summary>
    public float GetSpeed(Entity vehicle)
    {
        if (Get(vehicle).File.Boat is null)
        {
            return _game.Physics.Wheels.GetSpeed(vehicle);
        }

        Quaternion rotation = _game.Transforms.GetWorldRotation(vehicle);
        Vector3 nose = Vector3.Transform(Vector3.UnitZ, rotation);
        Vector3 velocity = _game.Physics.GetVelocity(vehicle);
        return Vector3.Dot(velocity, nose);
    }

    /// <summary>Whether someone sits in the seat that drives.</summary>
    public bool IsDriven(Entity vehicle)
    {
        return Get(vehicle).IsDriven;
    }

    /// <summary>Whether it stands with nobody driving.</summary>
    public bool IsParked(Entity vehicle)
    {
        return !Get(vehicle).Runs && MathF.Abs(GetSpeed(vehicle)) < ParkedSpeed;
    }

    /// <summary>Whether it lies on its side or its roof, where nobody can drive it.</summary>
    public bool IsOverturned(Entity vehicle)
    {
        return Get(vehicle).IsOverturned;
    }

    /// <summary>Whether it stands deeper in water than it wades, so its engine is out until it stands in less.</summary>
    public bool IsFlooded(Entity vehicle)
    {
        return Get(vehicle).IsFlooded;
    }

    /// <summary>
    /// Puts it somewhere at rest, on its brakes, whoever sits in it still seated and its trailer straight behind it; a trailer is let
    /// go by what tows it.
    /// </summary>
    public void Park(Entity vehicle, Vector3 position, Quaternion rotation)
    {
        Vehicle row = Get(vehicle);
        Entity trailer = row.Trailer;
        Towing.Part(row);
        PhysicsManager physics = _game.Physics;
        physics.SetPlace(vehicle, position, rotation);
        physics.SetVelocity(vehicle, Vector3.Zero);
        physics.SetAngularVelocity(vehicle, Vector3.Zero);
        if (row.File.Boat is null)
        {
            physics.Wheels.SetInput(vehicle, 0, row.Steer, 1, 1);
        }

        physics.Wake(vehicle);
        row.ParkedPosition = position;
        row.ParkedRotation = rotation;
        row.IsUsed = true;
        if (!trailer.IsNone)
        {
            Towing.HitchStraight(trailer, vehicle);
        }
    }

    /// <summary>Puts it back where it last stood with nobody driving.</summary>
    public void ParkAgain(Entity vehicle)
    {
        Vehicle row = Get(vehicle);
        Park(vehicle, row.ParkedPosition, row.ParkedRotation);
    }

    /// <summary>Parks it where the entity stands, turned as that is.</summary>
    internal void ParkAt(Entity vehicle, Entity place)
    {
        Vector3 position;
        Quaternion rotation;
        if (_game.Transforms.TryGetWorld(place, out position, out rotation))
        {
            Park(vehicle, position, rotation);
        }
    }

    /// <summary>A point of the vehicle's space in the world.</summary>
    internal Vector3 ToWorld(Entity vehicle, Vector3 point)
    {
        return Vector3.Transform(point, _game.Transforms.GetWorld(vehicle));
    }

    /// <summary>Stands it on its wheels where it lies, its nose the way it points now.</summary>
    public void Right(Entity vehicle)
    {
        Vehicle row = Get(vehicle);
        Matrix4x4 world = _game.Transforms.GetWorld(vehicle);
        Bounds lying = row.Model.Hull.Transform(in world);
        Vector3 nose = Vector3.TransformNormal(Vector3.UnitZ, world);
        Vector3 up = Vector3.UnitY;
        Vector3 position = lying.Center;
        position.Y = lying.Min.Y;
        Vector3 above = lying.Center + new Vector3(0, lying.Extents.Y, 0);
        Ray down = new Ray(above, -Vector3.UnitY);
        RayHit ground;
        LayerMask still = LayerMask.Of(PhysicsLayerType.Static);
        if (_game.Physics.Raycast(in down, 2 * lying.Extents.Y + 1, still, out ground))
        {
            position = ground.Point;
            up = ground.Normal;
        }

        Vector3 left = Vector3.Cross(up, nose);
        if (left.LengthSquared() < 1e-4f)
        {
            left = Vector3.Cross(up, Vector3.UnitZ);
        }

        left = Vector3.Normalize(left);
        Vector3 ahead = Vector3.Cross(left, up);
        Matrix4x4 standing = new Matrix4x4(left.X, left.Y, left.Z, 0, up.X, up.Y, up.Z, 0, ahead.X, ahead.Y, ahead.Z, 0, 0, 0, 0, 1);
        Quaternion rotation = Quaternion.CreateFromRotationMatrix(standing);
        Park(vehicle, position, rotation);
    }

    public bool IsLocked(Entity vehicle)
    {
        return Get(vehicle).IsLocked;
    }

    /// <summary>A locked vehicle seats nobody from outside.</summary>
    public void SetLocked(Entity vehicle, bool locked)
    {
        Vehicle row = Get(vehicle);
        row.IsLocked = locked;
        row.IsUsed = true;
    }

    /// <summary>The vehicle a part or a wheel belongs to, the vehicle itself for its own entity, or <see cref="Entity.None"/>.</summary>
    public Entity FindVehicle(Entity part)
    {
        if (_map.Has(part))
        {
            return part;
        }

        Entity owner;
        if (_owners.TryGetValue(part, out owner))
        {
            return owner;
        }

        return Entity.None;
    }

    /// <summary>The entity of the part with the id, or of a wheel (<c>wheel.1L</c>, the front left one; <c>wheel.1</c> on an axle of one), or <see cref="Entity.None"/>.</summary>
    public Entity FindPart(Entity vehicle, string id)
    {
        Vehicle found = Get(vehicle);
        int part = found.File.FindPart(id);
        if (part >= 0)
        {
            return found.Parts[part];
        }

        int wheel = Array.IndexOf(found.Model.WheelNames, id);
        if (wheel >= 0)
        {
            return found.Wheels[wheel];
        }

        return Entity.None;
    }

    /// <summary>
    /// Opens or shuts a door, a boot or a bonnet, by the name of its part (a seat's is <c>GetFile(vehicle).Seats[seat].Door</c>);
    /// false when the part is no door or lies off the vehicle.
    /// </summary>
    public bool OpenDoor(Entity vehicle, string part, bool open)
    {
        Vehicle row = Get(vehicle);
        int door = row.File.FindPart(part);
        if (door < 0 || row.File.Parts[door].Move.Type != VehicleMoveType.Door || row.Parts[door].IsNone)
        {
            return false;
        }

        if (row.Open[door] != open)
        {
            Voices.Play(row, row.File.Sounds.Door);
            row.IsUsed = true;
        }

        row.Open[door] = open;
        if (!_opening.Contains(row))
        {
            _opening.Add(row);
        }

        return true;
    }

    public void Honk(Entity vehicle)
    {
        Vehicle row = Get(vehicle);
        Voices.Play(row, row.File.Sounds.Horn);
    }

    /// <summary>Whether the door stands open or is on its way there.</summary>
    public bool IsDoorOpen(Entity vehicle, string part)
    {
        Vehicle row = Get(vehicle);
        int door = row.File.FindPart(part);
        return door >= 0 && row.Open[door];
    }

    /// <summary>Has what befell a vehicle told once the bodies have moved.</summary>
    internal void Tell(in VehicleEvent told)
    {
        _told.Add(told);
    }

    internal void TellFallen(Vehicle vehicle)
    {
        string name = _game.Names.GetName(vehicle.Entity);
        _library.Warn("The vehicle '" + name + "' fell out of the world and was put back where it was last parked.");
    }

    /// <summary>What was told since the last time is the list others read until the next, so each of them sees it once, wherever in the frame it runs.</summary>
    internal void PublishEvents()
    {
        _events.Clear();
        for (int i = 0; i < _told.Count; i++)
        {
            VehicleEvent told = _told[i];
            _events.Add(in told);
        }

        _told.Clear();
    }

    /// <summary>Swings the doors that are on their way.</summary>
    internal void SwingDoors(float seconds)
    {
        for (int i = _opening.Count - 1; i >= 0; i--)
        {
            Vehicle vehicle = _opening[i];
            bool swinging = false;
            for (int part = 0; part < vehicle.Open.Length; part++)
            {
                float wanted = 0;
                if (vehicle.Open[part])
                {
                    wanted = 1;
                }

                if (vehicle.File.Parts[part].Move.Type != VehicleMoveType.Door || vehicle.Moved[part] == wanted)
                {
                    continue;
                }

                float step = seconds / DoorSeconds;
                float change = Math.Clamp(wanted - vehicle.Moved[part], -step, step);
                TurnPart(vehicle, part, vehicle.Moved[part] + change);
                swinging = true;
            }

            if (!swinging)
            {
                _opening.RemoveAt(i);
            }
        }
    }

    /// <summary>Puts a part as far along its move as the share says.</summary>
    internal void TurnPart(Vehicle vehicle, int part, float share)
    {
        if (vehicle.Moved[part] == share || vehicle.Parts[part].IsNone)
        {
            return;
        }

        vehicle.Moved[part] = share;
        Quaternion rotation = TurnOf(in vehicle.File.Parts[part].Move, share);
        TurnPart(vehicle, part, rotation);
    }

    internal void TurnPart(Vehicle vehicle, int part, Quaternion rotation)
    {
        if (vehicle.Parts[part].IsNone)
        {
            return;
        }

        Transform place = Transform.Identity;
        place.Position = vehicle.File.Parts[part].Move.Pivot;
        place.Rotation = rotation;
        _game.Transforms.SetLocal(vehicle.Parts[part], in place);
    }

    /// <summary>How a part is turned this far along its move; a door starts and ends softly.</summary>
    internal static Quaternion TurnOf(in VehicleMove move, float share)
    {
        if (move.Type == VehicleMoveType.Door)
        {
            share = share * share * (3 - 2 * share);
        }

        float angle = float.DegreesToRadians(move.Angle) * share;
        return Quaternion.CreateFromAxisAngle(move.Axis, angle);
    }

    /// <summary>How hard it rains on the roads, 0 to 1, as the mood has it.</summary>
    internal float GetRain()
    {
        if (_game.Direction is null)
        {
            return 0;
        }

        return Math.Clamp(_game.Direction.Mood.Current.Rain, 0, 1);
    }

    /// <summary>Takes every vehicle away, as the game is taken down.</summary>
    internal void Clear()
    {
        while (_map.Count > 0)
        {
            Entity last = _map.GetEntity(_map.Count - 1);
            Remove(last);
        }

        Marks.Clear();
    }

    /// <summary>Makes the vehicles of files changed on disk again; one whose file can no longer be read keeps the one it has.</summary>
    internal void FollowFiles()
    {
        if (_version == _library.Version)
        {
            return;
        }

        _version = _library.Version;
        _changed.Clear();
        _changed.AddRange(_map.Entities);
        for (int i = 0; i < _changed.Count; i++)
        {
            VehicleFile now = GetFile(_changed[i]);
            VehicleFile? read = _library.Find(now.Path);
            if (read is not null && read != now)
            {
                Set(_changed[i], read);
            }
        }
    }

    /// <summary>Puts a person in a seat or takes them out of it; what the last driver asked goes with them.</summary>
    internal void SetOccupant(Vehicle vehicle, int seat, Entity who)
    {
        bool wasDriven = vehicle.IsDriven;
        vehicle.Occupants[seat] = who;
        vehicle.IsUsed = true;
        if (wasDriven != vehicle.IsDriven)
        {
            vehicle.Controls = new VehicleControls();
            StartOrStop(vehicle);
        }
    }

    /// <summary>
    /// Has it drive along the rail by itself while nobody drives it, no faster than so many metres a second: it slows for bends, stops
    /// for whoever stands in its way, and is done at the end of an open rail, which is told as <see cref="VehicleEventType.Arrived"/>.
    /// No rail ends its route where it is.
    /// </summary>
    public void SetRoute(Entity vehicle, Entity rail, float speed)
    {
        Vehicle row = Get(vehicle);
        if (!rail.IsNone && !_game.Rails.Has(rail))
        {
            throw new ArgumentException("A route is an entity with a rail.", nameof(rail));
        }

        if (row.File.Boat is not null && !rail.IsNone)
        {
            _library.Warn("The boat '" + _game.Names.GetName(vehicle) + "' follows no rail: routes are for wheels.");
            return;
        }

        row.Route = rail;
        row.RouteSpeed = MathF.Max(speed, 0);
        row.IsUsed = true;
        StartOrStop(row);
    }

    internal bool HasRail(Entity rail)
    {
        return !rail.IsNone && _game.Rails.Has(rail);
    }

    /// <summary>The rail it follows, or none.</summary>
    public Entity GetRoute(Entity vehicle)
    {
        return Get(vehicle).Route;
    }

    /// <summary>The route is over, at its end or as its rail is gone.</summary>
    internal void EndRoute(Vehicle vehicle, bool arrived)
    {
        Entity rail = vehicle.Route;
        vehicle.Route = Entity.None;
        Lamps.SetIndicators(vehicle.Entity, IndicatorType.None);
        StartOrStop(vehicle);
        if (arrived)
        {
            VehicleEvent told = new VehicleEvent(vehicle.Entity, VehicleEventType.Arrived, rail, 0, 0);
            Tell(in told);
        }
    }

    // The engine runs while someone drives it or it follows a route; its lamps are lit anew, as only a driver's throw shadows.
    internal void StartOrStop(Vehicle vehicle)
    {
        bool runs = vehicle.Runs;
        if (runs && !_running.Contains(vehicle))
        {
            _running.Add(vehicle);
        }
        else if (!runs)
        {
            _running.Remove(vehicle);
            vehicle.IsBraking = false;
            vehicle.Controls = new VehicleControls();
            Boats.Rest(vehicle);
        }

        Voices.SetRunning(vehicle, runs && !vehicle.IsFlooded);
        Lamps.Refresh(vehicle);
    }

    internal Vehicle Get(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            throw new ArgumentException("The entity is no vehicle.", nameof(entity));
        }

        return _vehicles[row];
    }

    internal Vehicle? Find(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return null;
        }

        return _vehicles[row];
    }

    // Destroys now what vehicles destroyed this frame left, as a scene unloaded and loaded again at once makes the same ids again
    // before the frame's end.
    private void DestroyDead()
    {
        for (int row = _map.Count - 1; row >= 0; row--)
        {
            Entity entity = _map.GetEntity(row);
            if (!_game.Entities.IsAlive(entity))
            {
                Remove(entity);
            }
        }
    }

    // A part or a wheel destroyed by someone else is off its vehicle.
    private void ForgetPart(Entity part)
    {
        Entity owner;
        if (!_owners.Remove(part, out owner))
        {
            return;
        }

        Wear.Forget(part);
        Vehicle? vehicle = Find(owner);
        if (vehicle is null)
        {
            return;
        }

        int number = Array.IndexOf(vehicle.Parts, part);
        if (number >= 0)
        {
            vehicle.Parts[number] = Entity.None;
        }

        number = Array.IndexOf(vehicle.Wheels, part);
        if (number >= 0)
        {
            vehicle.Wheels[number] = Entity.None;
        }
    }

    private VehicleModel TakeModel(VehicleFile file)
    {
        VehicleModel? model;
        if (!_models.TryGetValue(file, out model))
        {
            MeshTable? meshes = null;
            if (_game.Graphics is not null)
            {
                meshes = _game.Engine.Graphics!.Meshes;
            }

            _made++;
            model = new VehicleModel(file, _game.Physics.Shapes, meshes, _game.Engine.Resources, _library, _maker, _made);
            _models.Add(file, model);
        }

        model.Users++;
        return model;
    }

    private void LeaveModel(VehicleModel model)
    {
        model.Users--;
        if (model.Users == 0)
        {
            _models.Remove(model.File);
            model.Release();
        }
    }

    private void Make(Vehicle vehicle)
    {
        VehicleModel model = vehicle.Model;
        Entity entity = vehicle.Entity;
        EntityId id = _game.Names.GetId(entity);
        vehicle.Parts = new Entity[model.Parts.Length];
        vehicle.Moved = new float[model.Parts.Length];
        vehicle.Open = new bool[model.Parts.Length];
        for (int i = 0; i < vehicle.Parts.Length; i++)
        {
            MakePart(vehicle, i);
        }

        vehicle.Occupants = new Entity[model.File.Seats.Length];
        vehicle.Lights = new Entity[model.Lamps.Length];
        vehicle.Grip = 1;
        vehicle.Wheels = new Entity[model.WheelNames.Length];
        vehicle.Marks = new WheelMark[model.WheelNames.Length];
        for (int i = 0; i < vehicle.Wheels.Length; i++)
        {
            Transform place = PlaceWheel(model.Wheels[i].Position, Quaternion.Identity);
            vehicle.Wheels[i] = MakePart(entity, id, model.WheelNames[i], in place, vehicle, model.Wheel);
        }

        BodyDescription body = BodyDescription.Of(BodyKindType.Dynamic, model.Shape);
        body.Mass = model.File.Mass;
        body.CenterOfMass = model.CenterOffset;
        body.IsObstacle = true;
        body.IsOwned = true;
        _game.Physics.AddBody(entity, in body);
        if (model.File.Boat is null)
        {
            WheeledTable wheels = _game.Physics.Wheels;
            wheels.Add(entity, in model.Driving, model.Wheels);
            wheels.SetInput(entity, 0, vehicle.Steer, 1, 1);
        }
        else
        {
            _afloat.Add(vehicle);
            Boats.Launch(vehicle);
        }

        if (!_game.Animation.Reaches.Has(entity))
        {
            _game.Animation.Reaches.AddOwned(entity, in model.Reach, model.Places);
        }
    }

    private void Unmake(Vehicle vehicle)
    {
        Towing.Part(vehicle);
        Wading.Forget(vehicle);
        Lamps.Forget(vehicle);
        Voices.Forget(vehicle);
        Wear.DropLoose(vehicle);
        if (_afloat.Remove(vehicle))
        {
            Boats.Forget(vehicle);
        }

        _game.Physics.RemoveBody(vehicle.Entity);
        if (_game.Animation.Reaches.IsOwned(vehicle.Entity))
        {
            _game.Animation.Reaches.Remove(vehicle.Entity);
        }

        for (int i = 0; i < vehicle.Parts.Length; i++)
        {
            DestroyPart(vehicle.Parts[i]);
        }

        for (int i = 0; i < vehicle.Wheels.Length; i++)
        {
            DestroyPart(vehicle.Wheels[i]);
        }
    }

    // The wheel's outer side is drawn toward +X, so one on the right is turned round.
    internal static Transform PlaceWheel(Vector3 position, Quaternion rotation)
    {
        Transform place = Transform.Identity;
        place.Position = position;
        place.Rotation = rotation;
        if (position.X < 0)
        {
            Quaternion round = new Quaternion(0, 1, 0, 0);
            place.Rotation = rotation * round;
        }

        return place;
    }

    /// <summary>Puts a part on the vehicle, shut and straight, as worn as its side is.</summary>
    internal void MakePart(Vehicle vehicle, int part)
    {
        VehicleModel model = vehicle.Model;
        EntityId id = _game.Names.GetId(vehicle.Entity);
        Transform place = Transform.Identity;
        place.Position = model.Parts[part].Origin;
        vehicle.Parts[part] = MakePart(vehicle.Entity, id, model.File.Parts[part].Id, in place, vehicle, model.Parts[part]);
    }

    /// <summary>The part is the vehicle's no more; its entity is left as it is.</summary>
    internal void TakeOff(Vehicle vehicle, int part)
    {
        vehicle.IsUsed = true;
        _owners[vehicle.Parts[part]] = Entity.None;
        vehicle.Parts[part] = Entity.None;
        vehicle.Moved[part] = 0;
        vehicle.Open[part] = false;
    }

    private Entity MakePart(Entity entity, EntityId vehicleId, string name, in Transform place, Vehicle vehicle, ModelPart made)
    {
        Entity part = _game.Entities.Create();
        _game.Transforms.Add(part, in place, entity);
        EntityId id = vehicleId.Combine(IdOf(name));
        _game.Names.Set(part, id, name);
        _owners[part] = entity;
        RenderManager? graphics = _game.Graphics;
        if (graphics is not null && made.Mesh is not null)
        {
            int slots = made.Slots.Length;
            if (_painted.Length < slots)
            {
                _painted = new Material[slots];
            }

            for (int i = 0; i < slots; i++)
            {
                _painted[i] = Lamps.GetMaterial(vehicle, in made.Slots[i])!;
            }

            ReadOnlySpan<Material> materials = new ReadOnlySpan<Material>(_painted, 0, slots);
            graphics.Meshes.AddOwned(part, made.Mesh, materials, MeshFlags.None);
        }

        return part;
    }

    // Its look goes at once, before the mesh the vehicles share may go.
    internal void DestroyPart(Entity part)
    {
        if (!_owners.Remove(part))
        {
            return;
        }

        if (_game.Graphics is not null)
        {
            _game.Graphics.Meshes.Remove(part);
        }

        if (_game.Entities.IsAlive(part))
        {
            _game.Entities.Destroy(part);
            _game.Names.Remove(part);
        }
    }

    // FNV-1a over the name's characters.
    private static EntityId IdOf(string name)
    {
        ulong hash = 14695981039346656037UL;
        for (int i = 0; i < name.Length; i++)
        {
            hash ^= name[i];
            hash *= 1099511628211UL;
        }

        return new EntityId(hash);
    }
}
