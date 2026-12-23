using System;
using System.Globalization;
using Straylight.Extensions.Vehicles;
using Straylight.Framework;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Kits.Driving;

namespace Straylight.Samples.Courtyard;

/// <summary>
/// The player's rides in the yard: a click on a vehicle sends the player to it, and from then until they are out again their own wandering
/// waits. Who gets in and out is told in the console.
/// </summary>
public sealed class RideSystem : GameSystem
{
    private readonly CourtyardKit _kit;
    private readonly Game _game;
    private readonly VehicleTable _vehicles;
    private readonly BoardingTable _boardings;

    public RideSystem(CourtyardKit kit, VehicleTable vehicles, BoardingTable boardings)
        : base("rides")
    {
        _kit = kit;
        _game = kit.Game;
        _vehicles = vehicles;
        _boardings = boardings;
    }

    /// <summary>Sends the player to the vehicle the entity is or is a part of; false when it is none or can't be got into.</summary>
    public bool Take(Entity pointed)
    {
        Entity vehicle = _vehicles.FindVehicle(pointed);
        return !vehicle.IsNone && _boardings.Enter(_game.Player, vehicle, -1, false);
    }

    public override void Update(in FrameTime time)
    {
        HoldWalker(_game.Player);
        ReadOnlySpan<VehicleEvent> events = _game.Events.Get<VehicleEvent>().AsSpan();
        for (int i = 0; i < events.Length; i++)
        {
            VehicleEvent told = events[i];
            string what;
            switch (told.Type)
            {
                case VehicleEventType.Entered:
                    what = " gets into the ";
                    break;
                case VehicleEventType.Left:
                    what = " gets out of the ";
                    break;
                default:
                    continue;
            }

            string who = _game.Names.GetName(told.Who).PadRight(5);
            string speed = (_vehicles.GetSpeed(told.Vehicle) * 3.6f).ToString("0", CultureInfo.InvariantCulture);
            ReportSystem.Print(in time, who + what + _game.Names.GetName(told.Vehicle) + " at " + speed + " km/h");
        }
    }

    // The keeper's own walks and a ride, or the way to a thing to take, would each send them somewhere else.
    private void HoldWalker(Entity player)
    {
        if (player.IsNone || !_kit.Walkers.Has(player))
        {
            return;
        }

        BehaviourManager behaviour = _game.Behaviour;
        bool rides = _boardings.GetState(player) != BoardingStateType.None || (_kit.Hands is not null && _kit.Hands.HasGoal);
        bool walks = behaviour.Has(player);
        if (rides && walks)
        {
            behaviour.Remove(player);
        }
        else if (!rides && !walks)
        {
            Walker walker = _kit.Walkers.Get(player);
            behaviour.Add(player, _kit.Tree);
            behaviour.SetValue(player, _kit.GatherKey, BehaviourValue.From(walker.Gather));
        }
    }
}
