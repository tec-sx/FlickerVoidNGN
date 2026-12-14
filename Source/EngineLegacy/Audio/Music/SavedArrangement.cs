using FlickerVoid.EngineLegacy.Audio.Mixing;

namespace FlickerVoid.EngineLegacy.Audio.Music;

/// <summary>An arrangement of a bus's stack and the bar it continues from, counted from 1: the bar it had reached, or the first of the cue it was entering.</summary>
public sealed class SavedArrangement
{
    public string Arrangement { get; set; } = string.Empty;

    public AudioBusType Bus { get; set; }

    public double Bar { get; set; } = 1;
}
