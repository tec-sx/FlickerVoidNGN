using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Interaction.Interactables;

/// <summary>The kinds of interactable the engine's own parts are: doors, call buttons and platforms.</summary>
public static class InteractableKinds
{
    public static readonly Tag Door = new("Interactable.Door");

    public static readonly Tag Button = new("Interactable.Button");

    public static readonly Tag Platform = new("Interactable.Platform");
}
