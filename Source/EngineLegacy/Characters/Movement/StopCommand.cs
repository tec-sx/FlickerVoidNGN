using Arch.Core;

namespace FlickerVoid.EngineLegacy.Characters.Movement;

/// <summary>Stops a character where it stands.</summary>
public readonly record struct StopCommand(Entity Character);
