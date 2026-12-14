using System.ComponentModel.DataAnnotations;

using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Audio.Music;

/// <summary>A sound placed on a layer: from a bar, for a number of bars, its file repeating to fill them (its length rounded to whole bars).</summary>
public sealed class MusicClip
{
    /// <summary>A <c>.wav</c> or <c>.ogg</c> file, or a <c>sound</c> data asset, whose first file is played.</summary>
    [ContentFile(".wav", ".ogg", ".fvsound")]
    public string Sound { get; set; } = string.Empty;

    /// <summary>The bar it starts on, counted from 1.</summary>
    [Range(1, 4096)]
    public double Bar { get; set; } = 1;

    [Range(0.25, 4096)]
    public double Bars { get; set; } = 4;
}
