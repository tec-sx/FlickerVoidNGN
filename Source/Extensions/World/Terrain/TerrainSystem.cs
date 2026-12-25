using Straylight.Framework;

namespace Straylight.Extensions.Terrain;

/// <summary>
/// Keeps the ground in step with what sculpts it, before the other extensions' Logic asks about it, in play and while editing. A second
/// one in <see cref="FramePhaseType.Settled"/> makes the whole of a ground a scene brought in this frame, before it is drawn.
/// </summary>
internal sealed class TerrainSystem : GameSystem
{
    private readonly TerrainTable _table;
    private readonly TerrainPathKind _paths;
    private readonly TerrainAreaKind _areas;
    private readonly bool _afterLoads;

    public TerrainSystem(TerrainTable table, TerrainPathKind paths, TerrainAreaKind areas, bool afterLoads)
        : base("Terrain")
    {
        _table = table;
        _paths = paths;
        _areas = areas;
        _afterLoads = afterLoads;
        RunsWhileEditing = true;
        RunsWhilePaused = true;
    }

    public override void Update(in FrameTime time)
    {
        _paths.Follow();
        _areas.Follow();
        if (_afterLoads)
        {
            _table.SettleLoaded();
            return;
        }

        _table.Update();
    }
}
