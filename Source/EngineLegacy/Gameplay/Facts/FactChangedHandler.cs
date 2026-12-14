using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Gameplay.Facts;

/// <summary>Handles one fact's change; a removed fact reports 0 as its new value.</summary>
public delegate void FactChangedHandler(Tag tag, int oldValue, int newValue);
