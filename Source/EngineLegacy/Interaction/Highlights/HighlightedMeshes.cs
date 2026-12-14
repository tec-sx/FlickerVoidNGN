using Arch.Core;

namespace FlickerVoid.EngineLegacy.Interaction.Highlights;

/// <summary>The materials a material highlight replaced, by entity, put back when the highlight ends.</summary>
internal sealed record HighlightedMeshes(List<(Entity Entity, string[]? Materials)> Replaced);
