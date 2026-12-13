using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Animation.Timelines;

/// <summary>A name a timeline's lanes bind to, where its entity comes from when it is started, and what a target binding accepts.</summary>
public sealed class TimelineBinding
{
    public string Name { get; set; } = "";

    public TimelineBindingSource Source { get; set; } = TimelineBindingSource.Named;

    /// <summary>The scene's entity of this name, for a <see cref="TimelineBindingSource.Named"/> binding.</summary>
    public string Entity { get; set; } = "";

    /// <summary>
    /// The kind of interactable a <see cref="TimelineBindingSource.Target"/> binding takes (<c>Interactable.Door</c>), a narrower kind
    /// matching it too; none takes anything.
    /// </summary>
    public Tag Accepts { get; set; }
}
