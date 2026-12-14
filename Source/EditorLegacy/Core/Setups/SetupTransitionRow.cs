using FlickerVoid.EngineLegacy.Animation.Logic;

namespace FlickerVoid.EditorLegacy.Core.Setups;

/// <summary>A transition leaving the selected state, as its inspector lists it: where it goes and when.</summary>
public sealed record SetupTransitionRow(SetupTransition Transition, string To, string Label, bool IsFromGroup);
