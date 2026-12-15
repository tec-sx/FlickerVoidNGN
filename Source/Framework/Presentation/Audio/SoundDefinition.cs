using Straylight.Engine.Managers.Sound;

namespace Straylight.Framework.Presentation.Audio;

/// <summary>
/// A sound as data, read from a <c>.slsound</c> file: its clips, one picked each play and never the same twice running, how loud
/// and at what pitch within a spread, its bus, and whether it sounds from a place in the world, how far it carries and whether walls
/// dull it. One sound is shared by everything that plays it.
/// </summary>
public sealed class SoundDefinition
{
    public const string Extension = ".slsound";

    /// <summary>The file it was read from, or the sound file a flat sound was made for.</summary>
    public string Path = "";
    public SoundClip[] Clips = System.Array.Empty<SoundClip>();
    public AudioBusType Bus = AudioBusType.Effects;
    public float Volume = 1;

    /// <summary>How far each play's volume may fall below <see cref="Volume"/>, as a share of it.</summary>
    public float VolumeSpread;
    public float Pitch = 1;

    /// <summary>How far each play's pitch may lie above or below <see cref="Pitch"/>, as a share of it.</summary>
    public float PitchSpread;

    /// <summary>Whether it is heard from where it plays, turned and faded with distance; otherwise as it is, in both ears.</summary>
    public bool Spatial = true;

    /// <summary>Within this many metres it is at full volume.</summary>
    public float Near = 1;

    /// <summary>At this many metres it is gone.</summary>
    public float Range = 20;
    public bool Loops;

    /// <summary>Whether what stands between it and the listener (static bodies) dulls and lowers it.</summary>
    public bool IsOccluded;

    /// <summary>The shortest time in seconds between two plays; a play sooner than that is dropped.</summary>
    public float Throttle;

    internal int LastClip = -1;
    internal double LastPlayed = double.NegativeInfinity;
}
