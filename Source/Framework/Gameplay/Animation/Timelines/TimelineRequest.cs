using System.Collections.Generic;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>
/// A timeline asked to play on an actor, started on the next frame its actor is known: its name in the actor's setup,
/// what it is played toward, the entities given for its bindings, and where a save left it.
/// </summary>
internal readonly struct TimelineRequest
{
    public readonly Entity Player;

    public readonly string Timeline;

    public readonly Entity Target;

    public readonly IReadOnlyDictionary<string, Entity>? Given;

    public readonly float Time;

    public readonly bool Restored;

    public TimelineRequest(Entity player, string timeline, Entity target, IReadOnlyDictionary<string, Entity>? given, float time, bool restored)
    {
        Player = player;
        Timeline = timeline;
        Target = target;
        Given = given;
        Time = time;
        Restored = restored;
    }
}
