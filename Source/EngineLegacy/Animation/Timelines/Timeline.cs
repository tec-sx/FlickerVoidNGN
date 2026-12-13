using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Animation.Timelines;

/// <summary>
/// A setup's timeline, checked and ready to play: its bindings by index (the player's and the target's among them), its lanes with
/// their clips in order of their starts, its length (the last clip's end or event's time), whether it passes the <c>Use</c> event,
/// where its player stands, and the problems that keep parts of it from working in its setup.
/// </summary>
public sealed class Timeline
{
    /// <summary>The event that marks the moment the target is used; the target's own offer does the use.</summary>
    public const string UseEvent = "Use";

    private Timeline(string name, TimelineFile file, TimelineBinding[] bindings, TimelineTrack[] tracks, float length, TimelineProblem[] problems)
    {
        Name = name;
        File = file;
        Bindings = bindings;
        Tracks = tracks;
        Length = length;
        Problems = problems;
    }

    public string Name { get; }

    public TimelineFile File { get; }

    public IReadOnlyList<TimelineBinding> Bindings { get; }

    public IReadOnlyList<TimelineTrack> Tracks { get; }

    public float Length { get; }

    public int Player { get; private init; }

    /// <summary>The binding of what it is played toward, -1 for none.</summary>
    public int Target { get; private init; } = -1;

    /// <summary>The kind of interactable its target binding takes; none takes anything.</summary>
    public Tag Accepts => Target < 0 ? Tag.None : Bindings[Target].Accepts;

    /// <summary>Whether it passes the <see cref="UseEvent"/>, at which the game uses its target.</summary>
    public bool HasUse { get; private init; }

    public TimelineStance? Stance => File.Stance;

    public IReadOnlyList<TimelineProblem> Problems { get; }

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

    /// <summary>
    /// Checks the file against the setup's scopes and orders its clips; throws on a binding, lane, place or <c>Use</c> event that
    /// makes no sense, and lists as problems what the setup's <paramref name="nodes"/> can't play.
    /// </summary>
    public static Timeline Compile(string name, TimelineFile file, IReadOnlyList<string> scopes, IReadOnlyList<GraphNode> nodes)
    {
        TimelineBinding[] bindings = [.. file.Bindings];
        int player = -1;
        int target = -1;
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

            if (binding.Source == TimelineBindingSource.Target)
            {
                if (target >= 0)
                {
                    throw new InvalidDataException($"The timeline {name} has two target bindings; it is played toward one thing.");
                }

                target = index;
            }
        }

        if (player < 0)
        {
            throw new InvalidDataException($"The timeline {name} has no player binding for the character that plays it.");
        }

        List<TimelineProblem> problems = [];
        if (file.Stance is { } stance && Find(bindings, stance.At.Binding, name) == player)
        {
            problems.Add(new TimelineProblem("Its stance stands its player before itself."));
        }

        float length = 0;
        bool uses = false;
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

            for (int clip = 0; clip < lane.Clips.Count; clip++)
            {
                if (FindProblem(lane.Clips[clip], nodes) is { } problem)
                {
                    problems.Add(new TimelineProblem(problem, index, clip));
                }
            }

            TimelineEvent[] events = [.. lane.Events.OrderBy(static moment => moment.Time)];
            foreach (TimelineEvent moment in events)
            {
                length = MathF.Max(length, moment.Time);
                if (moment.Name != UseEvent)
                {
                    continue;
                }

                if (uses)
                {
                    throw new InvalidDataException($"The timeline {name} has two Use events; its target is used once.");
                }

                if (bound != player)
                {
                    throw new InvalidDataException($"The timeline {name} passes its Use event on the lane of {lane.Binding}; it goes on a lane of its player.");
                }

                uses = true;
            }

            tracks[index] = new TimelineTrack(lane, bound, clips, items, places, events);
        }

        return new Timeline(name, file, bindings, tracks, length, [.. problems]) { Player = player, Target = target, HasUse = uses };
    }

    /// <summary>Why the clip can do nothing in a setup of the nodes, or null when it can.</summary>
    private static string? FindProblem(TimelineClip clip, IReadOnlyList<GraphNode> nodes)
    {
        switch (clip)
        {
            case ReachClip { Limb.Length: 0 }:
                return "The reach names no limb.";
            case ReachClip reach when !nodes.Any(node => node is LimbIkNode ik && ik.Limb == reach.Limb && (ik.Target.Length == 0 || ik.Target == reach.Limb)):
                return $"The setup has no limbIk node for {reach.Limb}.";
            case LookClip when !nodes.Any(static node => node is LookNode look && look.Target == AnimationTargets.Look):
                return "The setup has no look node.";
            default:
                return null;
        }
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
