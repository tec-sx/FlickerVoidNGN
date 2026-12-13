namespace FlickerVoid.EngineLegacy.Rendering.Meshes;

/// <summary>
/// An imported model: its mesh parts and the names of its morphs, which the parts' morph entries number and a pose weighs in the
/// same order. A skinned model's rig and takes are the animation module's, in its own file.
/// </summary>
public sealed record ModelData(IReadOnlyList<MeshPart> Parts)
{
    public IReadOnlyList<string> Morphs { get; init; } = [];
}
