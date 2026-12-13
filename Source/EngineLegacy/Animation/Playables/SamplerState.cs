namespace FlickerVoid.EngineLegacy.Animation.Playables;

/// <summary>Where one character's play of a playable is: a clip's time in seconds, and its phase from 0 to 1, the share of a clip or a blend space played.</summary>
public struct SamplerState
{
    public float Time { get; set; }

    public float Phase { get; set; }
}
