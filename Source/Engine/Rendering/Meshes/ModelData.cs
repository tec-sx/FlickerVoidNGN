namespace FlickerVoid.Engine.Rendering.Meshes;

/// <summary>An imported model: its mesh parts. A skinned model's rig and takes are the animation module's, in its own file.</summary>
public sealed record ModelData(IReadOnlyList<MeshPart> Parts);
