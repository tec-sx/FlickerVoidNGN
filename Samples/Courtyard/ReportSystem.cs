using System;
using System.Globalization;
using Straylight.Framework;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Gameplay.Physics;
using Straylight.Framework.Rules;

namespace Straylight.Samples.Courtyard;

/// <summary>
/// Prints what happened this frame, with the game's time: each walker entering a state, coming into or leaving an area, and bodies
/// meeting faster than a metre a second. Who left an area by going with a loaded save is not told.
/// </summary>
public sealed class ReportSystem : GameSystem
{
    private const float HardSpeed = 1;

    private readonly Game _game;

    public ReportSystem(Game game)
        : base("report")
    {
        _game = game;
    }

    public override void Update(in FrameTime time)
    {
        ReadOnlySpan<BehaviourEvent> events = _game.Behaviour.Events;
        for (int i = 0; i < events.Length; i++)
        {
            BehaviourEvent change = events[i];
            if (change.Type != BehaviourEventType.Entered)
            {
                continue;
            }

            string name = _game.Names.GetName(change.Agent);
            string state = _game.Tags.GetName(change.State);
            Print(time, name.PadRight(5) + " " + state);
        }

        TriggerTable triggers = _game.Physics.Triggers;
        ReadOnlySpan<TriggerEvent> entered = triggers.Entered;
        for (int i = 0; i < entered.Length; i++)
        {
            Print(time, _game.Names.GetName(entered[i].Other).PadRight(5) + " comes into " + _game.Tags.GetName(entered[i].Kind));
        }

        ReadOnlySpan<TriggerEvent> left = triggers.Left;
        for (int i = 0; i < left.Length; i++)
        {
            if (!_game.Entities.IsAlive(left[i].Other))
            {
                continue;
            }

            Print(time, _game.Names.GetName(left[i].Other).PadRight(5) + " leaves " + _game.Tags.GetName(left[i].Kind));
        }

        ReadOnlySpan<ContactEvent> contacts = _game.Physics.Contacts;
        for (int i = 0; i < contacts.Length; i++)
        {
            ContactEvent contact = contacts[i];
            if (!contact.Began || contact.Speed < HardSpeed)
            {
                continue;
            }

            string speed = contact.Speed.ToString("0.0", CultureInfo.InvariantCulture);
            Print(time, _game.Names.GetName(contact.B).PadRight(5) + " meets " + _game.Names.GetName(contact.A) + " at " + speed + " m/s");
        }
    }

    private static void Print(in FrameTime time, string text)
    {
        string seconds = time.Total.ToString("0.00", CultureInfo.InvariantCulture);
        Console.WriteLine(seconds.PadLeft(6) + " s  " + text);
    }
}
