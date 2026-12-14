using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Interaction.Interactors;

/// <summary>One way an interactor detects interactables, such as its default or a precise one while aiming, and how fast it blends into it.</summary>
public sealed class InteractorMode
{
    /// <summary>Names the mode, under <c>Interactor.Mode</c>.</summary>
    public Tag Tag { get; set; }

    public InteractorDetection Detection { get; set; } = new();

    /// <summary>Seconds the offset, radius, range and scoring take to blend into this mode; 0 snaps at once.</summary>
    public float BlendTime { get; set; }
}
