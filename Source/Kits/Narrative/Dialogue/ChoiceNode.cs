using System;
using System.Text.Json.Serialization;
using Straylight.Framework.Flow;

namespace Straylight.Kits.Dialogue;

/// <summary>
/// The flow node <c>choice</c>: the player picks one of at most three options, each its own output (<c>first</c>, <c>second</c>,
/// <c>third</c>), its effects applied as it is taken. One whose check fails goes on at its failed output (<c>firstFailed</c> and so on),
/// or, with nothing linked there, at its own. With no option that can be taken the conversation ends.
/// </summary>
public sealed class ChoiceNode : FlowNode
{
    public const int MaxOptions = 3;

    public static readonly string[] Outputs = new string[] { "first", "second", "third", "firstFailed", "secondFailed", "thirdFailed" };

    public ChoiceOption[] Options = Array.Empty<ChoiceOption>();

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

        int output = chosen;
        if (!Conversations.Take(run, Options[chosen]) && IsLinked(run, MaxOptions + chosen))
        {
            output = MaxOptions + chosen;
        }

        run.Continue(this, output);
        return FlowStatusType.Done;
    }

    public override void Resume(FlowRun run)
    {
        Enter(run);
    }

    private bool IsLinked(FlowRun run, int output)
    {
        ReadOnlySpan<FlowLink> links = run.Graph.GetLinks(Index);
        for (int i = 0; i < links.Length; i++)
        {
            if (links[i].Output == output)
            {
                return true;
            }
        }

        return false;
    }
}
