using System;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Extensions.Terrain.Ground;

/// <summary>The squares of a grid a ray passes over, seen from above, one after the other (Amanatides and Woo, 1987).</summary>
internal struct GridWalk
{
    /// <summary>The square the walk stands on.</summary>
    public int X;
    public int Z;

    /// <summary>How far along the ray it comes to the square and leaves it.</summary>
    public float Enter;
    public float Exit;

    private readonly int _countX;
    private readonly int _countZ;
    private readonly int _stepX;
    private readonly int _stepZ;
    private readonly float _acrossX;
    private readonly float _acrossZ;
    private readonly float _end;
    private float _nextX;
    private float _nextZ;
    private bool _begun;

    public GridWalk(in Ray ray, float side, int countX, int countZ, float enter, float exit)
    {
        _countX = countX;
        _countZ = countZ;
        _end = exit;
        Enter = enter;
        Exit = enter;
        Begin(ray.Origin.X, ray.Direction.X, side, countX, enter, out X, out _stepX, out _nextX, out _acrossX);
        Begin(ray.Origin.Z, ray.Direction.Z, side, countZ, enter, out Z, out _stepZ, out _nextZ, out _acrossZ);
        _begun = false;
    }

    /// <summary>Goes on to the next square; false past the last.</summary>
    public bool Next()
    {
        if (_begun)
        {
            if (Exit >= _end)
            {
                return false;
            }

            if (_nextX <= _nextZ)
            {
                X += _stepX;
                _nextX += _acrossX;
            }
            else
            {
                Z += _stepZ;
                _nextZ += _acrossZ;
            }

            if (X < 0 || X >= _countX || Z < 0 || Z >= _countZ)
            {
                return false;
            }
        }

        _begun = true;
        Enter = Exit;
        float leaves = MathF.Min(_nextX, _nextZ);
        Exit = MathF.Min(MathF.Max(leaves, Enter), _end);
        return true;
    }

    private static void Begin(float from, float way, float side, int count, float enter, out int square, out int step, out float next, out float across)
    {
        float place = (from + (way * enter)) / side;
        square = Math.Clamp((int)MathF.Floor(place), 0, count - 1);
        step = 1;
        if (way < 0)
        {
            step = -1;
        }

        if (way == 0)
        {
            next = float.MaxValue;
            across = 0;
            return;
        }

        int line = square + Math.Max(step, 0);
        next = ((line * side) - from) / way;
        across = side / MathF.Abs(way);
    }
}
