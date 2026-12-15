using System;
using System.Globalization;
using Straylight.Framework;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Rules;

namespace Straylight.Samples.Courtyard;

/// <summary>Prints what the state trees did this frame: each walker entering a state, with the game's time.</summary>
public sealed class ReportSystem : GameSystem
{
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

            string seconds = time.Total.ToString("0.00", CultureInfo.InvariantCulture);
            string name = _game.Names.GetName(change.Agent);
            string state = _game.Tags.GetName(change.State);
            Console.WriteLine(seconds.PadLeft(6) + " s  " + name.PadRight(5) + " " + state);
        }
    }
}
