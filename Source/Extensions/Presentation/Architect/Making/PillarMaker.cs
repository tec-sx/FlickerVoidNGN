using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Presentation.Architect.Plans;
using Straylight.Framework.Presentation.Solids;

namespace Straylight.Extensions.Presentation.Architect.Making;

/// <summary>
/// Makes a storey's pillars, each standing from its floor to its height: a square post, or a round one of <see cref="RoundSides"/>
/// sides, in the building's space; and finds the outside corners where corner pillars stand.
/// </summary>
public sealed class PillarMaker
{
    public const int RoundSides = 16;

    private readonly ShellBuilder _shells = new ShellBuilder();
    private readonly Vector3[] _loop = new Vector3[RoundSides];

    /// <summary>The pillar of the width standing at the point across the floor; null for one of no width.</summary>
    public Solid? Make(PlanStorey storey, Vector2 at, float size, bool round)
    {
        float half = size / 2;
        if (half < 1e-4f)
        {
            return null;
        }

        int count = 4;
        if (round)
        {
            count = RoundSides;
            for (int i = 0; i < count; i++)
            {
                float angle = MathF.Tau * i / count;
                _loop[i] = new Vector3(at.X + (MathF.Cos(angle) * half), storey.Level, at.Y + (MathF.Sin(angle) * half));
            }
        }
        else
        {
            _loop[0] = new Vector3(at.X - half, storey.Level, at.Y - half);
            _loop[1] = new Vector3(at.X + half, storey.Level, at.Y - half);
            _loop[2] = new Vector3(at.X + half, storey.Level, at.Y + half);
            _loop[3] = new Vector3(at.X - half, storey.Level, at.Y + half);
        }

        _shells.Clear();
        ReadOnlySpan<Vector3> loop = new ReadOnlySpan<Vector3>(_loop, 0, count);
        Vector3 up = new Vector3(0, storey.Height, 0);
        _shells.AddPrism(loop, up);
        return _shells.Build();
    }

    /// <summary>Whether outside walls turn at the corner: two of them meet there and do not run straight on, or more than two meet.</summary>
    public static bool IsOutsideCorner(PlanStorey storey, PlanCorner corner)
    {
        int count = 0;
        Vector2 first = Vector2.Zero;
        Vector2 second = Vector2.Zero;
        List<PlanWall> walls = storey.Walls;
        for (int i = 0; i < walls.Count; i++)
        {
            PlanWall wall = walls[i];
            if (!wall.Outside || (wall.From != corner.Id && wall.To != corner.Id))
            {
                continue;
            }

            Vector2 way = PlanGeometry.GetLeaving(storey, wall, corner.Id);
            if (count == 0)
            {
                first = way;
            }
            else if (count == 1)
            {
                second = way;
            }

            count++;
        }

        if (count != 2)
        {
            return count > 2;
        }

        float straight = Vector2.Dot(first, second);
        return straight > -0.99f;
    }
}
