using Arch.Core;

namespace FlickerVoid.EngineLegacy.Abilities.Activation;

/// <summary>A gameplay event reached the owner's abilities, after it started those it triggers; systems of running abilities act on it.</summary>
public readonly record struct GameplayEventReceived(Entity Owner, GameplayEvent Event);
