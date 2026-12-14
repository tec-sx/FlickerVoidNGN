using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Interaction.Interactables;

/// <summary>The rules of an interactable's states, and the tag (<c>Interaction.State.*</c>) its entity owns while in each.</summary>
public static class InteractableStates
{
    /// <summary>
    /// Whether an interactable may go from one state to another: never to the state it is in or out of <see cref="InteractableState.Completed"/>,
    /// into <see cref="InteractableState.Interacting"/> only when awake or paused, into <see cref="InteractableState.Paused"/> only
    /// while interacting, and into <see cref="InteractableState.Cooldown"/> or <see cref="InteractableState.Completed"/> only while
    /// interacting or awake.
    /// </summary>
    public static bool IsTransitionAllowed(InteractableState from, InteractableState to)
    {
        if (from == to || from == InteractableState.Completed)
        {
            return false;
        }

        switch (to)
        {
            case InteractableState.Interacting:
                return from is InteractableState.Awake or InteractableState.Paused;
            case InteractableState.Paused:
                return from == InteractableState.Interacting;
            case InteractableState.Cooldown:
            case InteractableState.Completed:
                return from is InteractableState.Interacting or InteractableState.Awake;
            default:
                return true;
        }
    }

    public static Tag ToTag(InteractableState state)
    {
        string name = state.ToString();
        return new Tag("Interaction.State." + name);
    }
}
