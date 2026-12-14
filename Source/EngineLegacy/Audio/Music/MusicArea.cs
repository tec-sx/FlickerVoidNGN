using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Audio.Music;

/// <summary>Asks for music by tags while a trigger activator stands in the entity's trigger area, such as the inn's cue in its room.</summary>
public struct MusicArea
{
    public MusicArea()
    {
    }

    /// <summary>The tags asked for: they bring in the cues, layers and shots that carry them, in whichever arrangement plays.</summary>
    public List<Tag> Asks { get; set; } = [];
}
