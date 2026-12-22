using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Threads;

namespace Straylight.Extensions.Boids;

/// <summary>
/// One step of a flock's boids: each keeps clear of those near it, flies the way those it sees fly and toward their middle (Reynolds'
/// three rules), and turns back about its home as it nears the edge. It reads the sorted boids and writes the moved ones, so ranges
/// touch nothing of each other's.
/// </summary>
internal struct SteerJob : IRangeJob
{
    // Each pull in shares of the flock's speed gained a second.
    private const float Apart = 4;
    private const float Along = 2;
    private const float Together = 1;
    private const float Home = 2;

    // The share of the pull home that goes sideways, so a boid flying straight out turns round the home rather than stopping.
    private const float Round = 0.6f;

    // The home pulls from this share of the way to its edge on.
    private const float Inner = 0.5f;

    private const float LeastSpeed = 0.75f;
    private const float MostSpeed = 1.25f;
    private const float MostClimb = 0.4f;

    public BoidRows From;
    public BoidRows To;
    public FlockGrid Grid;
    public Instance[] Copies;
    public FlockDescription Description;
    public float Seconds;

    public void Execute(int start, int end)
    {
        Span<FlockGrid.Row> rows = stackalloc FlockGrid.Row[FlockGrid.MostRows];
        float speed = Description.Speed;
        for (int i = start; i < end; i++)
        {
            Vector3 place = new Vector3(From.X[i], From.Y[i], From.Z[i]);
            Vector3 velocity = new Vector3(From.VelocityX[i], From.VelocityY[i], From.VelocityZ[i]);
            int count = Grid.FindRows(place.X, place.Y, place.Z, rows);
            Vector3 pull = SteerByOthers(place, velocity, rows.Slice(0, count)) + (SteerHome(place) * speed);
            velocity = Hold(velocity + (pull * Seconds), speed);
            place += velocity * Seconds;
            To.X[i] = place.X;
            To.Y[i] = place.Y;
            To.Z[i] = place.Z;
            To.VelocityX[i] = velocity.X;
            To.VelocityY[i] = velocity.Y;
            To.VelocityZ[i] = velocity.Z;
            To.Scale[i] = From.Scale[i];
            float turn = MathF.Atan2(velocity.X, velocity.Z);
            Copies[i] = new Instance(place, turn, From.Scale[i], 0, 0);
        }
    }

    private readonly Vector3 SteerByOthers(Vector3 place, Vector3 velocity, ReadOnlySpan<FlockGrid.Row> rows)
    {
        Vector256<float> x = Vector256.Create(place.X);
        Vector256<float> y = Vector256.Create(place.Y);
        Vector256<float> z = Vector256.Create(place.Z);
        Vector256<float> one = Vector256<float>.One;
        Vector256<float> farthest = Vector256.Create(Description.Sight * Description.Sight);
        Vector256<float> perSpacing = Vector256.Create(1 / (Description.Spacing * Description.Spacing));
        Vector256<float> seen = Vector256<float>.Zero;
        Vector256<float> towardX = Vector256<float>.Zero;
        Vector256<float> towardY = Vector256<float>.Zero;
        Vector256<float> towardZ = Vector256<float>.Zero;
        Vector256<float> awayX = Vector256<float>.Zero;
        Vector256<float> awayY = Vector256<float>.Zero;
        Vector256<float> awayZ = Vector256<float>.Zero;
        Vector256<float> alongX = Vector256<float>.Zero;
        Vector256<float> alongY = Vector256<float>.Zero;
        Vector256<float> alongZ = Vector256<float>.Zero;
        for (int row = 0; row < rows.Length; row++)
        {
            Vector256<int> last = Vector256.Create(rows[row].End);
            for (int k = rows[row].First; k < rows[row].End; k += Vector256<float>.Count)
            {
                Vector256<float> toX = Load(From.X, k) - x;
                Vector256<float> toY = Load(From.Y, k) - y;
                Vector256<float> toZ = Load(From.Z, k) - z;
                Vector256<float> square = (toX * toX) + (toY * toY) + (toZ * toZ);

                // Not itself, not out of sight, and not a boid past the row's end.
                Vector256<int> number = Vector256.Create(k) + Vector256<int>.Indices;
                Vector256<float> counts = Vector256.LessThan(square, farthest) & Vector256.GreaterThan(square, Vector256<float>.Zero);
                counts &= Vector256.LessThan(number, last).AsSingle();
                Vector256<float> near = Vector256.Max(one - (square * perSpacing), Vector256<float>.Zero) & counts;
                seen += one & counts;
                towardX += toX & counts;
                towardY += toY & counts;
                towardZ += toZ & counts;
                awayX -= toX * near;
                awayY -= toY * near;
                awayZ -= toZ * near;
                alongX += Load(From.VelocityX, k) & counts;
                alongY += Load(From.VelocityY, k) & counts;
                alongZ += Load(From.VelocityZ, k) & counts;
            }
        }

        float others = Vector256.Sum(seen);
        if (others == 0)
        {
            return Vector3.Zero;
        }

        float speed = Description.Speed;
        Vector3 toward = new Vector3(Vector256.Sum(towardX), Vector256.Sum(towardY), Vector256.Sum(towardZ)) / others;
        Vector3 away = new Vector3(Vector256.Sum(awayX), Vector256.Sum(awayY), Vector256.Sum(awayZ));
        Vector3 along = new Vector3(Vector256.Sum(alongX), Vector256.Sum(alongY), Vector256.Sum(alongZ)) / others;
        Vector3 together = toward * (Together * speed / Description.Sight);
        Vector3 apart = away * (Apart * speed / Description.Spacing);
        return together + apart + ((along - velocity) * Along);
    }

    // Toward the home's middle and round it to one side, the harder the nearer its edge, and up or down on its own.
    private readonly Vector3 SteerHome(Vector3 place)
    {
        Vector3 share = place / (Description.Size * 0.5f);
        Vector3 pull = Vector3.Zero;
        float out2 = (share.X * share.X) + (share.Z * share.Z);
        if (out2 > Inner * Inner)
        {
            float strength = Home * MathF.Min((MathF.Sqrt(out2) - Inner) / (1 - Inner), 2);
            float distance = MathF.Sqrt((place.X * place.X) + (place.Z * place.Z));
            float inX = -place.X / distance;
            float inZ = -place.Z / distance;
            pull.X = (inX + (inZ * Round)) * strength;
            pull.Z = (inZ - (inX * Round)) * strength;
        }

        float height = MathF.Abs(share.Y);
        if (height > Inner)
        {
            float strength = Home * MathF.Min((height - Inner) / (1 - Inner), 2);
            pull.Y = -MathF.CopySign(strength, place.Y);
        }

        return pull;
    }

    // A boid never stands still nor races, and climbs and dives gently.
    private static Vector3 Hold(Vector3 velocity, float speed)
    {
        velocity.Y = Math.Clamp(velocity.Y, -speed * MostClimb, speed * MostClimb);
        float now = velocity.Length();
        if (now == 0)
        {
            return new Vector3(0, 0, speed);
        }

        float held = Math.Clamp(now, speed * LeastSpeed, speed * MostSpeed);
        return velocity * (held / now);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector256<float> Load(float[] values, int from)
    {
        return Vector256.LoadUnsafe(ref MemoryMarshal.GetArrayDataReference(values), (nuint)from);
    }
}
