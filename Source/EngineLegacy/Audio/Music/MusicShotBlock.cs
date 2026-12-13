namespace FlickerVoid.EngineLegacy.Audio.Music;

/// <summary>A place on a shot layer's lane where its sound may play when the shot is triggered: a bar, or an hour of the day without a tempo.</summary>
public sealed class MusicShotBlock
{
    /// <summary>The bar it starts on, counted from 1 with fractions; without a tempo, the hour of the day plus 1.</summary>
    public double Bar { get; set; } = 1;
}
