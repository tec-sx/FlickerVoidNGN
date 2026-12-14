using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EditorLegacy.Core.Music;

/// <summary>A pill over the Sounds list that shows one group's sounds (none for All), with how many it holds and whether it is shown.</summary>
public sealed record GroupPill(Tag Group, string Name, int Count, bool IsSelected)
{
    public bool IsGroup => Group.IsValid;

    /// <summary>Whether it shows the mark that goes back to all sounds: on the group shown.</summary>
    public bool ShowsClose => IsGroup && IsSelected;
}
