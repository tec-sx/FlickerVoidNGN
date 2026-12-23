using System;
using System.Numerics;
using Straylight.Extensions.Props;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Kits.Handling;

namespace Straylight.Samples.Courtyard;

/// <summary>
/// The player's hands in the yard: a click takes the crate or the pot within reach, and the next puts it where it is pointed or throws it
/// there. Where nobody clicks, the player takes the first thing they come by. What befalls the props is told in the console.
/// </summary>
public sealed class HandSystem : GameSystem
{
    private readonly Game _game;
    private readonly PropTable _props;
    private readonly Hands _hands;
    private bool _hasTaken;

    public HandSystem(Game game, PropTable props, Hands hands)
        : base("hands")
    {
        _game = game;
        _props = props;
        _hands = hands;
    }

    /// <summary>What a click at the point of the entity does; false for nothing.</summary>
    public bool Take(Entity pointed, Vector3 point)
    {
        Entity player = _game.Player;
        if (!_hands.GetHeld(player).IsNone)
        {
            return _hands.PutAt(player, point) || _hands.Throw(player, point);
        }

        Entity prop = _props.FindProp(pointed);
        return !prop.IsNone && (_hands.PickUp(player, prop) || _hands.Drag(player, prop));
    }

    public override void Update(in FrameTime time)
    {
        ReadOnlySpan<Entity> props = _props.Entities;
        for (int i = 0; i < props.Length && _game.Input is null && !_hasTaken && !_game.Player.IsNone; i++)
        {
            _hasTaken = _hands.PickUp(_game.Player, props[i]);
        }

        ReadOnlySpan<PropEvent> events = _game.Events.Get<PropEvent>().AsSpan();
        for (int i = 0; i < events.Length; i++)
        {
            string who = string.Empty;
            if (!events[i].Who.IsNone)
            {
                who = " by " + _game.Names.GetName(events[i].Who);
            }

            ReportSystem.Print(in time, _game.Names.GetName(events[i].Prop).PadRight(5) + " " + events[i].Type.ToString().ToLowerInvariant() + who);
        }
    }
}
