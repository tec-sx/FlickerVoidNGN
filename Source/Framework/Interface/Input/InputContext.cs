using System.Collections.Generic;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Interface.Input;

/// <summary>A situation of the game, such as a menu or a conversation, and the actions read while it is the innermost one held.</summary>
public sealed class InputContext
{
    public readonly Tag Context;
    public readonly List<Tag> Actions;

    public InputContext(Tag context)
    {
        Context = context;
        Actions = new List<Tag>();
    }

    public InputContext Copy()
    {
        InputContext copy = new InputContext(Context);
        copy.Actions.AddRange(Actions);
        return copy;
    }
}
