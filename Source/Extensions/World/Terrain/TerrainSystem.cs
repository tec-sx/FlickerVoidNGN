using Straylight.Framework;

namespace Straylight.Extensions.Terrain;

/// <summary>Keeps the ground in step with what sculpts it, before the other extensions' Logic asks about it, in play and while editing.</summary>
internal sealed class TerrainSystem : GameSystem
{
    private readonly TerrainTable _table;

    public TerrainSystem(TerrainTable table)
        : base("Terrain")
    {
        _table = table;
        RunsWhileEditing = true;
        RunsWhilePaused = true;
    }

    public override void Update(in FrameTime time)
    {
        _table.Update();
    }
}
