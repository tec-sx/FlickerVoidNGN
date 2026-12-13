using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Creations;

/// <summary>Where a part rests in the space of the entity placed in the level, as its kind last described it.</summary>
public readonly record struct PartPlace(Transform Place);
