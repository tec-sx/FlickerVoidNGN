using System.Collections.Generic;
using Straylight.Extensions.Props;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Saves;

namespace Straylight.Kits.Handling;

/// <summary>Who holds what, in a save; each takes it up again once the props lie where they did.</summary>
public sealed class HandlingSection : SaveSection
{
    private readonly Game _game;
    private readonly PropTable _props;
    private readonly Hands _hands;

    internal HandlingSection(Game game, PropTable props, Hands hands)
    {
        _game = game;
        _props = props;
        _hands = hands;
    }

    public override string Name
    {
        get
        {
            return "handling";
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
        List<HeldThing> things = _hands.GetThings();
        writer.Write(things.Count);
        for (int i = 0; i < things.Count; i++)
        {
            EntityId who = _game.Names.GetId(things[i].Holder);
            EntityId prop = _game.Names.GetId(things[i].Prop);
            writer.Write(who);
            writer.Write(prop);
            writer.Write(things[i].Spin);
        }
    }

    public override void Read(ref SaveReader reader, int version)
    {
        int count = reader.ReadCount(2 * sizeof(ulong));
        for (int i = 0; i < count; i++)
        {
            EntityId whoId = reader.ReadId();
            EntityId propId = reader.ReadId();
            float spin = 0;
            if (version > 1)
            {
                spin = reader.ReadNumber();
            }

            Entity who = _game.Names.Find(whoId);
            Entity prop = _game.Names.Find(propId);
            if (who.IsNone || prop.IsNone || !_props.Has(prop))
            {
                continue;
            }

            if (_hands.CanCarry(prop))
            {
                _hands.PickUp(who, prop);
                _hands.Turn(who, spin);
            }
            else
            {
                _hands.Drag(who, prop);
            }
        }
    }
}
