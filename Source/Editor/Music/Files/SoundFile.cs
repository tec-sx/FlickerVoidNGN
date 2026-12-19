using System;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

using Straylight.Editor.Core.Inspector;
using Straylight.Engine.Managers.Sound;

namespace Straylight.Editor.Music.Files;

/// <summary>
/// A sound as the editor reads and writes a <c>.slsound</c> file, the fields the Framework's audio reads (its clips, one picked each
/// play, how loud and at what pitch within a spread, its bus, whether it sounds from a place, how far it carries, whether walls dull
/// it) and the music editor's group, which the game skips.
/// </summary>
public sealed class SoundFile
{
    public const string Extension = ".slsound";

    /// <summary>The variations, <c>.wav</c> or <c>.ogg</c> files in the content folder.</summary>
    [ContentFile(".wav", ".ogg")]
    public string[] Clips { get; set; } = Array.Empty<string>();

    public AudioBusType Bus { get; set; } = AudioBusType.Effects;

    public float Volume { get; set; } = 1;

    /// <summary>How far each play's volume may fall below <see cref="Volume"/>, as a share of it.</summary>
    [Range(0d, 1d)]
    public float VolumeSpread { get; set; }

    public float Pitch { get; set; } = 1;

    /// <summary>How far each play's pitch may lie above or below <see cref="Pitch"/>, as a share of it.</summary>
    [Range(0d, 1d)]
    public float PitchSpread { get; set; }

    /// <summary>Whether it is heard from where it plays, turned and faded with distance; otherwise as it is, in both ears.</summary>
    public bool Spatial { get; set; } = true;

    /// <summary>Within this many metres it is at full volume.</summary>
    public float Near { get; set; } = 1;

    /// <summary>At this many metres it is gone.</summary>
    public float Range { get; set; } = 20;

    public bool Loops { get; set; }

    /// <summary>Whether what stands between it and the listener (static bodies) dulls and lowers it.</summary>
    [JsonPropertyName("occluded")]
    public bool IsOccluded { get; set; }

    /// <summary>The shortest time in seconds between two plays; a play sooner than that is dropped.</summary>
    public float Throttle { get; set; }

    /// <summary>The group of sounds it belongs to (a tag under <c>Sound</c>), from which a music layer of that group picks its clips; none for none.</summary>
    public string? Group { get; set; }
}
