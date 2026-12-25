using Straylight.Extensions.Foliage.Placing;
using Straylight.Framework;

namespace Straylight.Extensions.Foliage;

/// <summary>
/// Keeps the plants in step with the scenes and the ground, after the ground's own system, in play and while editing. A second one in
/// <see cref="FramePhaseType.Settled"/> places all of what a scene brought in this frame, before it is drawn.
/// </summary>
internal sealed class FoliageSystem : GameSystem
{
    private readonly FoliageTable _table;
    private readonly bool _afterLoads;

    public FoliageSystem(FoliageTable table, bool afterLoads)
        : base("Foliage")
    {
        _table = table;
        _afterLoads = afterLoads;
        RunsWhileEditing = true;
        RunsWhilePaused = true;
    }

    public override void Update(in FrameTime time)
    {
        _table.Update(_afterLoads);
    }
}
