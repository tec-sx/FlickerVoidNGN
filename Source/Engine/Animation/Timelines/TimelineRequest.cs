using Arch.Core;

namespace FlickerVoid.Engine.Animation.Timelines;

/// <summary>
/// A timeline asked to play on a character, started on the next frame its character is known: its name in the character's setup,
/// what it is played toward, the entities given for its bindings, and where a save left it.
/// </summary>
internal sealed record TimelineRequest(Entity Player, string Timeline, Entity Target, IReadOnlyDictionary<string, Entity>? Given, float Time = 0, bool Restored = false);
