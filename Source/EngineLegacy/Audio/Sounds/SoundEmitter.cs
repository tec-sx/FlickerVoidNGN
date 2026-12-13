using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Audio.Sounds;

/// <summary>Plays a sound on its entity while the entity is active, such as a lamp's hum or a street's ambience.</summary>
public struct SoundEmitter
{
    public SoundEmitter()
    {
    }

    /// <summary>The <c>sound</c> data asset to play, usually a looping one.</summary>
    [ContentFile(".fvsound", ".fvdata", DataType = "sound")]
    public string Sound { get; set; } = string.Empty;
}
