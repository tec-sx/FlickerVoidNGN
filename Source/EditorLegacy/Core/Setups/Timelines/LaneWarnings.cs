using FlickerVoid.EngineLegacy.Animation.Timelines;

namespace FlickerVoid.EditorLegacy.Core.Setups.Timelines;

/// <summary>What the Timelines view marks its lanes from as it lays them out: the setup's problems, and the places found on each binding's stand-in.</summary>
internal sealed record LaneWarnings(IReadOnlyList<TimelineProblem> Problems, Dictionary<string, IReadOnlyList<string>> Places);
