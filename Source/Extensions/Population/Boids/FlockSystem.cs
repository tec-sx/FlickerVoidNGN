using Straylight.Engine.Threads;
using Straylight.Framework;
using Straylight.Framework.Graphics.Batches;

namespace Straylight.Extensions.Boids;

/// <summary>The flocks' frame, before the picture: by game seconds, so they hold still while paused and while editing.</summary>
internal sealed class FlockSystem : GameSystem
{
    private readonly FlockTable _flocks;
    private readonly InstanceBatchTable _batches;
    private readonly ThreadManager _threads;

    public FlockSystem(FlockTable flocks, InstanceBatchTable batches, ThreadManager threads)
        : base("Boids")
    {
        _flocks = flocks;
        _batches = batches;
        _threads = threads;
        RunsWhilePaused = true;
        RunsWhileEditing = true;
    }

    public override void Update(in FrameTime time)
    {
        _flocks.Update(time.Seconds, _batches, _threads);
    }
}
