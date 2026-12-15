using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>Plays a clip, model take or blend space into the lane's scope, cross-fading in from what played there.</summary>
public sealed class PlayClip : TimelineClip
{
    public string Plays = "";

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        Plays = reader.ReadString(data, "plays", Plays);
    }
}
