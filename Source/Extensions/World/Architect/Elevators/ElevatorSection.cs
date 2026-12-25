using System;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Saves;

namespace Straylight.Extensions.Architect.Elevators;

/// <summary>
/// The lifts in a save: where each cab is and what it was doing, what it was called for, what the story switched off, and who rides
/// it. A lift that has other stops than it had starts where it rests; who waited for one walks to it again.
/// </summary>
public sealed class ElevatorSection : SaveSection
{
    private readonly Game _game;
    private readonly ElevatorTable _elevators;

    internal ElevatorSection(Game game, ElevatorTable elevators)
    {
        _game = game;
        _elevators = elevators;
    }

    public override string Name
    {
        get
        {
            return "elevators";
        }
    }

    public override int Version
    {
        get
        {
            return 1;
        }
    }

    public override void Write(SaveWriter writer)
    {
        writer.Write(_elevators.Count);
        for (int i = 0; i < _elevators.Count; i++)
        {
            Elevator elevator = _elevators[i];
            EntityId building = _game.Names.GetId(elevator.Building);
            writer.Write(building);
            writer.Write(elevator.Id);
            writer.Write(elevator.StopCount);
            int block = writer.BeginBlock();
            Write(writer, elevator);
            writer.EndBlock(block);
        }
    }

    public override void Read(ref SaveReader reader, int version)
    {
        _elevators.Reset();
        int count = reader.ReadCount(sizeof(ulong));
        for (int i = 0; i < count; i++)
        {
            EntityId id = reader.ReadId();
            int number = reader.ReadInt();
            int stops = reader.ReadInt();
            SaveReader block = reader.ReadBlock();
            Entity building = _game.Names.Find(id);
            Elevator? elevator = _elevators.Find(building, number);
            if (elevator is not null && elevator.StopCount == stops)
            {
                Read(ref block, elevator);
            }
        }
    }

    public override void Reset()
    {
        _elevators.Reset();
    }

    private void Write(SaveWriter writer, Elevator elevator)
    {
        writer.Write((byte)elevator.Phase);
        writer.Write(elevator.Height);
        writer.Write(elevator.Velocity);
        writer.Write(elevator.Stop);
        writer.Write(elevator.Target);
        writer.Write(elevator.Door);
        writer.Write((int)elevator.Calls);
        writer.Write(elevator.WentUp);
        writer.Write(elevator.IsEnabled);
        for (int s = 0; s < elevator.StopCount; s++)
        {
            writer.Write(elevator.Stops[s].IsShut);
        }

        int riders = 0;
        for (int i = 0; i < elevator.Riders.Count; i++)
        {
            if (elevator.Riders[i].Stage >= RiderStageType.Boarding)
            {
                riders++;
            }
        }

        writer.Write(riders);
        for (int i = 0; i < elevator.Riders.Count; i++)
        {
            ElevatorRider rider = elevator.Riders[i];
            if (rider.Stage >= RiderStageType.Boarding)
            {
                EntityId who = _game.Names.GetId(rider.Who);
                writer.Write(who);
                writer.Write(rider.From);
                writer.Write(rider.To);
                writer.Write(rider.Place);
            }
        }
    }

    private void Read(ref SaveReader reader, Elevator elevator)
    {
        int last = elevator.StopCount - 1;
        elevator.Phase = (ElevatorPhaseType)reader.ReadByte();
        elevator.Height = reader.ReadNumber();
        elevator.Velocity = reader.ReadNumber();
        elevator.Stop = Math.Clamp(reader.ReadInt(), 0, last);
        elevator.Target = Math.Clamp(reader.ReadInt(), 0, last);
        elevator.Door = reader.ReadNumber();
        elevator.Calls = (uint)reader.ReadInt() & ((2u << last) - 1);
        elevator.WentUp = reader.ReadBool();
        elevator.IsEnabled = reader.ReadBool();
        for (int s = 0; s <= last; s++)
        {
            elevator.Stops[s].IsShut = reader.ReadBool();
        }

        _elevators.PutParts(elevator);
        int riders = reader.ReadCount(sizeof(ulong));
        for (int i = 0; i < riders; i++)
        {
            EntityId id = reader.ReadId();
            int from = Math.Clamp(reader.ReadInt(), 0, last);
            int to = Math.Clamp(reader.ReadInt(), 0, last);
            int place = reader.ReadInt();
            Entity who = _game.Names.Find(id);
            if (!who.IsNone)
            {
                _elevators.PutRider(elevator, who, from, to, place);
            }
        }
    }
}
