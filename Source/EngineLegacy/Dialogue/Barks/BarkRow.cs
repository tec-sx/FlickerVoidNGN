using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Gameplay.Localization;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Dialogue.Barks;

/// <summary>One ambient line of a bark table, said only by speakers its tags and conditions fit.</summary>
public sealed class BarkRow
{
    public LocalizedText Text { get; set; } = new();

    /// <summary>Seconds the line shows.</summary>
    public float DisplayDuration { get; set; } = 3;

    /// <summary>A tag the speaker must own; none means any speaker.</summary>
    public Tag IdentityTag { get; set; }

    /// <summary>Tags the speaker and the other side of the flow must own between them.</summary>
    public List<Tag> RequiredTags { get; set; } = [];

    /// <summary>Tags neither of them may own.</summary>
    public List<Tag> BlockingTags { get; set; } = [];

    public ConditionSet Conditions { get; set; } = new();
}
