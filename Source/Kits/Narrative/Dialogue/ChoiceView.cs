using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Dialogue;

/// <summary>An option as the player sees it: its text, whether it can be taken, why not, and the option's place in its node.</summary>
public struct ChoiceView
{
    public LocalizedText Text;
    public bool IsAvailable;
    public LocalizedText Reason;

    /// <summary>The check rolled as it is taken, whose odds a view may show; none for most.</summary>
    public Tag Check;

    public int Option;
}
