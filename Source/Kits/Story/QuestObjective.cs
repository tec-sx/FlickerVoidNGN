using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Story;

/// <summary>One step of a quest, done as the fact its id names becomes true: by its conditions, or by an effect or a flow.</summary>
public sealed class QuestObjective
{
    public Tag Id;
    public LocalizedText Text;

    /// <summary>Checked as facts change while the quest goes on; empty: only an effect or a flow does it.</summary>
    public ConditionSet DoneWhen = ConditionSet.Empty;

    /// <summary>The objective shows and is checked only while these pass; empty: always.</summary>
    public ConditionSet ShownWhen = ConditionSet.Empty;

    /// <summary>Not needed for the quest to be completed.</summary>
    public bool Optional;
}
