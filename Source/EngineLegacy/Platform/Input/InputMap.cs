using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Platform.Input;

/// <summary>
/// The input actions a game reads and the keys, buttons and mouse movement that drive them, a data asset (<c>inputMap</c>), with the
/// contexts that limit which actions are read in a situation.
/// </summary>
public sealed class InputMap
{
    public List<InputActionDefinition> Actions { get; set; } = [];

    public List<InputContext> Contexts { get; set; } = [];

    /// <summary>
    /// The context read while the game holds none, such as walking about (<c>Input.Context.World</c>): only its actions are read then.
    /// None reads every action outside the contexts.
    /// </summary>
    public Tag World { get; set; }

    /// <summary>The context with the id, or null when the map has none.</summary>
    public InputContext? FindContext(Tag id)
    {
        foreach (InputContext context in Contexts)
        {
            if (context.Id == id)
            {
                return context;
            }
        }

        return null;
    }

    /// <summary>The action with the id, or null when the map has none.</summary>
    public InputActionDefinition? FindAction(Tag id)
    {
        foreach (InputActionDefinition action in Actions)
        {
            if (action.Id == id)
            {
                return action;
            }
        }

        return null;
    }

    /// <summary>
    /// The other action that the key or mouse button of <paramref name="binding"/> drives where <paramref name="action"/> is read too,
    /// so binding it to the action would drive both; none when no other action takes it there.
    /// </summary>
    public Tag FindClash(Tag action, InputBinding binding)
    {
        foreach (InputActionDefinition other in Actions)
        {
            if (other.Id == action || !Takes(other, binding) || !AreReadTogether(action, other.Id))
            {
                continue;
            }

            return other.Id;
        }

        return Tag.None;
    }

    private static bool Takes(InputActionDefinition action, InputBinding binding)
    {
        foreach (InputBinding bound in action.Bindings)
        {
            if (bound.SharesInput(binding))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a situation reads both: a context listing both, or outside the contexts when the map names no world.</summary>
    private bool AreReadTogether(Tag first, Tag second)
    {
        if (World == Tag.None)
        {
            return true;
        }

        foreach (InputContext context in Contexts)
        {
            if (context.Actions.Contains(first) && context.Actions.Contains(second))
            {
                return true;
            }
        }

        return false;
    }
}
