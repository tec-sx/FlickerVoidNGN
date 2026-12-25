using System;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Terrain.Ground;

namespace Straylight.Extensions.Terrain.Brushes;

/// <summary>The samples under a stamp one after the other, each with how much the stamp weighs there; those it does not touch are passed over.</summary>
internal ref struct StampWalk
{
    /// <summary>Every sample in the stamp's square.</summary>
    public readonly SampleArea Area;

    /// <summary>The sample the walk stands on: its place in the ground's arrays, and by column and row.</summary>
    public int Sample;
    public int X;
    public int Z;

    /// <summary>What the stamp weighs there, above 0 to 1.</summary>
    public float Weight;

    private readonly Vector2 _middle;
    private readonly float _radius;
    private readonly float _falloff;
    private readonly float _cell;
    private readonly int _samplesX;

    public StampWalk(TerrainGrid grid, in BrushStamp stamp)
    {
        Vector2 reach = new Vector2(stamp.Radius);
        Area = grid.FindSamples(stamp.Centre - reach, stamp.Centre + reach);
        _middle = stamp.Centre - new Vector2(grid.Origin.X, grid.Origin.Z);
        _radius = stamp.Radius;
        _falloff = stamp.Falloff;
        _cell = grid.Cell;
        _samplesX = grid.SamplesX;
        X = Area.FirstX - 1;
        Z = Area.FirstZ;
        Sample = (Z * _samplesX) + X;
        Weight = 0;
    }

    /// <summary>Goes on to the next sample the stamp touches; false past the last.</summary>
    public bool Next()
    {
        if (Area.IsEmpty)
        {
            return false;
        }

        while (true)
        {
            X++;
            if (X > Area.LastX)
            {
                X = Area.FirstX;
                Z++;
                if (Z > Area.LastZ)
                {
                    return false;
                }
            }

            float awayX = (X * _cell) - _middle.X;
            float awayZ = (Z * _cell) - _middle.Y;
            float distance = MathF.Sqrt((awayX * awayX) + (awayZ * awayZ));
            Weight = Falloff.GetWeight(distance, _radius, _falloff);
            if (Weight > 0)
            {
                Sample = (Z * _samplesX) + X;
                return true;
            }
        }
    }
}
