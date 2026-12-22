using System;
using System.Collections.Generic;
using Straylight.Extensions.Presentation.Music.Arrangement;
using Straylight.Extensions.Presentation.Music.Playing;
using Straylight.Framework;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Presentation.Music.Tests.Playing;

/// <summary>
/// A playing game heard frame by frame (<see cref="MusicExtensionTestsBuilder"/>) whose music is written as arrangements at 480 beats
/// a minute (a bar of 24,000 frames) over sounds that hold one value a bar; it keeps every event the music told.
/// </summary>
public sealed class MusicPlayerTestsBuilder : IDisposable
{
    public const int BarFrames = MusicExtensionTestsBuilder.BarFrames;

    private readonly List<MusicEvent> _events = new List<MusicEvent>();

    public MusicExtensionTestsBuilder Audio { get; } = new MusicExtensionTestsBuilder();

    public Game Game
    {
        get
        {
            return Audio.Game;
        }
    }

    public MusicPlayer Music
    {
        get
        {
            return Audio.Music;
        }
    }

    public long Position
    {
        get
        {
            return Audio.Position;
        }
    }

    /// <summary>The events the music told, through the last frame run.</summary>
    public IReadOnlyList<MusicEvent> Events
    {
        get
        {
            return _events;
        }
    }

    /// <summary>A mono file holding each value for a bar, as <c>Name.wav</c>.</summary>
    public string WithClip(string name, params float[] bars)
    {
        return Audio.WithBars(name, bars);
    }

    /// <summary>Writes an arrangement at 480 beats a minute with the layers' JSON and any more settings as JSON members, and returns its path.</summary>
    public string WithArrangement(string name, string layers, string settings = "\"tempo\": 480")
    {
        string path = name + MusicArrangement.Extension;
        Audio.WithFile(path, "{ " + settings + ", \"layers\": [ " + layers + " ] }");
        return path;
    }

    /// <summary>The JSON of a layer playing one clip of a sound from a bar for a number of bars, with any more members.</summary>
    public static string Layer(string name, string sound, double bar = 1, double bars = 1, string more = "")
    {
        string extra = "";
        if (more.Length > 0)
        {
            extra = ", " + more;
        }

        return "{ \"name\": \"" + name + "\", \"clips\": [ { \"sound\": \"" + sound + "\", \"bar\": " + Number(bar) + ", \"bars\": " + Number(bars) + " } ]" + extra + " }";
    }

    public static string Number(double value)
    {
        return value.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    public Game Build()
    {
        return Audio.Build();
    }

    public MusicArrangement Find(string path)
    {
        return Audio.FindMusic(path);
    }

    public Tag Tag(string name)
    {
        return Game.Tags.Declare(name);
    }

    public void PlayUntil(long frame)
    {
        while (Audio.Position < frame)
        {
            Audio.Run();
            Collect();
        }
    }

    public void PlayFor(long frames)
    {
        PlayUntil(Audio.Position + frames);
    }

    public float HeardAt(long frame)
    {
        return Audio.HeardAt(frame);
    }

    /// <summary>The left sample played on a bar counted from the frame of a first bar.</summary>
    public float HeardAtBar(long firstBar, double bar)
    {
        double frames = (bar - 1) * BarFrames;
        return Audio.HeardAt(firstBar + (long)frames);
    }

    public List<MusicEvent> EventsOf(MusicEventType type)
    {
        List<MusicEvent> found = new List<MusicEvent>();
        IReadOnlyList<MusicEvent> all = Events;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Type == type)
            {
                found.Add(all[i]);
            }
        }

        return found;
    }

    public void Dispose()
    {
        Audio.Dispose();
    }

    // The music's events stay from when they happen until the update after the frame that told them, so each frame's are new.
    private void Collect()
    {
        ReadOnlySpan<MusicEvent> events = Music.Events;
        for (int i = 0; i < events.Length; i++)
        {
            _events.Add(events[i]);
        }
    }
}
