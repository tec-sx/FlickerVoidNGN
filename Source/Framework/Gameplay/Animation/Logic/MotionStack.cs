using System;
using System.Collections.Generic;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Logic;

/// <summary>
/// The motion maps an actor plays by, the top first, which pick the entry of a motion and the transition between two motions
/// for its tags: of those whose tags it holds, the one holding the most; between equals, the higher map, then the file's order.
/// </summary>
public sealed class MotionStack
{
    private readonly MotionMapFile[] _maps;

    public MotionStack(IReadOnlyList<MotionMapFile> maps)
    {
        _maps = new MotionMapFile[maps.Count];
        for (int map = 0; map < _maps.Length; map++)
        {
            _maps[map] = maps[map];
            HasTimelines |= PlaysTimelines(maps[map]);
        }
    }

    /// <summary>Whether an entry of the maps plays a timeline.</summary>
    public readonly bool HasTimelines;

    public static readonly MotionStack Empty = new MotionStack(Array.Empty<MotionMapFile>());

    public IReadOnlyList<MotionMapFile> Maps => _maps;

    /// <summary>The entry the actor plays for the motion, or null when no map has one it may play.</summary>
    public MotionEntry? FindEntry(string motion, Func<Tag, bool> holds)
    {
        MotionEntry? best = null;
        int bestCount = -1;
        foreach (MotionMapFile map in _maps)
        {
            List<MotionEntry>? entries;
            if (!map.Motions.TryGetValue(motion, out entries))
            {
                continue;
            }

            foreach (MotionEntry entry in entries)
            {
                if (entry.Tags.Count > bestCount && HoldsAll(entry.Tags, holds))
                {
                    best = entry;
                    bestCount = entry.Tags.Count;
                }
            }
        }

        return best;
    }

    /// <summary>The transition played on going from one motion to the other, or null when no map has one for the actor's tags.</summary>
    public MotionTransition? FindTransition(string from, string to, Func<Tag, bool> holds)
    {
        MotionTransition? best = null;
        int bestScore = -1;
        foreach (MotionMapFile map in _maps)
        {
            foreach (MotionTransition transition in map.Transitions)
            {
                bool fromMatches = transition.From.Length == 0 || string.Equals(transition.From, from, StringComparison.Ordinal);
                bool toMatches = transition.To.Length == 0 || string.Equals(transition.To, to, StringComparison.Ordinal);
                if (!fromMatches || !toMatches || !HoldsAll(transition.Tags, holds))
                {
                    continue;
                }

                // A transition naming both motions beats one naming either, and more tags beat fewer.
                int named = (transition.From.Length > 0 ? 1 : 0) + (transition.To.Length > 0 ? 1 : 0);
                int score = (named * 1000) + transition.Tags.Count;
                if (score > bestScore)
                {
                    best = transition;
                    bestScore = score;
                }
            }
        }

        return best;
    }

    private static bool PlaysTimelines(MotionMapFile map)
    {
        foreach (KeyValuePair<string, List<MotionEntry>> motion in map.Motions)
        {
            foreach (MotionEntry entry in motion.Value)
            {
                if (entry.Timeline.Length > 0)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool HoldsAll(List<Tag> tags, Func<Tag, bool> holds)
    {
        foreach (Tag tag in tags)
        {
            if (!holds(tag))
            {
                return false;
            }
        }

        return true;
    }
}
