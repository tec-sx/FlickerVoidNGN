using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Interaction.Interactables;

/// <summary>An offer of the focused thing as a prompt shows it: its input, action, text, gesture, whether it can be done now, what it needs, and how far along it is.</summary>
public struct OfferView
{
    public int Index;
    public Tag Input;
    public Tag Action;
    public LocalizedText Display;
    public GestureType Gesture;
    public bool CanDo;
    public bool InReach;
    public LocalizedText Needs;

    /// <summary>The check rolled as it is done, whose odds a prompt may show; none for most.</summary>
    public Tag Check;

    public float Progress;
}
