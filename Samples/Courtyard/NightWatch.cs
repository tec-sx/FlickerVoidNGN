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
/// The night watch of <c>--night</c>: on a night with no moon the player walks past a keeper, first through the dark and then under
/// a lamp. It fails unless the keeper made nothing of the player in the dark and was sure of it in the light.
/// </summary>
public sealed class NightWatch : GameSystem
{
    public const string ScenePath = "Scenes/Watch.slscene";

    // The lamp stands at 3 and reaches 5 metres: left of this the player walks in the dark.
    private const float LampEdge = -1.5f;

    private static readonly Vector3 Goal = new Vector3(6, 0, -1);

    private readonly Game _game;
    private readonly SensesExtension _senses;
    private readonly Entity _keeper;
    private readonly Entity _player;
    private AwarenessType _dark = AwarenessType.None;
    private AwarenessType _lit = AwarenessType.None;
    private float _nextLine = 1;

    public NightWatch(Game game)
        : base("night")
    {
        _game = game;
        _senses = game.Modules.Get<SensesExtension>();
        _keeper = game.Names.Find(new EntityId(5));
        _player = game.Names.Find(new EntityId(6));
        game.Navigation.Movers.MoveTo(_player, Goal, false);
        OpenLines(game);
    }

    public override void Update(in FrameTime time)
    {
        AwarenessType stage = _senses.Awareness.GetStage(_keeper, _player);
        Vector3 place = _game.Transforms.GetWorldPosition(_player);
        if (time.Total >= _nextLine && place.X < Goal.X - 0.1f)
        {
            _nextLine++;
            float light = _senses.Subjects.SampleLight(place + new Vector3(0, _game.Navigation.Perception.GetHeight(_player), 0));
            Console.WriteLine("          Ada at " + place.X.ToString("0.00", CultureInfo.InvariantCulture) + " in light " + light.ToString("0.00", CultureInfo.InvariantCulture) + ", Bram " + stage);
        }

        if (place.X < LampEdge)
        {
            _dark = Higher(_dark, stage);
        }
        else
        {
            _lit = Higher(_lit, stage);
        }
    }

    /// <summary>Tells what the keeper came to know; false when it is not as it should be.</summary>
    public bool PrintEnd()
    {
        Console.WriteLine();
        Console.WriteLine("In the dark the keeper's awareness of the player came to " + _dark + ", in the lamp's light to " + _lit + ".");
        if (_dark == AwarenessType.None && _lit == AwarenessType.Sure)
        {
            return true;
        }

        Console.Error.WriteLine("The keeper should notice nothing in the dark and be sure in the light.");
        return false;
    }

    // Once the debug page is shown (F1) it draws what the keeper sees, hears and has in mind.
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
