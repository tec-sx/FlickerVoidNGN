using Straylight.Extensions.Props.Files;

namespace Straylight.Editor.Core.Props;

/// <summary>What the stage takes hold of: the prop's file as edited, what of it is chosen, and how a change of the file is kept.</summary>
public interface IPropEditing
{
    PropFile File { get; }

    /// <summary>The variant whose colours are shown; empty for the prop as made.</summary>
    string Variant { get; }

    /// <summary>The number of the part chosen, or -1.</summary>
    int ChosenPart { get; }

    /// <summary>The number of the light or place chosen, or -1.</summary>
    int ChosenHelper { get; }

    void ChoosePart(int part);

    void ChooseHelper(int helper);

    /// <summary>Takes out what is chosen, with all that is on it.</summary>
    void Remove();

    /// <summary>Keeps the file as it was changed, shown at once.</summary>
    void Keep();
}
