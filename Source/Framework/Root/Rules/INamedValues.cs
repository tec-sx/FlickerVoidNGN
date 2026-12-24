using System.Collections.Generic;

namespace Straylight.Framework.Rules;

/// <summary>What reads a value written as a name out of those the game knows, a tag or a definition's id, which an editor lists to pick from.</summary>
public interface INamedValues
{
    void AddNames(List<string> into);

    /// <summary>What a person reads for the id: the name of the definition that has it, else the tag's own.</summary>
    string GetTitle(Tag id);
}
