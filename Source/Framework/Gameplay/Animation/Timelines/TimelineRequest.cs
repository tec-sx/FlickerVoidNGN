using System.Collections.Generic;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Animation.Timelines;

/// <summary>
/// A timeline asked to play on an actor, started on the next frame its actor is known: its name in the actor's setup, or the
/// timeline itself when its caller compiled it, what it is played toward, the entities given for its bindings, and where a save left it.
/// </summary>
internal readonly struct TimelineRequest
{
    public readonly Entity Player;

    public readonly string Timeline;

    /// <summary>The timeline its caller compiled, null for one of the actor's setup.</summary>
    public readonly Timeline? Compiled;

    public readonly Entity Target;

    public readonly IReadOnlyDictionary<string, Entity>? Given;

    public readonly float Time;

    public readonly bool Restored;

    public TimelineRequest(Entity player, string timeline, Timeline? compiled, Entity target, IReadOnlyDictionary<string, Entity>? given, float time, bool restored)
    {
        Player = player;
        Timeline = timeline;
        Compiled = compiled;
        Target = target;
        Given = given;
        Time = time;
        Restored = restored;
    }
}
