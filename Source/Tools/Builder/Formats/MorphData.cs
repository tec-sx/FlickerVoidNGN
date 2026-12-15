using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Framework.Gameplay.Animation.Clips;

namespace FlickerVoid.Tools.Builder.Formats;

/// <summary>
/// A skinned part's morph targets as sparse moves by vertex, which skinning adds before the joints move the vertex: each vertex's
/// run of <see cref="Deltas"/> starts at its entry in <see cref="Starts"/> and ends where the next vertex's starts, one more start
/// than vertices; a vertex no morph moves has an empty run. Each entry names one of the model's morphs
/// (<see cref="ModelData.Morphs"/>), weighed by the pose's weight for it.
/// </summary>
public sealed record MorphData(int[] Starts, MorphDelta[] Deltas)
{
    /// <summary>The entries of the vertex's run.</summary>
    public ReadOnlySpan<MorphDelta> GetRun(int vertex) => Deltas.AsSpan(Starts[vertex], Starts[vertex + 1] - Starts[vertex]);
}
