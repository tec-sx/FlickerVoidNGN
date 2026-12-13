using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Interaction.Prompts;

/// <summary>
/// How the interface shows interaction: the prompt's view and the layer it goes on, and the focus indicator's picture, the default
/// one and one per interactable type, a type without its own using its parent type's.
/// </summary>
public sealed class InteractionUiSettings
{
    /// <summary>The prompt's view, as the interface loads it.</summary>
    public string View { get; set; } = string.Empty;

    /// <summary>The interface layer the prompt and the modes' overlays go on, under <c>UI.Layer</c>.</summary>
    public Tag Layer { get; set; }

    public string DefaultIndicator { get; set; } = string.Empty;

    public List<FocusIndicator> Indicators { get; set; } = [];

    /// <summary>The picture for the interactable type: its own, else its nearest parent type's, else the default.</summary>
    public string ResolveIndicator(Tag type)
    {
        string name = type.Name;
        while (name.Length > 0)
        {
            foreach (FocusIndicator indicator in Indicators)
            {
                if (indicator.Type.Name == name)
                {
                    return indicator.Image;
                }
            }

            int dot = name.LastIndexOf('.');
            if (dot < 0)
            {
                break;
            }

            name = name[..dot];
        }

        return DefaultIndicator;
    }
}
