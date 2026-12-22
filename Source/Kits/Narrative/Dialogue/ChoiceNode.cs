using System.Text.Json.Serialization;
using Straylight.Framework.Flow;

namespace Straylight.Kits.Dialogue;

/// <summary>
/// The flow node <c>choice</c>: the player picks one of at most three options, each its own output (<c>first</c>, <c>second</c>,
/// <c>third</c>), its effects applied as it is taken. With no option that can be taken the conversation ends.
/// </summary>
public sealed class ChoiceNode : FlowNode
{
    public const int MaxOptions = 3;

    public static readonly string[] Outputs = new string[] { "first", "second", "third" };

    public ChoiceOption[] Options = System.Array.Empty<ChoiceOption>();

    [JsonIgnore]
    internal Conversations? Conversations;

    public override void Enter(FlowRun run)
    {
        if (Conversations is not null)
        {
            Conversations.ShowChoices(run, this);
        }
    }

    public override FlowStatusType Update(FlowRun run, float seconds)
    {
        if (Conversations is null)
        {
            return FlowStatusType.Done;
        }

        int chosen = Conversations.TakeChosen(run, this);
        if (chosen < 0)
        {
            return FlowStatusType.Waiting;
        }

        Options[chosen].Effects.Apply(run.Context);
        run.Continue(this, chosen);
        return FlowStatusType.Done;
    }

    public override void Resume(FlowRun run)
    {
        Enter(run);
    }
}
