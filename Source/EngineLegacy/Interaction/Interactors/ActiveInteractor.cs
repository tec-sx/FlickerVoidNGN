using Arch.Core;

using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Interaction.Interactors;

/// <summary>
/// An interactor while the game plays: its loaded definition, its state and why it is suppressed, its mode stack and the detection it
/// traces with now (blending into the top mode's), whether it traces, and the offers it was last shown.
/// </summary>
public sealed class ActiveInteractor
{
    /// <summary>Null for an interactor without a definition, which is focused by commands and never traces.</summary>
    public InteractorDefinition? Definition { get; set; }

    public Tag Kind { get; set; }

    public InteractorState State { get; set; }

    /// <summary>Why it is suppressed (<c>Interaction.Suppression.*</c>); it is suppressed while any reason is held.</summary>
    public List<Tag> Suppressions { get; } = [];

    public List<Tag> BlockedActions { get; } = [];

    /// <summary>The tags it was granted (its definition's and <see cref="InteractionSystem.GrantTag"/>'s), which it owns.</summary>
    public List<Tag> GrantedTags { get; } = [];

    public List<InteractorModeEntry> Modes { get; } = [];

    public InteractorMode? ActiveMode { get; set; }

    public InteractorDetection Detection { get; set; } = new();

    public InteractorDetection BlendFrom { get; set; } = new();

    public InteractorDetection BlendTarget { get; set; } = new();

    public float BlendElapsed { get; set; }

    public float BlendDuration { get; set; }

    public uint NextPushOrder { get; set; }

    public bool Tracing { get; set; }

    /// <summary>Seconds since it last traced.</summary>
    public float SinceTrace { get; set; } = float.MaxValue;

    /// <summary>The entities its trace passes through: its own and its <see cref="Interactor.Ignored"/>.</summary>
    public List<Entity> Ignored { get; } = [];

    public IReadOnlyList<OfferView> Offers { get; set; } = [];
}
