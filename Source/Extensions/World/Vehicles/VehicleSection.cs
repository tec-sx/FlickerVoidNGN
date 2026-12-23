using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Extensions.Vehicles.Lamps;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Saves;

namespace Straylight.Extensions.Vehicles;

/// <summary>
/// What play did to the vehicles, in a save: of each that is not as its scene made it, where it stands and how it moves, its lamps
/// and its wear, the parts that came off and the doors that stand open, who sits in it, the route it follows and the trailer on its
/// hitch. Seats and parts go by their names, so a file changed since loses only what it no longer has.
/// </summary>
public sealed class VehicleSection : SaveSection
{
    private const int Sides = 4;

    private readonly Game _game;
    private readonly VehicleTable _vehicles;
    private readonly List<Entity> _tractors = new List<Entity>();
    private readonly List<Entity> _trailers = new List<Entity>();

    internal VehicleSection(Game game, VehicleTable vehicles)
    {
        _game = game;
        _vehicles = vehicles;
    }

    public override string Name
    {
        get
        {
            return "vehicles";
        }
    }

    public override int Version
    {
        get
        {
            return 2;
        }
    }

    public override void Write(SaveWriter writer)
    {
        int used = 0;
        foreach (Entity entity in _vehicles.Entities)
        {
            if (_vehicles.Get(entity).IsUsed)
            {
                used++;
            }
        }

        writer.Write(used);
        foreach (Entity entity in _vehicles.Entities)
        {
            Vehicle vehicle = _vehicles.Get(entity);
            if (vehicle.IsUsed)
            {
                EntityId id = _game.Names.GetId(entity);
                writer.Write(id);
                int block = writer.BeginBlock();
                Write(writer, vehicle);
                writer.EndBlock(block);
            }
        }
    }

    // The trailers are hung on last, once everything stands where it did.
    public override void Read(ref SaveReader reader, int version)
    {
        _tractors.Clear();
        _trailers.Clear();
        int count = reader.ReadCount(sizeof(ulong));
        for (int i = 0; i < count; i++)
        {
            EntityId id = reader.ReadId();
            SaveReader block = reader.ReadBlock();
            Entity entity = _game.Names.Find(id);
            if (!entity.IsNone && _vehicles.Has(entity))
            {
                Vehicle vehicle = _vehicles.Get(entity);
                Read(ref block, vehicle);
                if (version > 1)
                {
                    ReadTrailer(ref block, entity);
                }
            }
        }

        for (int i = 0; i < _tractors.Count; i++)
        {
            _vehicles.Towing.Hitch(_trailers[i], _tractors[i]);
        }
    }

    private void Write(SaveWriter writer, Vehicle vehicle)
    {
        Vector3 position = _game.Transforms.GetWorldPosition(vehicle.Entity);
        Quaternion rotation = _game.Transforms.GetWorldRotation(vehicle.Entity);
        Vector3 velocity = _game.Physics.GetVelocity(vehicle.Entity);
        Vector3 turning = _game.Physics.GetAngularVelocity(vehicle.Entity);
        Write(writer, vehicle.ParkedPosition, vehicle.ParkedRotation);
        Write(writer, position, rotation);
        Write(writer, velocity);
        Write(writer, turning);
        writer.Write(vehicle.IsLocked);
        writer.Write(vehicle.HeadOn);
        writer.Write((byte)vehicle.Indicators);
        for (int side = 1; side <= Sides; side++)
        {
            writer.Write(vehicle.Condition[side]);
        }

        for (int i = 0; i < vehicle.Parts.Length; i++)
        {
            WritePart(writer, vehicle, i);
        }

        writer.Write(string.Empty);
        for (int i = 0; i < vehicle.File.Seats.Length; i++)
        {
            Entity who = _vehicles.Seats.GetOccupant(vehicle.Entity, i);
            if (!who.IsNone)
            {
                writer.Write(vehicle.File.Seats[i].Id);
                writer.Write(_game.Names.GetId(who));
            }
        }

        writer.Write(string.Empty);
        EntityId route = EntityId.None;
        if (!vehicle.Route.IsNone)
        {
            route = _game.Names.GetId(vehicle.Route);
        }

        writer.Write(route);
        writer.Write(vehicle.RouteSpeed);
        EntityId trailer = EntityId.None;
        if (!vehicle.Trailer.IsNone)
        {
            trailer = _game.Names.GetId(vehicle.Trailer);
        }

        writer.Write(trailer);
    }

    private void ReadTrailer(ref SaveReader reader, Entity tractor)
    {
        EntityId id = reader.ReadId();
        Entity trailer = _game.Names.Find(id);
        if (!trailer.IsNone && _vehicles.Has(trailer))
        {
            _tractors.Add(tractor);
            _trailers.Add(trailer);
        }
    }

    // Only one that is off the vehicle or stands open is written, by its name.
    private void WritePart(SaveWriter writer, Vehicle vehicle, int part)
    {
        bool isLost = vehicle.Parts[part].IsNone;
        if (!isLost && !vehicle.Open[part])
        {
            return;
        }

        writer.Write(vehicle.File.Parts[part].Id);
        writer.Write(isLost);
        if (!isLost)
        {
            return;
        }

        Entity loose = _vehicles.Wear.FindLoose(vehicle, part);
        writer.Write(!loose.IsNone);
        if (!loose.IsNone)
        {
            Vector3 position = _game.Transforms.GetWorldPosition(loose);
            Quaternion rotation = _game.Transforms.GetWorldRotation(loose);
            Write(writer, position, rotation);
        }
    }

    private void Read(ref SaveReader reader, Vehicle vehicle)
    {
        Vector3 parked = ReadVector(ref reader);
        Quaternion parkedRotation = ReadRotation(ref reader);
        Vector3 position = ReadVector(ref reader);
        Quaternion rotation = ReadRotation(ref reader);
        Vector3 velocity = ReadVector(ref reader);
        Vector3 turning = ReadVector(ref reader);
        _vehicles.Park(vehicle.Entity, position, rotation);
        vehicle.ParkedPosition = parked;
        vehicle.ParkedRotation = parkedRotation;
        bool isLocked = reader.ReadBool();
        bool isLit = reader.ReadBool();
        _vehicles.Lamps.SetOn(vehicle.Entity, isLit);
        IndicatorType indicators = (IndicatorType)reader.ReadByte();
        _vehicles.Lamps.SetIndicators(vehicle.Entity, indicators);
        for (int side = 1; side <= Sides; side++)
        {
            float condition = reader.ReadNumber();
            _vehicles.Wear.SetCondition(vehicle.Entity, (VehicleSideType)side, condition);
        }

        string name = reader.ReadText();
        while (name.Length > 0)
        {
            ReadPart(ref reader, vehicle, name);
            name = reader.ReadText();
        }

        _vehicles.SetLocked(vehicle.Entity, false);
        name = reader.ReadText();
        while (name.Length > 0)
        {
            EntityId id = reader.ReadId();
            Entity who = _game.Names.Find(id);
            int seat = vehicle.File.FindSeat(name);
            if (seat >= 0 && !who.IsNone)
            {
                _vehicles.Seats.Seat(vehicle.Entity, seat, who);
            }

            name = reader.ReadText();
        }

        _vehicles.SetLocked(vehicle.Entity, isLocked);
        EntityId route = reader.ReadId();
        float speed = reader.ReadNumber();
        Entity rail = _game.Names.Find(route);
        if (!_vehicles.HasRail(rail))
        {
            rail = Entity.None;
        }

        _vehicles.SetRoute(vehicle.Entity, rail, speed);
        if (vehicle.File.Boat is null && velocity.LengthSquared() > VehicleTable.ParkedSpeed * VehicleTable.ParkedSpeed)
        {
            _game.Physics.Wheels.SetInput(vehicle.Entity, 0, 0, 0, 0);
        }

        _game.Physics.SetVelocity(vehicle.Entity, velocity);
        _game.Physics.SetAngularVelocity(vehicle.Entity, turning);
    }

    private void ReadPart(ref SaveReader reader, Vehicle vehicle, string name)
    {
        int part = vehicle.File.FindPart(name);
        bool isLost = reader.ReadBool();
        if (!isLost)
        {
            if (part >= 0 && vehicle.File.Parts[part].Move.Type == VehicleMoveType.Door)
            {
                vehicle.Open[part] = true;
                _vehicles.TurnPart(vehicle, part, 1);
            }

            return;
        }

        bool lies = reader.ReadBool();
        Vector3 position = Vector3.Zero;
        Quaternion rotation = Quaternion.Identity;
        if (lies)
        {
            position = ReadVector(ref reader);
            rotation = ReadRotation(ref reader);
        }

        if (part < 0 || !vehicle.File.Parts[part].Detaches)
        {
            return;
        }

        Entity entity = vehicle.Parts[part];
        if (lies)
        {
            _vehicles.Wear.TakeOff(vehicle, part, position, rotation);
        }
        else
        {
            _vehicles.TakeOff(vehicle, part);
            _vehicles.DestroyPart(entity);
        }
    }

    private static void Write(SaveWriter writer, Vector3 value)
    {
        writer.Write(value.X);
        writer.Write(value.Y);
        writer.Write(value.Z);
    }

    private static void Write(SaveWriter writer, Vector3 position, Quaternion rotation)
    {
        Write(writer, position);
        writer.Write(rotation.X);
        writer.Write(rotation.Y);
        writer.Write(rotation.Z);
        writer.Write(rotation.W);
    }

    private static Vector3 ReadVector(ref SaveReader reader)
    {
        float x = reader.ReadNumber();
        float y = reader.ReadNumber();
        float z = reader.ReadNumber();
        return new Vector3(x, y, z);
    }

    private static Quaternion ReadRotation(ref SaveReader reader)
    {
        float x = reader.ReadNumber();
        float y = reader.ReadNumber();
        float z = reader.ReadNumber();
        float w = reader.ReadNumber();
        return new Quaternion(x, y, z, w);
    }
}
