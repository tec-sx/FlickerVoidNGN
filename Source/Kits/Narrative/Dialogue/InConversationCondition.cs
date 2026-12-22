using Straylight.Framework.Rules;

namespace Straylight.Kits.Dialogue;

/// <summary>The condition <c>inConversation</c>: a conversation is going on (with the target, given <c>"withTarget": true</c>).</summary>
public sealed class InConversationCondition : Condition
{
    public bool WithTarget;

    private readonly Conversations _conversations;

    public InConversationCondition(Conversations conversations)
    {
        _conversations = conversations;
    }

    public override bool Evaluate(in RuleContext context)
    {
        if (!_conversations.IsActive)
        {
            return false;
        }

        if (WithTarget)
        {
            return _conversations.Owner == context.Target;
        }

        return true;
    }
}
