using System.Numerics;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Threads;

namespace Straylight.Extensions.Boids.Tests;

/// <summary>A flock flown on its own, with no game: forty boids at 4 m/s in a home 16 by 6 by 16 m unless told otherwise.</summary>
public sealed class FlockTestsBuilder : IDisposable
{
    public const float FrameSeconds = 1f / 60;

    private FlockDescription _description = FlockDescription.Default;
    private ulong _seed = 7;
    private int _workers;
    private Log? _log;
    private ThreadManager? _threads;
    private Flock? _flock;

    internal Flock Flock
    {
        get
        {
            return _flock!;
        }
    }

    public FlockTestsBuilder WithCount(int count)
    {
        _description.Count = count;
        return this;
    }

    public FlockTestsBuilder WithSize(Vector3 size)
    {
        _description.Size = size;
        return this;
    }

    public FlockTestsBuilder WithSeed(ulong seed)
    {
        _seed = seed;
        return this;
    }

    public FlockTestsBuilder WithWorkers(int workers)
    {
        _workers = workers;
        return this;
    }

    internal Flock Build()
    {
        _log = new Log(new LogOptions());
        _threads = new ThreadManager(_workers, _log.Category("Threads"));
        _flock = new Flock(in _description, _seed);
        return _flock;
    }

    public void Fly(float seconds)
    {
        int frames = (int)MathF.Round(seconds / FrameSeconds);
        for (int i = 0; i < frames; i++)
        {
            _flock!.Step(FrameSeconds, _threads!);
        }
    }

    /// <summary>The way each boid flew in the last frame, in metres a second.</summary>
    public Vector3[] FlyAndMeasure()
    {
        // A step sorts the boids by place, so each is found again by its size, which no two share here.
        Dictionary<float, Vector3> before = new Dictionary<float, Vector3>();
        ReadOnlySpan<Instance> copies = _flock!.Copies;
        for (int i = 0; i < copies.Length; i++)
        {
            before[_flock.GetScale(i)] = copies[i].Position;
        }

        Fly(FrameSeconds);
        Vector3[] ways = new Vector3[copies.Length];
        for (int i = 0; i < copies.Length; i++)
        {
            ways[i] = (_flock.Copies[i].Position - before[_flock.GetScale(i)]) / FrameSeconds;
        }

        return ways;
    }

    public void Dispose()
    {
        _threads?.Dispose();
        _log?.Dispose();
    }
}
