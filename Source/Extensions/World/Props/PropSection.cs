using System;
using System.Numerics;
using Straylight.Extensions.Props.Seats;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Saves;

namespace Straylight.Extensions.Props;

/// <summary>
/// What play did to the props, in a save: of each that is not as its scene made it, where it lies and how it moves, how it looks,
/// whether it is on, broken, burning or wet, how far its parts stand open and where its pieces lie. Parts go by their names, so a
/// file changed since loses only what it no longer has. Who sits on what, by the seats' names. Whose hands held one is for the kit that holds to say.
/// </summary>
public sealed class PropSection : SaveSection
{
    // What lies in a save; what hands and flight did is over once it is read.
    private const PropFlags Kept = PropFlags.Loose | PropFlags.On | PropFlags.Broken | PropFlags.Burning | PropFlags.Burnt | PropFlags.Wet | PropFlags.Charred;

    private readonly Game _game;
    private readonly PropTable _props;

    internal PropSection(Game game, PropTable props)
    {
        _game = game;
        _props = props;
    }

    public override string Name
    {
        get
        {
            return "props";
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
        foreach (Entity entity in _props.Entities)
        {
            if (_props.Get(entity).IsUsed)
            {
                used++;
            }
        }

        writer.Write(used);
        foreach (Entity entity in _props.Entities)
        {
            ref PropRow row = ref _props.Get(entity);
            if (row.IsUsed)
            {
                EntityId id = _game.Names.GetId(entity);
                writer.Write(id);
                int block = writer.BeginBlock();
                Write(writer, in row);
                writer.EndBlock(block);
            }
        }

        WriteSeats(writer);
    }

    public override void Read(ref SaveReader reader, int version)
    {
        int count = reader.ReadCount(sizeof(ulong));
        for (int i = 0; i < count; i++)
        {
            EntityId id = reader.ReadId();
            SaveReader block = reader.ReadBlock();
            Entity entity = _game.Names.Find(id);
            if (!entity.IsNone && _props.Has(entity))
            {
                Read(ref block, entity);
            }
        }

        _props.Seats.Clear();
        if (version >= 2)
        {
            ReadSeats(ref reader);
        }
    }

    // Who gets up is up, and who is on the way to a seat goes there again.
    private void WriteSeats(SaveWriter writer)
    {
        ReadOnlySpan<Entity> sitters = _props.Seats.Sitters;
        writer.Write(sitters.Length);
        for (int i = 0; i < sitters.Length; i++)
        {
            Entity prop;
            int seat;
            _props.Seats.TryFindSeatOf(sitters[i], out prop, out seat);
            EntityId who = _game.Names.GetId(sitters[i]);
            EntityId thing = _game.Names.GetId(prop);
            SeatStateType state = _props.Seats.GetState(sitters[i]);
            string name = string.Empty;
            if (_props.Has(prop))
            {
                name = _props.GetFile(prop).Helpers[seat].Name;
            }

            writer.Write(who);
            writer.Write(thing);
            writer.Write(name);
            writer.Write((int)state);
        }
    }

    private void ReadSeats(ref SaveReader reader)
    {
        int count = reader.ReadCount(2 * sizeof(ulong));
        for (int i = 0; i < count; i++)
        {
            EntityId whoId = reader.ReadId();
            EntityId propId = reader.ReadId();
            string name = reader.ReadText();
            SeatStateType state = (SeatStateType)reader.ReadInt();
            Entity who = _game.Names.Find(whoId);
            Entity prop = _game.Names.Find(propId);
            if (who.IsNone || prop.IsNone || !_props.Has(prop))
            {
                continue;
            }

            int seat = _props.GetFile(prop).FindHelper(name);
            if (state == SeatStateType.Seated)
            {
                _props.Seats.Seat(who, prop, seat);
            }
            else if (state == SeatStateType.Coming)
            {
                _props.Seats.Send(who, prop, seat, false);
            }
        }
    }

    private void Write(SaveWriter writer, in PropRow row)
    {
        PropFlags kept = row.Flags & Kept;
        writer.Write((int)kept);
        string variant = string.Empty;
        if (row.Variant >= 0)
        {
            variant = row.Model.File.Variants[row.Variant].Name;
        }

        writer.Write(variant);
        writer.Write(row.Wear);
        writer.Write(row.Burn);
        writer.Write(row.BurnSeconds);
        WriteBody(writer, row.Entity);
        int parts = 0;
        if (row.Rig is not null)
        {
            parts = row.Rig.Parts.Length;
        }

        writer.Write(parts);
        for (int i = 0; i < parts; i++)
        {
            int part = row.Model.Groups[i + 1].Part;
            writer.Write(row.Model.File.Parts[part].Name);
            writer.Write(_props.Parts.GetShare(row.Entity, part));
        }

        writer.Write(row.Pieces.Length);
        for (int i = 0; i < row.Pieces.Length; i++)
        {
            WriteBody(writer, row.Pieces[i]);
        }
    }

    private void Read(ref SaveReader reader, Entity entity)
    {
        PropFlags flags = (PropFlags)reader.ReadInt() & Kept;
        string variant = reader.ReadText();
        float wear = reader.ReadNumber();
        float burn = reader.ReadNumber();
        float burnSeconds = reader.ReadNumber();
        Vector3 position;
        Quaternion rotation;
        Vector3 velocity;
        Vector3 turning;
        ReadBody(ref reader, out position, out rotation, out velocity, out turning);
        PropBodyType body = PropBodyType.Still;
        if ((flags & PropFlags.Loose) != 0)
        {
            body = PropBodyType.Loose;
        }

        ref PropRow row = ref _props.Get(entity);
        if (row.Has(PropFlags.Broken))
        {
            _props.MakeWhole(ref row);
        }

        _props.SetBody(entity, body);
        Place(entity, position, rotation, velocity, turning);
        int parts = reader.ReadCount(sizeof(int) + sizeof(float));
        for (int i = 0; i < parts; i++)
        {
            string name = reader.ReadText();
            float share = reader.ReadNumber();
            int part = _props.Parts.Find(entity, name);
            if (part >= 0)
            {
                _props.Parts.SetShare(entity, part, share);
            }
        }

        row.IsUsed = true;
        row.Wear = wear;
        row.Variant = -1;
        if (variant.Length > 0)
        {
            row.Variant = row.Model.File.FindVariant(variant);
        }

        row.Set(PropFlags.On, (flags & PropFlags.On) != 0);
        PropFlags burnt = flags & (PropFlags.Burnt | PropFlags.Wet | PropFlags.Charred);
        row.Set(burnt, true);
        _props.Lights.Show(in row);
        if ((flags & PropFlags.Broken) != 0 && row.Model.File.Break is not null)
        {
            _props.Pieces.Fall(ref row);
        }

        if ((flags & PropFlags.Burning) != 0)
        {
            row.Burn = burn;
            row.BurnSeconds = MathF.Max(burnSeconds, 1);
            _props.Elements.Burn(ref row);
        }

        _props.Paint(in row);
        int pieces = reader.ReadCount(sizeof(float));
        for (int i = 0; i < pieces; i++)
        {
            ReadBody(ref reader, out position, out rotation, out velocity, out turning);
            if (i < row.Pieces.Length)
            {
                Place(row.Pieces[i], position, rotation, velocity, turning);
            }
        }

        // A save with no pieces is of one whose pieces were taken away.
        if (pieces == 0)
        {
            _props.Pieces.Clear(ref row);
        }
    }

    private void WriteBody(SaveWriter writer, Entity entity)
    {
        Vector3 position = _game.Transforms.GetWorldPosition(entity);
        Quaternion rotation = _game.Transforms.GetWorldRotation(entity);
        Vector3 velocity = _props.GetVelocity(entity);
        Vector3 turning = Vector3.Zero;
        if (velocity != Vector3.Zero)
        {
            turning = _game.Physics.GetAngularVelocity(entity);
        }

        WriteVector(writer, position);
        writer.Write(rotation.X);
        writer.Write(rotation.Y);
        writer.Write(rotation.Z);
        writer.Write(rotation.W);
        WriteVector(writer, velocity);
        WriteVector(writer, turning);
    }

    private static void ReadBody(ref SaveReader reader, out Vector3 position, out Quaternion rotation, out Vector3 velocity, out Vector3 turning)
    {
        position = ReadVector(ref reader);
        rotation = default(Quaternion);
        rotation.X = reader.ReadNumber();
        rotation.Y = reader.ReadNumber();
        rotation.Z = reader.ReadNumber();
        rotation.W = reader.ReadNumber();
        velocity = ReadVector(ref reader);
        turning = ReadVector(ref reader);
    }

    // What lay still lies still, asleep.
    private void Place(Entity entity, Vector3 position, Quaternion rotation, Vector3 velocity, Vector3 turning)
    {
        if (!_game.Physics.HasBody(entity))
        {
            _game.Transforms.SetWorld(entity, position, rotation);
            return;
        }

        _game.Physics.SetPlace(entity, position, rotation);
        if (velocity != Vector3.Zero)
        {
            _game.Physics.SetVelocity(entity, velocity);
            _game.Physics.SetAngularVelocity(entity, turning);
        }
    }

    private static void WriteVector(SaveWriter writer, Vector3 value)
    {
        writer.Write(value.X);
        writer.Write(value.Y);
        writer.Write(value.Z);
    }

    private static Vector3 ReadVector(ref SaveReader reader)
    {
        Vector3 value = default(Vector3);
        value.X = reader.ReadNumber();
        value.Y = reader.ReadNumber();
        value.Z = reader.ReadNumber();
        return value;
    }
}
