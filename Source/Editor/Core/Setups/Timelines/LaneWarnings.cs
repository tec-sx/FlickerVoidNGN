using Straylight.Framework.Gameplay.Animation.Timelines;

namespace Straylight.Editor.Core.Setups.Timelines;

/// <summary>What the Timelines view marks its lanes from as it lays them out: the setup's problems, and the places found on each binding's stand-in.</summary>
internal sealed record LaneWarnings(IReadOnlyList<TimelineProblem> Problems, Dictionary<string, IReadOnlyList<string>> Places);
