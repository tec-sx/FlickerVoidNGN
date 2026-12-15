using System.Collections.Generic;

using Straylight.Framework.Entities;

namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>
/// A timeline asked to play on a character, started on the next frame its character is known: its name in the character's setup,
/// what it is played toward, the entities given for its bindings, where a save left it, and who waits for it to end.
/// </summary>
internal sealed class TimelineRequest
{
    public readonly Entity Player;

    public readonly string Timeline;

    public readonly Entity Target;

    public readonly IReadOnlyDictionary<string, Entity>? Given;

    public readonly float Time;

    public readonly bool Restored;

    public TimelineWait? Wait;

    public TimelineRequest(Entity player, string timeline, Entity target, IReadOnlyDictionary<string, Entity>? given, float time, bool restored, TimelineWait? wait)
    {
        Player = player;
        Timeline = timeline;
        Target = target;
        Given = given;
        Time = time;
        Restored = restored;
        Wait = wait;
    }
}
