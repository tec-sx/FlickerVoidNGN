using System;
using System.Collections.Generic;
using System.Text.Json;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>
/// A timeline of a setup, Mannequin's fragment: clips on lanes bound to the characters and objects it plays on, procedural clips
/// beside them (warps, looks, reaches, attachments, sounds) and events, so one action's parts, or several characters, stay in step,
/// and the blocks extensions registered (<see cref="TimelineBlock"/>).
/// </summary>
public sealed class TimelineFile : IAnimationData
{
    /// <summary>Who and what it plays on, by the names its lanes bind to.</summary>
    public List<TimelineBinding> Bindings = new List<TimelineBinding>();

    public List<TimelineLane> Lanes = new List<TimelineLane>();

    /// <summary>Where its player stands before it plays; null when it doesn't care.</summary>
    public TimelineStance? Stance;

    /// <summary>The tag the player holds while it plays, which the setup's machines and motion maps can read; none holds nothing.</summary>
    public Tag Motion;

    /// <summary>Whether its scopes go back to what played in them at its end, or hold its last poses until it is stopped.</summary>
    public TimelineEnd AtEnd = TimelineEnd.Return;

    /// <summary>Whether the game may cut it short.</summary>
    public bool CanBeCut = true;

    /// <summary>The event after which it can no longer be cut, as once the door is pushed; empty while it lasts.</summary>
    public string CutUntil = "";

    /// <summary>The registered blocks the file holds, by their names.</summary>
    public readonly Dictionary<string, TimelineBlock> Blocks = new Dictionary<string, TimelineBlock>(StringComparer.Ordinal);

    /// <summary>The block of the name, null when the file has none.</summary>
    public TimelineBlock? FindBlock(string name)
    {
        TimelineBlock? block;
        Blocks.TryGetValue(name, out block);
        return block;
    }

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Bindings = reader.ReadObjects(data, "bindings", Bindings);
        Lanes = reader.ReadObjects(data, "lanes", Lanes);
        Stance = reader.ReadOptionalObject(data, "stance", Stance);
        Motion = reader.ReadTag(data, "motion", Motion);
        AtEnd = reader.ReadEnum(data, "atEnd", AtEnd);
        CanBeCut = reader.ReadBool(data, "canBeCut", CanBeCut);
        CutUntil = reader.ReadString(data, "cutUntil", CutUntil);
        reader.Types.ReadTimelineBlocks(data, reader, Blocks);
    }
}
