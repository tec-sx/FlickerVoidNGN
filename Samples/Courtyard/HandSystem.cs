using System;
using System.Numerics;
using Straylight.Extensions.Props;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Input;
using Straylight.Framework.Physics;
using Straylight.Kits.Handling;

namespace Straylight.Samples.Courtyard;

/// <summary>
/// The player's hands in the yard: a click sends the player to the thing pointed at, who takes it, or sits down on a seat; the next puts it where it is pointed or
/// throws it there, and until then the pointer shows where that would be. What befalls the props is told in the console.
/// </summary>
public sealed class HandSystem : GameSystem
{
    // In metres: from how near the player takes a thing.
    private const float Near = 0.9f;

    private readonly Game _game;
    private readonly PropTable _props;
    private readonly Hands _hands;
    private Entity _goal;

    public HandSystem(Game game, PropTable props, Hands hands)
        : base("hands")
    {
        _game = game;
        _props = props;
        _hands = hands;
    }

    /// <summary>The player is on the way to something to take.</summary>
    public bool HasGoal
    {
        get
        {
            return !_goal.IsNone;
        }
    }

    /// <summary>What a click at the point of the entity does; false for nothing.</summary>
    public bool Take(Entity pointed, Vector3 point)
    {
        _goal = Entity.None;
        Entity player = _game.Player;
        if (!_hands.GetHeld(player).IsNone)
        {
            return _hands.PutAt(player, point) || _hands.Throw(player, point) || _hands.PutDown(player);
        }

        Entity prop = _props.FindProp(pointed);
        if (!prop.IsNone && _hands.SitOn(player, prop))
        {
            return true;
        }

        if (prop.IsNone || (!_hands.CanCarry(prop) && !_hands.CanDrag(prop)))
        {
            return false;
        }

        if (!TryTake(player, prop))
        {
            _goal = prop;
            Vector3 place = _game.Transforms.GetWorldPosition(prop);
            _game.Navigation.Movers.MoveTo(player, place, false, Near);
        }

        return true;
    }

    public override void Update(in FrameTime time)
    {
        Entity player = _game.Player;
        if (!player.IsNone && _game.Input is not null)
        {
            Follow(player);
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

    // Goes on to what was clicked, and aims what is held where the pointer is.
    private void Follow(Entity player)
    {
        if (!_goal.IsNone && (!_props.Has(_goal) || TryTake(player, _goal)))
        {
            _goal = Entity.None;
        }

        Pointer pointer = _game.Input!.Pointer;
        if (!_hands.GetHeld(player).IsNone && !pointer.Hovered.IsNone)
        {
            RayHit hit = pointer.HoverHit;
            _hands.Aim(player, hit.Point);
        }
        else
        {
            _hands.StopAiming(player);
        }
    }

    private bool TryTake(Entity player, Entity prop)
    {
        return _hands.PickUp(player, prop) || _hands.Drag(player, prop);
    }
}
