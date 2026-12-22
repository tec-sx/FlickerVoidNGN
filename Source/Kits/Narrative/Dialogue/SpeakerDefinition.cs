using Straylight.Framework.Rules;

namespace Straylight.Kits.Dialogue;

/// <summary>
/// Someone who speaks (a <c>.slspeaker</c> file, its kind known by its extension): the name the lines show over them and their
/// portrait. Lines and participants name a speaker by its id.
/// </summary>
public sealed class SpeakerDefinition : Definition
{
    [EditFile(".png")]
    public string? Portrait;
}
