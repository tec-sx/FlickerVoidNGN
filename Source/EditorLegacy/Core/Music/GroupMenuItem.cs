using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EditorLegacy.Core.Music;

/// <summary>A group in the Set group menu of the sounds picked: a tick when all are in it, a dash when some are, and how many ("all 3", "1 of 3").</summary>
public sealed record GroupMenuItem(Tag Group, string Name, GroupTick Tick, string Note);
