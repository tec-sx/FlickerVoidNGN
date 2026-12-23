using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Foliage.Placing;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Saves;

namespace Straylight.Extensions.Foliage;

/// <summary>
/// What play did to the plants, in a save: the names of those felled and cleared, and where each fallen trunk lies. A plant's name is its
/// place, so one a later version of the scene no longer has is only a name nothing answers to.
/// </summary>
public sealed class FoliageSection : SaveSection
{
    private const int BytesAPlant = 10;

    private readonly Game _game;
    private readonly FoliageTable _table;

    internal FoliageSection(Game game, FoliageTable table)
    {
        _game = game;
        _table = table;
    }

    public override string Name
    {
        get
        {
            return "foliage";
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
        writer.Write(_table.States.Count);
        foreach (KeyValuePair<ulong, PlantStateType> state in _table.States)
        {
            writer.Write(state.Key);
            writer.Write((byte)state.Value);
            Entity trunk;
            bool lies = _table.TryGetTrunk(state.Key, out trunk);
            writer.Write(lies);
            if (!lies)
            {
                continue;
            }

            Vector3 position = _game.Transforms.GetWorldPosition(trunk);
            Quaternion rotation = _game.Transforms.GetWorldRotation(trunk);
            writer.Write(position.X);
            writer.Write(position.Y);
            writer.Write(position.Z);
            writer.Write(rotation.X);
            writer.Write(rotation.Y);
            writer.Write(rotation.Z);
            writer.Write(rotation.W);
        }
    }

    public override void Read(ref SaveReader reader, int version)
    {
        _table.ForgetStates();
        int count = reader.ReadCount(BytesAPlant);
        for (int i = 0; i < count; i++)
        {
            ulong plant = reader.ReadLong();
            PlantStateType state = (PlantStateType)reader.ReadByte();
            _table.States[plant] = state;
            if (!reader.ReadBool())
            {
                continue;
            }

            Vector3 position = new Vector3(reader.ReadNumber(), reader.ReadNumber(), reader.ReadNumber());
            Quaternion rotation = new Quaternion(reader.ReadNumber(), reader.ReadNumber(), reader.ReadNumber(), reader.ReadNumber());
            _table.KeepLying(plant, position, rotation);
        }
    }

    public override void Reset()
    {
        _table.ForgetStates();
    }
}
