using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Audio.Music;

/// <summary>The cues a scene plays from its start: its music and its ambience; a scene without one stops both.</summary>
public struct SceneMusic
{
    public SceneMusic()
    {
    }

    /// <summary>A <c>music</c> data asset on the music bus.</summary>
    [ContentFile(".fvmusic", ".fvdata", DataType = "music", Kind = "Music")]
    public string Music { get; set; } = string.Empty;

    /// <summary>A <c>music</c> data asset on the ambience bus: an ambience, without a grid.</summary>
    [ContentFile(".fvmusic", ".fvdata", DataType = "music", Kind = "Ambience")]
    public string Ambience { get; set; } = string.Empty;
}
