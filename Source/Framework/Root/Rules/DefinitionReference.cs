namespace Straylight.Framework.Rules;

/// <summary>A field naming another definition by its id, found once every file was read; see <see cref="DefinitionRef{T}"/>.</summary>
public abstract class DefinitionReference
{
    /// <summary>The id written in the file; none for an empty reference.</summary>
    public Tag Id;

    /// <summary>The file that names it, for what is told of it.</summary>
    internal string File = string.Empty;

    /// <summary>Finds the definition of the id; false when there is none of the kind.</summary>
    internal abstract bool Resolve(DefinitionLibrary library);
}
