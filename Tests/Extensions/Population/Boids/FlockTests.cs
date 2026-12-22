using System.Numerics;
using Straylight.Engine.Graphics.Scene;
using Straylight.Tests;

namespace Straylight.Extensions.Boids.Tests;

public sealed class FlockTests : IDisposable
{
    private readonly FlockTestsBuilder _builder = new FlockTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void StartsWithAsManyBoidsAsAskedSpreadInItsHome()
    {
        Flock flock = _builder.WithCount(200).WithSize(new Vector3(10, 4, 20)).Build();

        flock.Copies.Length.Should().Be(200);
        HashSet<Vector3> places = new HashSet<Vector3>();
        foreach (Instance copy in flock.Copies)
        {
            places.Add(copy.Position);
            Vector3 share = Vector3.Abs(copy.Position) / new Vector3(5, 2, 10);
            MathF.Max(share.X, MathF.Max(share.Y, share.Z)).Should().BeLessThanOrEqualTo(1);
        }

        places.Should().HaveCount(200);
    }

    [Fact]
    public void TheSameSeedFliesTheSameWayOnAnyNumberOfWorkers()
    {
        using FlockTestsBuilder other = new FlockTestsBuilder();
        _builder.WithCount(500).WithWorkers(0).Build();
        other.WithCount(500).WithWorkers(3).Build();

        _builder.Fly(5);
        other.Fly(5);

        _builder.Flock.Copies.ToArray().Should().Equal(other.Flock.Copies.ToArray());
    }

    [Fact]
    public void AnotherSeedFliesAnotherWay()
    {
        using FlockTestsBuilder other = new FlockTestsBuilder();
        _builder.WithSeed(1).Build();
        other.WithSeed(2).Build();

        _builder.Flock.Copies[0].Position.Should().NotBe(other.Flock.Copies[0].Position);
    }

    [Fact]
    public void NeighboursFlyTheSameWay()
    {
        _builder.WithCount(120).Build();

        _builder.Fly(20);

        Vector3[] ways = _builder.FlyAndMeasure();
        ReadOnlySpan<Instance> copies = _builder.Flock.Copies;
        float alike = 0;
        int pairs = 0;
        for (int i = 0; i < ways.Length; i++)
        {
            for (int j = 0; j < i; j++)
            {
                if (Vector3.Distance(copies[i].Position, copies[j].Position) < 1.5f)
                {
                    alike += Vector3.Dot(Vector3.Normalize(ways[i]), Vector3.Normalize(ways[j]));
                    pairs++;
                }
            }
        }

        pairs.Should().BeGreaterThan(60, "they fly together");
        (alike / pairs).Should().BeGreaterThan(0.9f);
    }

    [Fact]
    public void BoidsKeepApart()
    {
        _builder.WithCount(120).Build();

        _builder.Fly(20);

        ReadOnlySpan<Instance> copies = _builder.Flock.Copies;
        float total = 0;
        for (int i = 0; i < copies.Length; i++)
        {
            float nearest = float.MaxValue;
            for (int j = 0; j < copies.Length; j++)
            {
                if (i != j)
                {
                    nearest = MathF.Min(nearest, Vector3.Distance(copies[i].Position, copies[j].Position));
                }
            }

            total += nearest;
        }

        float mean = total / copies.Length;
        mean.Should().BeGreaterThan(FlockDescription.Default.Spacing * 0.5f);
    }

    [Fact]
    public void StaysAboutItsHome()
    {
        Flock flock = _builder.WithCount(150).WithSize(new Vector3(16, 5, 12)).Build();

        for (int second = 0; second < 120; second++)
        {
            _builder.Fly(1);
            foreach (Instance copy in flock.Copies)
            {
                Vector3 beyond = Vector3.Abs(copy.Position) - new Vector3(8, 2.5f, 6);
                MathF.Max(beyond.X, MathF.Max(beyond.Y, beyond.Z)).Should().BeLessThan(2, "second " + second);
            }
        }
    }

    [Fact]
    public void HoldsItsSpeedAndClimbsGently()
    {
        _builder.WithCount(100).Build();
        float speed = FlockDescription.Default.Speed;

        for (int second = 0; second < 20; second++)
        {
            _builder.Fly(1);
            foreach (Vector3 way in _builder.FlyAndMeasure())
            {
                way.Length().Should().BeInRange(speed * 0.7f, speed * 1.3f);
                MathF.Abs(way.Y).Should().BeLessThan(speed * 0.6f);
            }
        }
    }

    [Fact]
    public void ABoidFacesTheWayItFlies()
    {
        _builder.WithCount(60).Build();
        _builder.Fly(3);

        Vector3[] ways = _builder.FlyAndMeasure();

        for (int i = 0; i < ways.Length; i++)
        {
            Vector3 ahead = Vector3.TransformNormal(Vector3.UnitZ, Matrix4x4.CreateRotationY(_builder.Flock.Copies[i].Turn));
            Vector3 level = Vector3.Normalize(new Vector3(ways[i].X, 0, ways[i].Z));
            Vector3.Dot(ahead, level).Should().BeGreaterThan(0.99f);
        }
    }

    [Fact]
    public void ALoneBoidCirclesItsHome()
    {
        _builder.WithCount(1).Build();

        _builder.Fly(60);

        _builder.Flock.Copies[0].Position.Length().Should().BeInRange(0, 10);
    }

    [Fact]
    public void AStepMakesNoGarbage()
    {
        _builder.WithCount(300).Build();
        _builder.Fly(1);

        long made = Allocations.Least(() => _builder.Fly(1));

        made.Should().Be(0);
    }
}
