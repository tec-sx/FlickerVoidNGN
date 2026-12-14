using System.Numerics;

namespace FlickerVoid.EngineLegacy.Interaction.Debugging;

/// <summary>A trace an interactor swept: from where, to where, how wide, and which way its view looked.</summary>
public readonly record struct DebugTrace(Vector3 Start, Vector3 End, float Radius, Vector3 Forward);
