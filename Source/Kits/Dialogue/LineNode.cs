using System.Text.Json.Serialization;
using Straylight.Framework.Flow;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Dialogue;

/// <summary>
/// The flow node <c>line</c>: a speaker says a line. It waits for the player to go on, as the game is the player's pace, unless it
/// has its seconds; then it goes on by itself. No speaker means the conversation's owner.
/// </summary>
public sealed class LineNode : FlowNode
{
    public DefinitionRef<SpeakerDefinition> Speaker = new DefinitionRef<SpeakerDefinition>();
    public LocalizedText Text;

    /// <summary>Seconds the line shows before it goes on by itself; 0 waits for the player.</summary>
    [EditRange(0, 60)]
    public float Seconds;

    [JsonIgnore]
    internal Conversations? Conversations;

    public override void Enter(FlowRun run)
    {
        if (Conversations is not null)
        {
            Conversations.ShowLine(run, this);
        }
    }

    public override FlowStatusType Update(FlowRun run, float seconds)
    {
        if (Conversations is null)
        {
            return FlowStatusType.Done;
        }

        if (Seconds > 0 && run.TimeInNode >= Seconds)
        {
            return FlowStatusType.Done;
        }

        if (Conversations.TakeLineDone(run, this))
        {
            return FlowStatusType.Done;
        }

        return FlowStatusType.Waiting;
    }

    public override void Resume(FlowRun run)
    {
        Enter(run);
    }
}
