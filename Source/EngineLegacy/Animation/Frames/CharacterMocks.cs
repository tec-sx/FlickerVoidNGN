using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Animation.Frames;

/// <summary>
/// What a tool holds on a character over the game, such as the setup editor's dock: parameters at a value against their bindings and
/// what the game sets, and tags held on top of the game's.
/// </summary>
internal sealed class CharacterMocks
{
    public Dictionary<string, float> Parameters { get; } = new(StringComparer.Ordinal);

    public List<Tag> Tags { get; } = [];

    /// <summary>The tags the game gave last, to which the held tags were added.</summary>
    public List<Tag> Merged { get; } = [];

    public bool IsEmpty => Parameters.Count == 0 && Tags.Count == 0;
}
