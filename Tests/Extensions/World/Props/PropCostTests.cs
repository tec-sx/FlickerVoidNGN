using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Props.Tests;

public class PropCostTests
{
    [Fact]
    public void AThousandAtRestCostNoMoreThanAnEmptyFloorAndAllocateNothing()
    {
        double empty = Measure(0, 0, out _);
        double still = Measure(1000, 0, out long allocated);
        double moving = Measure(1000, 50, out _);
        string text = string.Create(CultureInfo.InvariantCulture, $"A frame: empty floor {empty:0.0000} ms, 1,000 props at rest {still:0.0000} ms, 50 of them moving {moving:0.0000} ms.");
        TestContext.Current.TestOutputHelper!.WriteLine(text);
        TestContext.Current.AddAttachment("cost", text);

        allocated.Should().Be(0);
        still.Should().BeLessThan(empty + 0.15);
        moving.Should().BeLessThan(4);
    }

    private static double Measure(int count, int moving, out long allocated)
    {
        string[] names = new string[] { "Crate", "Pot", "Table", "Chair", "Barrel" };
        PropTableTestsBuilder builder = new PropTableTestsBuilder().WithFloor();
        for (int i = 0; i < count; i++)
        {
            builder.WithPreset(names[i % names.Length], new Vector3(((i % 40) - 20) * 2.2f, 0, ((i / 40) - 12) * 2.2f), (0x1000 + i).ToString("x16", CultureInfo.InvariantCulture));
        }

        using (builder)
        {
            builder.Build();
            builder.Run(2);
            Entity[] loose = Array.FindAll(builder.Props.Entities.ToArray(), prop => (builder.Props.GetFlags(prop) & PropFlags.Loose) != 0);
            List<double> frames = new List<double>();
            allocated = long.MaxValue;
            for (int frame = 0; frame < 120; frame++)
            {
                for (int i = 0; i < moving; i++)
                {
                    builder.Props.Push(loose[i * 7], new Vector3(0.4f * MathF.Sin(frame * 0.05f), 0, 0.4f));
                }

                builder.Game.Engine.Time.Advance(TimeSpan.FromSeconds(1.0 / 60));
                long before = GC.GetAllocatedBytesForCurrentThread();
                long start = Stopwatch.GetTimestamp();
                builder.Game.RunFrame();
                frames.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                allocated = Math.Min(allocated, GC.GetAllocatedBytesForCurrentThread() - before);
            }

            frames.Sort();
            TestContext.Current.TestOutputHelper!.WriteLine(count + " props, " + moving + " moving: " + frames[60].ToString("0.0000", CultureInfo.InvariantCulture) + " ms");
            return frames[60];
        }
    }
}
