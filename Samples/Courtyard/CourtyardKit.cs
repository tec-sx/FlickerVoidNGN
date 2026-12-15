using System.IO;
using System.Text.Json;
using Straylight.Framework;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Framework.Flow;
using Straylight.Framework.Rules;

namespace Straylight.Samples.Courtyard;

/// <summary>
/// A small kit, as the contract asks: it declares a component kind (<c>walker</c>), a task (<c>walkTo</c>), a flow node
/// (<c>ring</c>) and a system, each to the part that owns that kind of thing, and keeps its walkers in its own table.
/// </summary>
public sealed class CourtyardKit : Kit
{
    public const string TreePath = "Trees/Keeper.fvstates";

    public readonly ComponentTable<Walker> Walkers = new ComponentTable<Walker>();

    public Game Game = null!;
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
        game.Behaviour.Tasks.Register("walkTo", ReadWalkTo);
        game.Flow.Nodes.Register("ring", ReadRing);
        game.Frame.Add(FramePhaseType.Presentation, new ReportSystem(game));
        GatherKey = game.Tags.Declare("Keeper.Gather");
        GoalKey = game.Tags.Declare("Keeper.Goal");
        RandomStream = game.Tags.Declare("Random.Courtyard");
    }

    public override void Start(Game game)
    {
        Tree = game.Behaviour.LoadTree(TreePath);
    }

    private BehaviourTask ReadWalkTo(JsonElement data)
    {
        string? to = data.GetProperty("to").GetString();
        if (to != "around" && to != "target")
        {
            throw new InvalidDataException("A walkTo task goes to \"around\" or \"target\".");
        }

        return new WalkToTask(this, to == "target");
    }

    private FlowNode ReadRing(JsonElement data)
    {
        string signal = data.GetProperty("signal").GetString() ?? string.Empty;
        Tag tag = Game.Tags.Get(signal);
        return new RingNode(this, tag);
    }
}
