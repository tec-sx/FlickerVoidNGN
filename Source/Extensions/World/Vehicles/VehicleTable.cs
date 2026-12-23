using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Extensions.Vehicles.Making;
using Straylight.Extensions.Vehicles.Seats;
using Straylight.Framework;
using Straylight.Framework.Animation.Timelines;
using Straylight.Framework.Entities;
using Straylight.Framework.Events;
using Straylight.Framework.Graphics;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Bodies;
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

    // A door is open or shut in this many seconds.
    private const float DoorSeconds = 0.35f;

    private readonly Game _game;
    private readonly VehicleLibrary _library;
    private readonly PartMaker _maker = new PartMaker();
    private readonly EntityMap _map = new EntityMap(32);
    private readonly Dictionary<Entity, Entity> _owners = new Dictionary<Entity, Entity>();
    private readonly Dictionary<VehicleFile, VehicleModel> _models = new Dictionary<VehicleFile, VehicleModel>();
    private readonly List<Entity> _changed = new List<Entity>();
    private readonly List<Vehicle> _driven = new List<Vehicle>();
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

    /// <summary>Those with someone in the driving seat.</summary>
    internal List<Vehicle> Driven
    {
        get
        {
            return _driven;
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
        _driven.Remove(vehicle);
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

        for (int i = 0; i < open.Length; i++)
        {
            if (open[i])
            {
                OpenDoor(entity, before.File.Parts[i].Id, true);
            }
        }

        if (velocity != Vector3.Zero || turning != Vector3.Zero)
        {
            physics.SetVelocity(entity, velocity);
            physics.SetAngularVelocity(entity, turning);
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
        return _game.Physics.Wheels.GetSpeed(vehicle);
    }

    /// <summary>Whether someone sits in the seat that drives.</summary>
    public bool IsDriven(Entity vehicle)
    {
        return Get(vehicle).IsDriven;
    }

    /// <summary>Whether it stands with nobody driving.</summary>
    public bool IsParked(Entity vehicle)
    {
        return !Get(vehicle).IsDriven && MathF.Abs(GetSpeed(vehicle)) < ParkedSpeed;
    }

    public bool IsLocked(Entity vehicle)
    {
        return Get(vehicle).IsLocked;
    }

    /// <summary>A locked vehicle seats nobody from outside.</summary>
    public void SetLocked(Entity vehicle, bool locked)
    {
        Get(vehicle).IsLocked = locked;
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

        row.Open[door] = open;
        if (!_opening.Contains(row))
        {
            _opening.Add(row);
        }

        return true;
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
        ref readonly VehicleMove move = ref vehicle.File.Parts[part].Move;
        Transform place = Transform.Identity;
        place.Position = move.Pivot;
        place.Rotation = TurnOf(in move, share);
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
        bool isDriven = vehicle.IsDriven;
        if (wasDriven == isDriven)
        {
            return;
        }

        vehicle.Controls = new VehicleControls();
        if (isDriven)
        {
            _driven.Add(vehicle);
        }
        else
        {
            _driven.Remove(vehicle);
        }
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
            Transform place = Transform.Identity;
            place.Position = model.Parts[i].Origin;
            vehicle.Parts[i] = MakePart(entity, id, model.File.Parts[i].Id, in place, model, model.Parts[i]);
        }

        vehicle.Occupants = new Entity[model.File.Seats.Length];
        vehicle.Grip = 1;
        vehicle.Wheels = new Entity[model.WheelNames.Length];
        for (int i = 0; i < vehicle.Wheels.Length; i++)
        {
            Transform place = PlaceWheel(model.Wheels[i].Position, Quaternion.Identity);
            vehicle.Wheels[i] = MakePart(entity, id, model.WheelNames[i], in place, model, model.Wheel);
        }

        BodyDescription body = BodyDescription.Of(BodyKindType.Dynamic, model.Shape);
        body.Mass = model.File.Mass;
        body.CenterOfMass = model.CenterOffset;
        body.IsObstacle = true;
        body.IsOwned = true;
        _game.Physics.AddBody(entity, in body);
        WheeledTable wheels = _game.Physics.Wheels;
        wheels.Add(entity, in model.Driving, model.Wheels);
        wheels.SetInput(entity, 0, vehicle.Steer, 1, 1);
        if (!_game.Animation.Reaches.Has(entity))
        {
            _game.Animation.Reaches.AddOwned(entity, in model.Reach, model.Places);
        }
    }

    private void Unmake(Vehicle vehicle)
    {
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

    private Entity MakePart(Entity vehicle, EntityId vehicleId, string name, in Transform place, VehicleModel model, ModelPart made)
    {
        Entity part = _game.Entities.Create();
        _game.Transforms.Add(part, in place, vehicle);
        EntityId id = vehicleId.Combine(IdOf(name));
        _game.Names.Set(part, id, name);
        _owners[part] = vehicle;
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
                _painted[i] = model.GetMaterial(in made.Slots[i], false)!;
            }

            ReadOnlySpan<Material> materials = new ReadOnlySpan<Material>(_painted, 0, slots);
            graphics.Meshes.AddOwned(part, made.Mesh, materials, MeshFlags.None);
        }

        return part;
    }

    // Its look goes at once, before the mesh the vehicles share may go.
    private void DestroyPart(Entity part)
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
