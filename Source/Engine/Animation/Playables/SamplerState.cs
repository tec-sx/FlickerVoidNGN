namespace FlickerVoid.Engine.Animation.Playables;

/// <summary>Where one character's play of a playable is: its time in seconds, and its phase from 0 to 1 for playables that keep one.</summary>
public struct SamplerState
{
    public float Time { get; set; }

    public float Phase { get; set; }
}
