using FlickerVoid.Engine.Gameplay.Tags;

namespace FlickerVoid.Engine.Animation.Timelines;

/// <summary>
/// A setup's timeline, checked and ready to play: its bindings by index (the player's first among them), its lanes with their
/// clips in order of their starts, and its length, the last clip's end or event's time.
/// </summary>
public sealed class Timeline
{
    private Timeline(string name, TimelineFile file, TimelineBinding[] bindings, TimelineTrack[] tracks, float length)
    {
        Name = name;
        File = file;
        Bindings = bindings;
        Tracks = tracks;
        Length = length;
    }

    public string Name { get; }

    public TimelineFile File { get; }

    public IReadOnlyList<TimelineBinding> Bindings { get; }

    public IReadOnlyList<TimelineTrack> Tracks { get; }

    public float Length { get; }

    public int Player { get; private init; }

    public Tag Motion => File.Motion;

    public int FindBinding(string name)
    {
        for (int index = 0; index < Bindings.Count; index++)
        {
            if (Bindings[index].Name == name)
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>Checks the file against the setup's scopes and orders its clips; throws on a binding, lane or place that makes no sense.</summary>
    public static Timeline Compile(string name, TimelineFile file, IReadOnlyList<string> scopes)
    {
        TimelineBinding[] bindings = [.. file.Bindings];
        int player = -1;
        HashSet<string> names = new(StringComparer.Ordinal);
        for (int index = 0; index < bindings.Length; index++)
        {
            TimelineBinding binding = bindings[index];
            if (!names.Add(binding.Name))
            {
                throw new InvalidDataException($"The timeline {name} names the binding {binding.Name} twice.");
            }

            if (binding.Source == TimelineBindingSource.Player)
            {
                if (player >= 0)
                {
                    throw new InvalidDataException($"The timeline {name} has two player bindings; one character plays it.");
                }

                player = index;
            }
        }

        if (player < 0)
        {
            throw new InvalidDataException($"The timeline {name} has no player binding for the character that plays it.");
        }

        float length = 0;
        TimelineTrack[] tracks = new TimelineTrack[file.Lanes.Count];
        for (int index = 0; index < tracks.Length; index++)
        {
            TimelineLane lane = file.Lanes[index];
            int bound = Find(bindings, lane.Binding, name);
            if (lane.Kind == TimelineLaneKind.Play && lane.Scope.Length == 0)
            {
                throw new InvalidDataException($"The timeline {name} has a play lane for {lane.Binding} that names no scope.");
            }

            if (lane.Kind == TimelineLaneKind.Play && bound == player && !scopes.Contains(lane.Scope))
            {
                throw new InvalidDataException($"The timeline {name} plays into the scope {lane.Scope}, which the setup hasn't.");
            }

            TimelineClip[] clips = [.. lane.Clips.OrderBy(static clip => clip.Start)];
            int[] items = new int[clips.Length];
            int[] places = new int[clips.Length];
            for (int clip = 0; clip < clips.Length; clip++)
            {
                (items[clip], places[clip]) = Check(clips[clip], bindings, name);
                length = MathF.Max(length, clips[clip].End);
            }

            TimelineEvent[] events = [.. lane.Events.OrderBy(static moment => moment.Time)];
            foreach (TimelineEvent moment in events)
            {
                length = MathF.Max(length, moment.Time);
            }

            tracks[index] = new TimelineTrack(lane, bound, clips, items, places, events);
        }

        return new Timeline(name, file, bindings, tracks, length) { Player = player };
    }

    /// <summary>The binding of the clip's item and place, -1 for none, checking they are bound.</summary>
    private static (int Item, int Place) Check(TimelineClip clip, TimelineBinding[] bindings, string name)
    {
        int item = -1;
        TimelinePlace? place = null;
        switch (clip)
        {
            case AttachClip attach:
                item = Find(bindings, attach.Item, name);
                break;
            case WarpClip warp:
                place = warp.Target;
                break;
            case LookClip look:
                place = look.Target;
                break;
            case ReachClip reach:
                place = reach.Target;
                break;
        }

        int placed = -1;
        if (place is not null)
        {
            placed = Find(bindings, place.Binding, name);
        }

        return (item, placed);
    }

    private static int Find(TimelineBinding[] bindings, string binding, string name)
    {
        for (int index = 0; index < bindings.Length; index++)
        {
            if (bindings[index].Name == binding)
            {
                return index;
            }
        }

        throw new InvalidDataException($"The timeline {name} binds to {binding}, which it doesn't name among its bindings.");
    }
}
