using System;
using System.Collections.Generic;
using System.IO;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Graphs.Nodes;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>
/// A setup's timeline, checked and ready to play: its bindings by index (the player's and the target's among them), its lanes with
/// their clips in order of their starts, its length (the last clip's end or event's time), whether it passes the <c>Use</c> event,
/// where its player stands, its file's blocks, and the problems that keep parts of it from working in its setup.
/// </summary>
public sealed class Timeline
{
    /// <summary>The event that marks the moment the target is used; the target's own offer does the use.</summary>
    public const string UseEvent = "Use";

    private Timeline(string name, TimelineFile file, TimelineBinding[] bindings, TimelineTrack[] tracks, float length, List<TimelineProblem> problems)
    {
        Name = name;
        File = file;
        Bindings = bindings;
        Tracks = tracks;
        Length = length;
        Problems = problems;
    }

    public readonly string Name;

    public readonly TimelineFile File;

    public readonly IReadOnlyList<TimelineBinding> Bindings;

    public readonly IReadOnlyList<TimelineTrack> Tracks;

    public readonly float Length;

    public int Player { get; private set; }

    /// <summary>The binding of what it is played toward, -1 for none.</summary>
    public int Target { get; private set; } = -1;

    /// <summary>The kind of interactable its target binding takes; none takes anything.</summary>
    public Tag Accepts
    {
        get
        {
            return Target < 0 ? Tag.None : Bindings[Target].Accepts;
        }
    }

    /// <summary>Whether it passes the <see cref="UseEvent"/>, at which the game uses its target.</summary>
    public bool HasUse { get; private set; }

    public TimelineStance? Stance
    {
        get
        {
            return File.Stance;
        }
    }

    public readonly IReadOnlyList<TimelineProblem> Problems;

    public Tag Motion
    {
        get
        {
            return File.Motion;
        }
    }

    /// <summary>Its file's registered block of the name, null when it has none.</summary>
    public TimelineBlock? FindBlock(string name)
    {
        return File.FindBlock(name);
    }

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
    /// makes no sense, and lists as problems what the setup's <paramref name="nodes"/> can't play and what its blocks find wrong.
    /// </summary>
    public static Timeline Compile(string name, TimelineFile file, IReadOnlyList<string> scopes, IReadOnlyList<GraphNode> nodes)
    {
        TimelineBinding[] bindings = file.Bindings.ToArray();
        int player = -1;
        int target = -1;
        HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
        for (int index = 0; index < bindings.Length; index++)
        {
            TimelineBinding binding = bindings[index];
            if (!names.Add(binding.Name))
            {
                throw new InvalidDataException("The timeline " + name + " names the binding " + binding.Name + " twice.");
            }

            if (binding.Source == TimelineBindingSource.Player)
            {
                if (player >= 0)
                {
                    throw new InvalidDataException("The timeline " + name + " has two player bindings; one character plays it.");
                }

                player = index;
            }

            if (binding.Source == TimelineBindingSource.Target)
            {
                if (target >= 0)
                {
                    throw new InvalidDataException("The timeline " + name + " has two target bindings; it is played toward one thing.");
                }

                target = index;
            }
        }

        if (player < 0)
        {
            throw new InvalidDataException("The timeline " + name + " has no player binding for the character that plays it.");
        }

        List<TimelineProblem> problems = new List<TimelineProblem>();
        if (file.Stance is not null && Find(bindings, file.Stance.At.Binding, name) == player)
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
                throw new InvalidDataException("The timeline " + name + " has a play lane for " + lane.Binding + " that names no scope.");
            }

            if (lane.Kind == TimelineLaneKind.Play && bound == player && !HasScope(scopes, lane.Scope))
            {
                throw new InvalidDataException("The timeline " + name + " plays into the scope " + lane.Scope + ", which the setup hasn't.");
            }

            TimelineClip[] clips = SortClips(lane.Clips);
            int[] items = new int[clips.Length];
            int[] places = new int[clips.Length];
            for (int clip = 0; clip < clips.Length; clip++)
            {
                items[clip] = Check(clips[clip], bindings, name, out places[clip]);
                length = MathF.Max(length, clips[clip].End);
            }

            for (int clip = 0; clip < lane.Clips.Count; clip++)
            {
                string? problem = FindProblem(lane.Clips[clip], nodes);
                if (problem is not null)
                {
                    problems.Add(new TimelineProblem(problem, index, clip));
                }
            }

            TimelineEvent[] events = SortEvents(lane.Events);
            foreach (TimelineEvent moment in events)
            {
                length = MathF.Max(length, moment.Time);
                if (moment.Name != UseEvent)
                {
                    continue;
                }

                if (uses)
                {
                    throw new InvalidDataException("The timeline " + name + " has two Use events; its target is used once.");
                }

                if (bound != player)
                {
                    throw new InvalidDataException("The timeline " + name + " passes its Use event on the lane of " + lane.Binding + "; it goes on a lane of its player.");
                }

                uses = true;
            }

            string[] warpNames = new string[clips.Length];
            for (int clip = 0; clip < clips.Length; clip++)
            {
                warpNames[clip] = name + "/" + index + "/" + clip;
            }

            tracks[index] = new TimelineTrack(lane, bound, clips, items, places, events, warpNames);
        }

        Timeline made = new Timeline(name, file, bindings, tracks, length, problems);
        made.Player = player;
        made.Target = target;
        made.HasUse = uses;
        foreach (KeyValuePair<string, TimelineBlock> block in file.Blocks)
        {
            block.Value.Check(made, problems);
        }

        return made;
    }

    /// <summary>Why the clip can do nothing in a setup of the nodes, or null when it can.</summary>
    private static string? FindProblem(TimelineClip clip, IReadOnlyList<GraphNode> nodes)
    {
        switch (clip)
        {
            case ReachClip reach:
                if (reach.Limb.Length == 0)
                {
                    return "The reach names no limb.";
                }

                if (!HasReachNode(nodes, reach.Limb))
                {
                    return "The setup has no limbIk node for " + reach.Limb + ".";
                }

                return null;
            case LookClip:
                if (!HasLookNode(nodes))
                {
                    return "The setup has no look node.";
                }

                return null;
            default:
                return null;
        }
    }

    private static bool HasReachNode(IReadOnlyList<GraphNode> nodes, string limb)
    {
        foreach (GraphNode node in nodes)
        {
            if (node is LimbIkNode ik && ik.Limb == limb && (ik.Target.Length == 0 || ik.Target == limb))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasLookNode(IReadOnlyList<GraphNode> nodes)
    {
        foreach (GraphNode node in nodes)
        {
            if (node is LookNode look && look.Target == AnimationTargets.Look)
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasScope(IReadOnlyList<string> scopes, string scope)
    {
        for (int index = 0; index < scopes.Count; index++)
        {
            if (scopes[index] == scope)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The lane's clips by start; equals keep the file's order.</summary>
    private static TimelineClip[] SortClips(List<TimelineClip> lane)
    {
        TimelineClip[] clips = new TimelineClip[lane.Count];
        for (int index = 0; index < clips.Length; index++)
        {
            TimelineClip clip = lane[index];
            int at = index;
            while (at > 0 && clips[at - 1].Start > clip.Start)
            {
                clips[at] = clips[at - 1];
                at--;
            }

            clips[at] = clip;
        }

        return clips;
    }

    /// <summary>The lane's events by time; equals keep the file's order.</summary>
    private static TimelineEvent[] SortEvents(List<TimelineEvent> lane)
    {
        TimelineEvent[] events = new TimelineEvent[lane.Count];
        for (int index = 0; index < events.Length; index++)
        {
            TimelineEvent moment = lane[index];
            int at = index;
            while (at > 0 && events[at - 1].Time > moment.Time)
            {
                events[at] = events[at - 1];
                at--;
            }

            events[at] = moment;
        }

        return events;
    }

    /// <summary>The binding of the clip's item, -1 for none, and of its place, checking they are bound.</summary>
    private static int Check(TimelineClip clip, TimelineBinding[] bindings, string name, out int placed)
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

        placed = -1;
        if (place is not null)
        {
            placed = Find(bindings, place.Binding, name);
        }

        return item;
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

        throw new InvalidDataException("The timeline " + name + " binds to " + binding + ", which it doesn't name among its bindings.");
    }
}
