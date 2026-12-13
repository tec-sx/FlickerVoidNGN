namespace FlickerVoid.EngineLegacy.Animation.Timelines;

/// <summary>Plays a clip, model take or blend space into the lane's scope, cross-fading in from what played there.</summary>
public sealed class PlayClip : TimelineClip
{
    public string Plays { get; set; } = "";
}
