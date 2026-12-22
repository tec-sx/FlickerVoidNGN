using Straylight.Framework.Rules;

namespace Straylight.Kits.Dialogue;

/// <summary>The effect <c>talk</c>: the instigator starts the target's conversation, as a Talk offer does.</summary>
public sealed class TalkEffect : Effect
{
    private readonly Conversations _conversations;

    public TalkEffect(Conversations conversations)
    {
        _conversations = conversations;
    }

    public override void Apply(in RuleContext context)
    {
        _conversations.Start(context.Instigator, context.Target);
    }
}
