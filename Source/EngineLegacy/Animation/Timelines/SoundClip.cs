using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Animation.Timelines;

/// <summary>Plays a sound on the lane's entity as the clip starts.</summary>
public sealed class SoundClip : TimelineClip
{
    /// <summary>The <c>sound</c> data asset.</summary>
    [ContentFile(".fvsound", ".fvdata", DataType = "sound")]
    public string Sound { get; set; } = "";
}
