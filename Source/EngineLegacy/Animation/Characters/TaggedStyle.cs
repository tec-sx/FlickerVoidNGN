using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Animation.Characters;

/// <summary>The locomotion style a character walks in while it holds the tag (<c>Status.Drunk</c>), whatever its own.</summary>
public sealed class TaggedStyle
{
    public Tag Tag { get; set; }

    public StyleChoice Style { get; set; } = new();
}
