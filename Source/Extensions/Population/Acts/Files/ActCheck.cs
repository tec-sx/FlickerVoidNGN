using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Framework.Animation.Timelines;

namespace Straylight.Extensions.Acts.Files;

/// <summary>Finds what is likely a slip in an act that can be read: what nothing uses, what never plays and who stands in whom.</summary>
internal static class ActCheck
{
    // Two people of usual breadth.
    private const float Closest = 0.3f;

    public static void Find(ActFile file, List<string> problems)
    {
        for (int i = 0; i < file.Roles.Length; i++)
        {
            bool isUsed = false;
            for (int v = 0; v < file.Versions.Length; v++)
            {
                isUsed |= IsUsed(file.Versions[v], i);
            }

            if (!isUsed)
            {
                problems.Add(file.Path + ": no lane uses " + file.Roles[i].Name + ".");
            }
        }

        for (int v = 0; v < file.Versions.Length; v++)
        {
            ActVersion version = file.Versions[v];
            string where = file.Path + ": the version " + version.Name;
            if (v + 1 < file.Versions.Length && version.Needs.Length == 0 && AsksNothing(version))
            {
                problems.Add(where + " asks for nothing, so none after it is ever chosen.");
            }

            for (int i = 0; i < version.Meets.Length; i++)
            {
                if (!IsReached(version, version.Meets[i].Name))
                {
                    problems.Add(where + " has the meet " + version.Meets[i].Name + ", which nobody reaches for.");
                }
            }

            FindClose(file, version, where, problems);
        }
    }

    private static void FindClose(ActFile file, ActVersion version, string where, List<string> problems)
    {
        for (int i = 0; i < file.People; i++)
        {
            for (int j = i + 1; j < file.People; j++)
            {
                ActMark first = version.Marks[i];
                ActMark second = version.Marks[j];
                if (first.IsSet && second.IsSet && !first.Stays && !second.Stays && Vector2.Distance(first.At, second.At) < Closest)
                {
                    problems.Add(where + " has " + file.Roles[i].Name + " and " + file.Roles[j].Name + " stand in one another.");
                }
            }
        }
    }

    private static bool AsksNothing(ActVersion version)
    {
        for (int i = 0; i < version.When.Length; i++)
        {
            if (version.When[i].Conditions.Length > 0)
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsUsed(ActVersion version, int role)
    {
        return UsesRole(version.Enter, role) || UsesRole(version.Hold, role) || UsesRole(version.Leave, role);
    }

    private static bool UsesRole(Timeline? timeline, int role)
    {
        for (int i = 0; timeline is not null && i < timeline.Tracks.Count; i++)
        {
            TimelineTrack track = timeline.Tracks[i];
            if (track.Binding == role || Array.IndexOf(track.Items, role) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsReached(ActVersion version, string meet)
    {
        return Reaches(version.Enter, meet) || Reaches(version.Hold, meet) || Reaches(version.Leave, meet);
    }

    private static bool Reaches(Timeline? timeline, string meet)
    {
        for (int i = 0; timeline is not null && i < timeline.Tracks.Count; i++)
        {
            TimelineClip[] clips = timeline.Tracks[i].Clips;
            for (int clip = 0; clip < clips.Length; clip++)
            {
                TimelinePlace? place = clips[clip].Place;
                if (place is not null && place.Place == meet)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
