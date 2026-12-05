using Arch.Core;

namespace FlickerVoid.Engine.Animation.Timelines;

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
        for (int track = 0; track < tracks; track++)
        {
            int clips = timeline.Tracks[track].Clips.Length;
            TargetNames[track] = new string[clips];
            for (int clip = 0; clip < clips; clip++)
            {
                TargetNames[track][clip] = $"{timeline.Name}/{track}/{clip}";
            }
        }
    }

    public Timeline Timeline { get; }

    public Entity Player => _entities[Timeline.Player];

    public IReadOnlyList<Entity> Entities => _entities;

    /// <summary>How far it has played, in seconds.</summary>
    public float Time { get; internal set; }

    /// <summary>Whether it has played to its end and holds its last poses until it is stopped.</summary>
    public bool IsHolding => Time >= Timeline.Length && Timeline.File.AtEnd == TimelineEnd.Hold;

    public bool IsDone { get; internal set; }

    /// <summary>Whether the game may cut it now: it can be cut and the event after which it can't hasn't passed.</summary>
    public bool CanBeCut => Timeline.File.CanBeCut && !PastCut;

    /// <summary>The clip each lane plays now, -1 before its first.</summary>
    internal int[] Current { get; }

    /// <summary>Whether each play lane gave its scope back.</summary>
    internal bool[] Returned { get; }

    /// <summary>The names the warps' places are given to the characters' warp nodes under.</summary>
    internal string[][] TargetNames { get; }

    internal bool Started { get; set; }

    /// <summary>Whether it came back from a save, so a scope already playing its lane's clip is kept, not played again.</summary>
    internal bool Restored { get; set; }

    internal bool PastCut { get; set; }
}
