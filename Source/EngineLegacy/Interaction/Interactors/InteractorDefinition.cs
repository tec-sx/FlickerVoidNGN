using FlickerVoid.EngineLegacy.Gameplay.Definitions;
using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Runtime.Content;

namespace FlickerVoid.EngineLegacy.Interaction.Interactors;

/// <summary>
/// What an interactor is (its kind and the tags it shows offers' conditions), the actions it may never do, and how it traces for
/// interactables: a default mode always at the bottom of its mode stack and the modes pushed over it by tag.
/// </summary>
public sealed class InteractorDefinition : Definition, ICheckedContent
{
    /// <summary>The kind it is, such as <c>Interactor.Tag.Player</c>, matched against interactables' compatible interactors; it wins over the component's own.</summary>
    public Tag Kind { get; set; }

    /// <summary>Tags it starts with, which offers' conditions (<c>interactorTags</c>) read.</summary>
    public List<Tag> GrantedTags { get; set; } = [];

    /// <summary>Offers whose action matches one of these are never available to it.</summary>
    public List<Tag> BlockedActions { get; set; } = [];

    /// <summary>The base mode, always at the bottom of the mode stack.</summary>
    public InteractorMode? DefaultMode { get; set; }

    /// <summary>The modes that can be pushed while playing, by tag.</summary>
    public List<InteractorMode> Modes { get; set; } = [];

    /// <summary>The mode of the tag, the default one included; null when it declares none.</summary>
    public InteractorMode? FindMode(Tag tag)
    {
        if (DefaultMode is not null && DefaultMode.Tag == tag)
        {
            return DefaultMode;
        }

        foreach (InteractorMode mode in Modes)
        {
            if (mode.Tag == tag)
            {
                return mode;
            }
        }

        return null;
    }

    /// <summary>Reports the modes' problems; a definition without a default mode is fine, an interactor focused by commands.</summary>
    public void Check(ICollection<string> problems)
    {
        HashSet<Tag> seen = [];
        if (DefaultMode is not null)
        {
            CheckMode(DefaultMode, seen, problems);
        }

        foreach (InteractorMode mode in Modes)
        {
            CheckMode(mode, seen, problems);
        }
    }

    private static void CheckMode(InteractorMode mode, HashSet<Tag> seen, ICollection<string> problems)
    {
        if (!mode.Tag.IsValid)
        {
            problems.Add("A mode has no tag.");
        }
        else if (!seen.Add(mode.Tag))
        {
            problems.Add($"The mode {mode.Tag.Name} is declared more than once.");
        }

        InteractorDetection detection = mode.Detection;
        if (detection.TraceRadius < 0 || detection.TraceRange <= 0 || detection.TickInterval <= 0)
        {
            problems.Add($"The mode {mode.Tag.Name} needs a trace radius of 0 or more, and a range and tick interval above 0.");
        }

        if (detection.AlignmentAngle is < InteractorDetection.MinAlignmentAngle or > InteractorDetection.MaxAlignmentAngle)
        {
            problems.Add($"The mode {mode.Tag.Name} needs an alignment angle from 1 to 90 degrees.");
        }
    }
}
