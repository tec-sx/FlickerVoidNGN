using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>Plays a sound on the lane's entity as the clip starts.</summary>
public sealed class SoundClip : TimelineClip
{
    /// <summary>The <c>sound</c> data asset.</summary>
    public string Sound = "";

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        Sound = reader.ReadString(data, "sound", Sound);
    }
}
