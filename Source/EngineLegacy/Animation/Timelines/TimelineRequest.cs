using Arch.Core;

namespace FlickerVoid.EngineLegacy.Animation.Timelines;

/// <summary>
/// A timeline asked to play on a character, started on the next frame its character is known: its name in the character's setup,
/// what it is played toward, the entities given for its bindings, where a save left it, and who waits for it to end.
/// </summary>
internal sealed record TimelineRequest(
    Entity Player,
    string Timeline,
    Entity Target,
    IReadOnlyDictionary<string, Entity>? Given,
    float Time = 0,
    bool Restored = false,
    TimelineWait? Wait = null);
