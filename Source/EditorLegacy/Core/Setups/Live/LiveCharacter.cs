using Arch.Core;

namespace FlickerVoid.EditorLegacy.Core.Setups.Live;

/// <summary>A character of the level that plays the setup, by its name in the outliner.</summary>
public sealed record LiveCharacter(string Name, Entity Entity);
