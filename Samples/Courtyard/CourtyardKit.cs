using System.IO;
using System.Text.Json;
using Straylight.Framework;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Framework.Flow;
using Straylight.Framework.Rules;

namespace Straylight.Samples.Courtyard;

/// <summary>
/// A small kit, as the module contract asks: it declares a component kind (<c>walker</c>), a task (<c>pickPoint</c>), a flow node
/// (<c>ring</c>) and a system, each to the part that owns that kind of thing, and keeps its walkers in its own table. Its keepers
/// walk by the Navigation part's <c>moveTo</c>, round what stands in the courtyard, and bow to the bell by the Animation part's
/// <c>playTimeline</c>. Where the game reads input it adds the player's hand (<see cref="ControlSystem"/>): pointing at what is in the
/// yard, and quitting; and its interface (<see cref="CourtyardInterface"/>): notes, a keeper on a stage and a marker over the bell.
/// </summary>
public sealed class CourtyardKit : GameModule
{
    public const string TreePath = "Trees/Keeper.slstates";

    public readonly ComponentTable<Walker> Walkers = new ComponentTable<Walker>();

    public Game Game = null!;
    public ReportSystem Report = null!;

    /// <summary>The kit's interface; null where the game has none.</summary>
    public CourtyardInterface? Interface;
    public StateTree Tree = null!;
    public Tag GatherKey;
    public Tag GoalKey;
    public Tag RandomStream;

    public override string Name
    {
        get
        {
            return "Courtyard";
        }
    }

    public override void Load(Game game)
    {
        Game = game;
        game.Components.Register(new WalkerKind(this));
        game.Behaviour.Tasks.Register("pickPoint", ReadPickPoint);
        game.Flow.Nodes.Register("ring", ReadRing);
        Report = new ReportSystem(this);
        game.Frame.Add(FramePhaseType.Presentation, Report);
        if (game.Input is not null)
        {
            game.Frame.Add(FramePhaseType.Logic, new ControlSystem(game, game.Input));
        }

        GatherKey = game.Tags.Declare("Keeper.Gather");
        GoalKey = game.Tags.Declare("Keeper.Goal");
        RandomStream = game.Tags.Declare("Random.Courtyard");
    }

    public override void Start(Game game)
    {
        Tree = game.Behaviour.LoadTree(TreePath);
        if (game.UI is not null)
        {
            Interface = new CourtyardInterface(game, game.UI);
            game.Frame.Add(FramePhaseType.Interface, Interface);
        }
    }

    private PickPointTask ReadPickPoint(JsonElement data)
    {
        return new PickPointTask(this);
    }

    private FlowNode ReadRing(JsonElement data)
    {
        string signal = data.GetProperty("signal").GetString() ?? string.Empty;
        Tag tag = Game.Tags.Get(signal);
        return new RingNode(this, tag);
    }
}
