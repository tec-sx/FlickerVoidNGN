using System.Collections.Generic;
using Straylight.Engine.Managers.Sound;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Presentation.Music.Arrangement;

/// <summary>
/// A shot layer: one sound placed in blocks on the grid. Triggered by its name (or a tag below it), it queues its next block after
/// the playhead in the cue heard, which plays when the music reaches it; a cue change drops it, and triggers while one is queued
/// are ignored. Without a tempo its blocks are hours of the day (bar 1 is midnight).
/// </summary>
public sealed class MusicShot
{
    public Tag Name;
    public string Sound;

    /// <summary>The bars its blocks start on, counted from 1.</summary>
    public readonly List<double> Blocks = new List<double>();
    public float Gain = 1;

    /// <summary>The bus it is mixed on; none for the arrangement's own.</summary>
    public AudioBusType? Bus;

    public MusicShot(Tag name, string sound)
    {
        Name = name;
        Sound = sound;
    }
}
