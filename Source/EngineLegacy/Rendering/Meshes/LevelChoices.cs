namespace FlickerVoid.EngineLegacy.Rendering.Meshes;

/// <summary>
/// The level of detail each mesh drew at in the frame before, by its render mesh's id, which <see cref="MeshLods.Pick"/> keeps
/// within its margin; a mesh not drawn in a frame is forgotten.
/// </summary>
internal sealed class LevelChoices
{
    private Dictionary<int, int> _before = [];
    private Dictionary<int, int> _now = [];

    /// <summary>Starts a frame: what the last frame chose becomes the frame before's.</summary>
    public void Begin()
    {
        (_before, _now) = (_now, _before);
        _now.Clear();
    }

    /// <summary>The level the mesh draws at this frame, <paramref name="size"/> high on screen, of the model's <paramref name="count"/>.</summary>
    public int Choose(int mesh, float size, int count)
    {
        int before = _before.GetValueOrDefault(mesh, -1);
        int level = MeshLods.Pick(size, before, count);
        _now[mesh] = level;
        return level;
    }
}
