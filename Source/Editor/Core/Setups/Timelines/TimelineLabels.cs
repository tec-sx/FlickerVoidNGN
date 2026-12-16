using Straylight.Editor.Core.Setups.Files;
using System.Globalization;

using Straylight.Framework.Gameplay.Animation.Timelines;

namespace Straylight.Editor.Core.Setups.Timelines;

/// <summary>How the Timelines view names what is on a timeline: places, clips, lanes, bindings and times.</summary>
public static class TimelineLabels
{
    public const string Root = "Root";

    /// <summary>A place as clips, marks and pickers name it: <c>Door · Reach</c>, <c>Door · Handle</c>, or <c>Door</c> for the entity itself.</summary>
    public static string Target(TimelinePlace place)
    {
        if (place.Place.Length == 0)
        {
            return place.Binding;
        }

        return $"{place.Binding} · {place.Place}";
    }

    /// <summary>A clip as its lane draws it: <c>Hand.Right → Handle</c>.</summary>
    public static string Title(TimelineClip clip) => Describe(clip, " → ");

    /// <summary>A clip as the Clip tab and the status line name it: <c>Hand.Right to Handle</c>.</summary>
    public static string Name(TimelineClip clip) => Describe(clip, " to ");

    /// <summary>The kind of clip a lane holds, as its header and the Clip tab name it.</summary>
    public static string Kind(TimelineLaneKind kind) => kind switch
    {
        TimelineLaneKind.Play => "Clip",
        _ => kind.ToString(),
    };

    /// <summary>A lane's title: a play lane's scope, else its kind.</summary>
    public static string Lane(TimelineLane lane)
    {
        if (lane.Kind == TimelineLaneKind.Play && lane.Scope.Length > 0)
        {
            return lane.Scope;
        }

        return Kind(lane.Kind);
    }

    /// <summary>How many clips or events a lane holds: <c>2 clips</c> for clips stacked on a play lane, else the count.</summary>
    public static string Count(TimelineLane lane)
    {
        int count = lane.Kind == TimelineLaneKind.Events ? lane.Events.Count : lane.Clips.Count;
        if (lane.Kind == TimelineLaneKind.Play && count > 1)
        {
            return $"{count} clips";
        }

        return count.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The icon of a lane's kind.</summary>
    public static string Icon(TimelineLaneKind kind) => kind switch
    {
        TimelineLaneKind.Play => "Film",
        TimelineLaneKind.Warp => "Target",
        TimelineLaneKind.Look => "Eye",
        TimelineLaneKind.Reach => "Limb",
        TimelineLaneKind.Attach => "Pin",
        TimelineLaneKind.Sound => "Volume",
        _ => "Flag",
    };

    /// <summary>The theme colour of a lane's kind, for its edge and its clips.</summary>
    public static string Tint(TimelineLaneKind kind) => kind switch
    {
        TimelineLaneKind.Play => "EditorTrack4",
        TimelineLaneKind.Warp => "EditorCue2",
        TimelineLaneKind.Look => "EditorCue5",
        TimelineLaneKind.Reach => "EditorTrack5",
        TimelineLaneKind.Attach => "EditorCue3",
        TimelineLaneKind.Sound => "EditorTrack6",
        _ => "EditorTrack1",
    };

    /// <summary>The icon of a binding by where its entity comes from.</summary>
    public static string Icon(TimelineBindingSource source) => source switch
    {
        TimelineBindingSource.Player => "Person",
        TimelineBindingSource.Target => "Target",
        _ => "Entity",
    };

    /// <summary>Where a binding's entity comes from, as the Bindings card says it.</summary>
    public static string Source(TimelineBindingSource source) => source.ToString();

    /// <summary>What a binding takes, as the Bindings card says it: the kind a target accepts, or the entity a named binding names.</summary>
    public static string Detail(TimelineBinding binding) => binding.Source switch
    {
        TimelineBindingSource.Target => SetupTags.Name(binding.Accepts),
        TimelineBindingSource.Named => binding.Entity,
        _ => "",
    };

    /// <summary>A length in metres as the Stance card shows it: <c>0.70 m</c>.</summary>
    public static string Metres(double metres) => string.Create(CultureInfo.InvariantCulture, $"{metres:0.00} m");

    /// <summary>A timeline's length as the dock lists it: <c>2.40 s</c>, or <c>hold</c> for one held at its end.</summary>
    public static string Length(TimelineFile timeline)
    {
        if (timeline.AtEnd == TimelineEnd.Hold)
        {
            return "hold";
        }

        return Seconds(Measure(timeline));
    }

    /// <summary>When a timeline's last clip ends or its last event is.</summary>
    public static double Measure(TimelineFile timeline)
    {
        double end = 0;
        foreach (TimelineLane lane in timeline.Lanes)
        {
            foreach (TimelineClip clip in lane.Clips)
            {
                end = Math.Max(end, clip.End);
            }

            foreach (TimelineEvent moment in lane.Events)
            {
                end = Math.Max(end, moment.Time);
            }
        }

        return end;
    }

    public static string Seconds(double seconds) => string.Create(CultureInfo.InvariantCulture, $"{seconds:0.00} s");

    /// <summary>A span as the status line says it: <c>0.70 to 1.30 s</c>.</summary>
    public static string Span(double start, double end) => string.Create(CultureInfo.InvariantCulture, $"{start:0.00} to {end:0.00} s");

    /// <summary>A time as the transport shows it: <c>0:01.05</c>.</summary>
    public static string Clock(double seconds)
    {
        double time = Math.Max(seconds, 0);
        int minutes = (int)(time / 60);
        double rest = time - (minutes * 60);
        return string.Create(CultureInfo.InvariantCulture, $"{minutes}:{rest:00.00}");
    }

    private static string Describe(TimelineClip clip, string to) => clip switch
    {
        PlayClip play => ShortName(play.Plays),
        WarpClip warp => $"{Joint(warp.Joint)}{to}{Target(warp.Target)}",
        LookClip look => Target(look.Target),
        ReachClip reach => $"{reach.Limb}{to}{Target(reach.Target)}",
        AttachClip attach => $"{attach.Item}{to}{attach.Socket}",
        SoundClip sound => ShortName(sound.Sound),
        _ => "",
    };

    private static string Joint(string joint) => joint.Length == 0 ? Root : joint;

    /// <summary>A file's name without its folder and extension (<c>Reach_Door</c>).</summary>
    private static string ShortName(string path)
    {
        string name = System.IO.Path.GetFileName(path);
        int dot = name.IndexOf('.', StringComparison.Ordinal);
        if (dot > 0)
        {
            return name[..dot];
        }

        return name;
    }
}
