using System;
using System.Numerics;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;
using Straylight.Engine.Threads;
using Straylight.Framework.Graphics.Batches;

namespace Straylight.Extensions.Boids;

/// <summary>
/// One flock: its boids about a home whose middle is the origin, moved a step at a time, and the copies an instance batch draws them
/// from. The same seed and steps fly the same way every time.
/// </summary>
internal sealed class Flock
{
    // Boids a worker takes at a time: about 15 µs of work.
    private const int BoidsAtOnce = 64;

    // A slow frame flies no further than this at once, so no boid is thrown out of its home.
    private const float LongestStep = 1f / 15;

    public readonly FlockDescription Description;

    /// <summary>The batch the copies were last given to.</summary>
    public BatchHandle Shown;

    private readonly BoidRows _boids;
    private readonly BoidRows _sorted;
    private readonly FlockGrid _grid;
    private readonly Instance[] _copies;

    public Flock(in FlockDescription description, ulong seed)
    {
        Description = description;
        int count = description.Count;
        _boids = new BoidRows(count);
        _sorted = new BoidRows(count);
        _grid = new FlockGrid(count);
        _copies = new Instance[count];
        Scatter(new SeededRandom(seed));
    }

    public ReadOnlySpan<Instance> Copies
    {
        get
        {
            return _copies;
        }
    }

    /// <summary>The size of a boid as a share of its batch's range, unrounded.</summary>
    public float GetScale(int boid)
    {
        return _boids.Scale[boid];
    }

    public void Step(float seconds, ThreadManager threads)
    {
        _grid.Sort(_boids, _sorted, Description.Sight);
        SteerJob job = new SteerJob();
        job.From = _sorted;
        job.To = _boids;
        job.Grid = _grid;
        job.Copies = _copies;
        job.Description = Description;
        job.Seconds = MathF.Min(seconds, LongestStep);
        threads.For(ref job, _boids.Count, BoidsAtOnce);
    }

    // Spread through the middle half of the home, all heading about the same way.
    private void Scatter(SeededRandom random)
    {
        float heading = random.NextSingle() * MathF.Tau;
        for (int i = 0; i < _boids.Count; i++)
        {
            Vector3 share = new Vector3(random.NextSingle(), random.NextSingle(), random.NextSingle());
            Vector3 place = (share - new Vector3(0.5f)) * 0.5f * Description.Size;
            float turn = heading + (random.NextSingle() - 0.5f);
            _boids.X[i] = place.X;
            _boids.Y[i] = place.Y;
            _boids.Z[i] = place.Z;
            _boids.VelocityX[i] = MathF.Sin(turn) * Description.Speed;
            _boids.VelocityZ[i] = MathF.Cos(turn) * Description.Speed;
            _boids.Scale[i] = random.NextSingle();
            _copies[i] = new Instance(place, turn, _boids.Scale[i], 0, 0);
        }
    }
}
