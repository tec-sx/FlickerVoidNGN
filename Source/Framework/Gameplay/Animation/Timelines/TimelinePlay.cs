using System;
using System.Collections.Generic;
using System.IO;

using Straylight.Framework.Entities;

namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>
/// A timeline playing: the entities its bindings found (null where none was), how far it has played, and whether it holds at its
/// end, can still be cut or is done; each of its lanes keeps the clip it plays and whether it gave its scope back.
/// </summary>
public sealed class TimelinePlay
{
    private readonly Entity[] _entities;

    internal TimelinePlay(Timeline timeline, Entity[] entities, float time)
    {
        Timeline = timeline;
        _entities = entities;
        Time = time;
        int tracks = timeline.Tracks.Count;
        Current = new int[tracks];
        Array.Fill(Current, -1);
        Returned = new bool[tracks];
        TargetNames = new string[tracks][];
        FellBack = new bool[tracks][];
        for (int track = 0; track < tracks; track++)
        {
            int clips = timeline.Tracks[track].Clips.Length;
            TargetNames[track] = new string[clips];
            FellBack[track] = new bool[clips];
            for (int clip = 0; clip < clips; clip++)
            {
                TargetNames[track][clip] = timeline.Name + "/" + track + "/" + clip;
            }
        }
    }

    public readonly Timeline Timeline;

    public Entity Player
    {
        get
        {
            return _entities[Timeline.Player];
        }
    }

    public IReadOnlyList<Entity> Entities
    {
        get
        {
            return _entities;
        }
    }

    /// <summary>How far it has played, in seconds.</summary>
    public float Time { get; internal set; }

    /// <summary>Whether it has played to its end and holds its last poses until it is stopped.</summary>
    public bool IsHolding
    {
        get
        {
            return Time >= Timeline.Length && Timeline.File.AtEnd == TimelineEnd.Hold;
        }
    }

    public bool IsDone { get; internal set; }

    /// <summary>Whether its <see cref="Timeline.UseEvent"/> has passed.</summary>
    public bool Used { get; internal set; }

    /// <summary>Whether the game may cut it now: it can be cut and the event after which it can't hasn't passed.</summary>
    public bool CanBeCut
    {
        get
        {
            return Timeline.File.CanBeCut && !PastCut;
        }
    }

    /// <summary>The clip each lane plays now, -1 before its first.</summary>
    internal readonly int[] Current;

    /// <summary>Whether each play lane gave its scope back.</summary>
    internal readonly bool[] Returned;

    /// <summary>The names the warps' places are given to the characters' warp nodes under.</summary>
    internal readonly string[][] TargetNames;

    /// <summary>Whether each clip's place names nothing its binding has, so it reaches for its reach point instead.</summary>
    internal readonly bool[][] FellBack;

    internal bool Started;

    /// <summary>Whether it came back from a save, so a scope already playing its lane's clip is kept, not played again.</summary>
    internal bool Restored;

    internal bool PastCut;
}
