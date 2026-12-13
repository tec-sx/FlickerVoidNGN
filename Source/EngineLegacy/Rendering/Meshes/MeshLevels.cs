namespace FlickerVoid.EngineLegacy.Rendering.Meshes;

/// <summary>A model's levels of detail (<see cref="MeshLods"/>): how many there are and the parts each draws, by their place in the model.</summary>
public sealed class MeshLevels
{
    private readonly int[][] _levels;

    public MeshLevels(int[][] levels)
    {
        _levels = levels;
    }

    public int Count => _levels.Length;

    /// <summary>One level drawing every one of the model's parts.</summary>
    public static MeshLevels Whole(int partCount)
    {
        int[] parts = new int[partCount];
        for (int part = 0; part < partCount; part++)
        {
            parts[part] = part;
        }

        return new MeshLevels([parts]);
    }

    public ReadOnlySpan<int> PartsAt(int level) => _levels[level];

    /// <summary>Whether the level draws the model's part.</summary>
    public bool Draws(int level, int part) => Array.IndexOf(_levels[level], part) >= 0;
}
