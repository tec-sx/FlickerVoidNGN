using System.Collections.Generic;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Rules;

/// <summary>A data file that describes a kind of thing (an item, a quest, an interactable). Its identity is a tag. Kits derive their kinds.</summary>
public abstract class Definition
{
    public Tag Id;
    public LocalizedText Name;
    public LocalizedText Description;
    public string? Icon;

    /// <summary>The file it was read from, for what is told of it.</summary>
    internal string File = string.Empty;

    /// <summary>
    /// Called once its load's references were found: work out what it derives from its fields and what they name, and tell what is
    /// wrong in it (<see cref="DefinitionLibrary.Tell"/>).
    /// </summary>
    public virtual void OnLoaded(DefinitionLibrary library)
    {
    }

    /// <summary>The kind of definition the editor tries it on, such as a person's sheet; empty when it does nothing to numbers.</summary>
    public virtual string GetStandInKind()
    {
        return string.Empty;
    }

    /// <summary>
    /// Adds what it does to the stand-in's numbers, worked out from its fields as they are now, which may be being edited: its own
    /// references are not found yet (<see cref="DefinitionLibrary.Find"/>).
    /// </summary>
    public virtual void Preview(DefinitionLibrary library, Definition standIn, List<PreviewLine> into)
    {
    }
}
