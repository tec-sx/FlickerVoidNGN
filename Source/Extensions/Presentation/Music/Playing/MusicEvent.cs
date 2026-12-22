using Straylight.Engine.Managers.Sound;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Presentation.Music.Playing;

/// <summary>
/// Something the music did, on the bus it is heard on: a cue queued or started, a marker passed, a beat, a shot queued, started,
/// ended or dropped. <see cref="Name"/> is the cue's, marker's or shot's; a shot's <see cref="Wait"/> and <see cref="Length"/> are in bars.
/// </summary>
public readonly struct MusicEvent
{
    public readonly MusicEventType Type;
    public readonly AudioBusType Bus;
    public readonly Tag Name;

    /// <summary>A marker's or a beat's bar, counted from 1.</summary>
    public readonly int Bar;

    /// <summary>A beat's beat in its bar, counted from 1.</summary>
    public readonly int Beat;

    /// <summary>A shot's block, counted from 0.</summary>
    public readonly int Block;
    public readonly double Wait;
    public readonly double Length;

    public MusicEvent(MusicEventType type, AudioBusType bus, Tag name, int bar, int beat, int block, double wait, double length)
    {
        Type = type;
        Bus = bus;
        Name = name;
        Bar = bar;
        Beat = beat;
        Block = block;
        Wait = wait;
        Length = length;
    }

    /// <summary>The same event, heard on another bus.</summary>
    public MusicEvent On(AudioBusType bus)
    {
        return new MusicEvent(Type, bus, Name, Bar, Beat, Block, Wait, Length);
    }
}
