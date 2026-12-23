using System;
using System.Globalization;
using System.Numerics;
using Straylight.Extensions.Debug;
using Straylight.Extensions.Senses;
using Straylight.Extensions.Senses.Awareness;
using Straylight.Framework;
using Straylight.Framework.Entities;

namespace Straylight.Samples.Courtyard;

/// <summary>
/// The night watch of <c>--watch</c>: on a night with no moon the player walks past a keeper, first through the dark and then under
/// a lamp. It fails unless the keeper made nothing of the player in the dark and was sure of it in the light.
/// </summary>
public static class WatchRun
{
    public const string ScenePath = "Scenes/Watch.slscene";

    // The lamp stands at 3 and reaches 5 metres: left of this the player walks in the dark.
    private const float LampEdge = -1.5f;

    private static readonly Vector3 Goal = new Vector3(6, 0, -1);

    public static int Play(Game game)
    {
        Entity keeper = game.Names.Find(new EntityId(5));
        Entity player = game.Names.Find(new EntityId(6));
        SensesExtension senses = game.Modules.Get<SensesExtension>();
        AwarenessTable awareness = senses.Awareness;
        TimeSpan nextLine = TimeSpan.FromSeconds(1);
        OpenLines(game);
        game.Navigation.Movers.MoveTo(player, Goal, false);
        TimeSpan step = TimeSpan.FromSeconds(1.0 / 60);
        AwarenessType dark = AwarenessType.None;
        AwarenessType lit = AwarenessType.None;
        while (true)
        {
            if (game.Engine.Time.IsManual)
            {
                game.Engine.Time.Advance(step);
            }

            if (!game.RunFrame())
            {
                break;
            }

            AwarenessType stage = awareness.GetStage(keeper, player);
            Vector3 place = game.Transforms.GetWorldPosition(player);
            if (game.Engine.Time.Total >= nextLine && place.X < Goal.X - 0.1f)
            {
                nextLine += TimeSpan.FromSeconds(1);
                float light = senses.Subjects.SampleLight(place + new Vector3(0, game.Navigation.Perception.GetHeight(player), 0));
                Console.WriteLine("          Ada at " + place.X.ToString("0.00", CultureInfo.InvariantCulture) + " in light " + light.ToString("0.00", CultureInfo.InvariantCulture) + ", Bram " + stage);
            }

            if (place.X < LampEdge)
            {
                dark = Higher(dark, stage);
            }
            else
            {
                lit = Higher(lit, stage);
            }
        }

        Console.WriteLine();
        Console.WriteLine("In the dark the keeper's awareness of the player came to " + dark + ", in the lamp's light to " + lit + ".");
        if (dark == AwarenessType.None && lit == AwarenessType.Sure)
        {
            return 0;
        }

        Console.Error.WriteLine("The keeper should notice nothing in the dark and be sure in the light.");
        return 1;
    }

    // With --debug the page shows what the keeper sees, hears and has in mind.
    private static void OpenLines(Game game)
    {
        DebugInterface page = game.Modules.Get<DebugExtension>().Page!;
        for (int i = 0; i < page.Windows.Count; i++)
        {
            DebugWindow window = page.Windows[i];
            window.IsOpen |= window is LinesWindow;
        }
    }

    private static AwarenessType Higher(AwarenessType one, AwarenessType other)
    {
        if (other > one)
        {
            return other;
        }

        return one;
    }
}
