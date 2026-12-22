namespace Straylight.Kits.Interaction.Interactors;

/// <summary>How an interactor finds what it looks at: what the pointer is over, the nearest thing in front of it, or only what a script names.</summary>
public enum FocusModeType : byte
{
    Pointer,
    Nearest,
    Script,
}
