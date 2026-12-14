using Arch.Core;

namespace FlickerVoid.EngineLegacy.Characters.Movement;

/// <summary>Sent when a character a <see cref="FaceCommand"/> turned faces its point; a move, steer or stop that cuts the turn short sends none.</summary>
public readonly record struct FacedEvent(Entity Character);
