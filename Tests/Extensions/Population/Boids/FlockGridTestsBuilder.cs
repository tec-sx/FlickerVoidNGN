using System.Numerics;

namespace Straylight.Extensions.Boids.Tests;

/// <summary>Boids at places of a test's choice, sorted into a grid.</summary>
internal sealed class FlockGridTestsBuilder
{
    private readonly List<Vector3> _places = new List<Vector3>();
    private float _sight = 1;

    public FlockGridTestsBuilder WithSight(float sight)
    {
        _sight = sight;
        return this;
    }

    public FlockGridTestsBuilder WithPlaces(int count, Vector3 size)
    {
        Random random = new Random(5);
        for (int i = 0; i < count; i++)
        {
            Vector3 share = new Vector3(random.NextSingle(), random.NextSingle(), random.NextSingle());
            _places.Add((share - new Vector3(0.5f)) * size);
        }

        return this;
    }

    public FlockGridTestsBuilder WithPlace(Vector3 place)
    {
        _places.Add(place);
        return this;
    }

    /// <summary>The boids in the grid's order, their size the number they were given in.</summary>
    public BoidRows Build(out FlockGrid grid)
    {
        BoidRows given = new BoidRows(_places.Count);
        for (int i = 0; i < _places.Count; i++)
        {
            given.X[i] = _places[i].X;
            given.Y[i] = _places[i].Y;
            given.Z[i] = _places[i].Z;
            given.Scale[i] = i;
        }

        BoidRows sorted = new BoidRows(_places.Count);
        grid = new FlockGrid(_places.Count);
        grid.Sort(given, sorted, _sight);
        return sorted;
    }
}
