using System;
using System.Numerics;
using Straylight.Extensions.Water.Waves;

namespace Straylight.Extensions.Water.Bodies;

/// <summary>Reads one body's water at a place: its still surface, then the waves on it.</summary>
internal static class WaterQuery
{
    /// <summary>The still water at x and z; false outside the body and before it was baked.</summary>
    public static bool TryFind(WaterBody body, float x, float z, out WaterPlace place)
    {
        place = new WaterPlace();
        WaterBed? bed = body.Bed;
        if (bed is null)
        {
            return false;
        }

        float column;
        float row;
        if (body.Course is null)
        {
            place.Height = body.Level;
            if (!body.Grid!.Find(x, z, out column, out row))
            {
                // The sea goes on past what is known of its bed.
                place.Depth = WaterBed.Deep;
                return body.Shape.Type == WaterShapeType.Sea;
            }

            bed.Sample(column, row, out place.Depth, out place.Flow);
            return true;
        }

        RiverCourse course = body.Course;
        float across;
        if (x < body.Box.Min.X || x > body.Box.Max.X || z < body.Box.Min.Z || z > body.Box.Max.Z || !course.Find(x, z, out column, out across))
        {
            return false;
        }

        int section = Math.Min((int)column, course.Count - 2);
        float share = column - section;
        float half = float.Lerp(course.HalfWidths[section], course.HalfWidths[section + 1], share);
        place.Share = across / half;
        if (MathF.Abs(place.Share) > 1)
        {
            return false;
        }

        place.Height = float.Lerp(course.Middles[section].Y, course.Middles[section + 1].Y, share);
        place.Along = column * course.Step;
        place.Speed = float.Lerp(course.Speeds[section], course.Speeds[section + 1], share);
        place.Down = course.Downs[section];
        place.Climb = course.Climbs[section];
        bed.Sample(column, (place.Share + 1) / 2 * (WaterBed.RiverRows - 1), out place.Depth, out place.Flow);
        return true;
    }

    /// <summary>The surface over the place with its waves at the time (<see cref="WaveFunction.ToWaveTime"/>).</summary>
    public static WaterSample Sample(WaterBody body, in WaterPlace place, Vector2 point, float time, float leastLength)
    {
        WaterSample sample = new WaterSample();
        sample.Body = body.Entity;
        sample.Velocity = new Vector3(place.Flow.X, 0, place.Flow.Y);
        float raised;
        if (body.Course is null)
        {
            float share = body.Share * WaveFunction.DepthShare(place.Depth, body.Look.Values.DampDepth);
            WavePoint wave = WaveFunction.Over(in body.Waves, share, point, time, leastLength);
            raised = wave.Offset.Y;
            sample.Normal = wave.Normal;
        }
        else
        {
            raised = RiverRipple.Height(in body.Waves, body.Look.Values.Ripple, place.Along, place.Share, place.Speed, time);
            Vector3 normal = new Vector3(-place.Down.X * place.Climb, 1, -place.Down.Y * place.Climb);
            sample.Normal = Vector3.Normalize(normal);
            sample.Velocity.Y = Vector2.Dot(place.Flow, place.Down) * place.Climb;
        }

        sample.Height = place.Height + raised;
        sample.Depth = place.Depth + raised;
        return sample;
    }

    /// <summary>Metres to the body's waterline, below 0 in its water; false far from it.</summary>
    public static bool TryGetShore(WaterBody body, float x, float z, out float distance)
    {
        distance = 0;
        WaterBed? bed = body.Bed;
        if (bed is null)
        {
            return false;
        }

        float column;
        float row;
        if (body.Course is null)
        {
            if (!body.Grid!.Find(x, z, out column, out row))
            {
                return false;
            }

            distance = bed.SampleShore(column, row);
            return true;
        }

        float across;
        if (!body.Course.Find(x, z, out column, out across))
        {
            return false;
        }

        // The bank is where the bed comes out of the water, seen straight across the course.
        int section = (int)MathF.Round(column);
        float half = body.Course.HalfWidths[section];
        int bank = 0;
        int step = 1;
        if (across > 0)
        {
            bank = bed.Rows - 1;
            step = -1;
        }

        for (int i = 0; i < bed.Rows / 2 && bed.Depths[(bank * bed.Columns) + section] <= 0; i++)
        {
            bank += step;
        }

        distance = MathF.Abs(across) - (MathF.Abs(FlowSolver.ToShare(bank)) * half);
        return true;
    }
}
