using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Straylight.Engine.Graphics.Scene;
using Straylight.Extensions.Senses.Awareness;
using Straylight.Extensions.Senses.Subjects;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Perception;

namespace Straylight.Extensions.Senses.Tests;

/// <summary>What many people sensing each other take: rays and samples within a frame's budget, everybody served, and no memory.</summary>
public sealed class SensesCostTests : IDisposable
{
    private readonly SensesExtensionTestsBuilder _builder = new SensesExtensionTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Theory]
    [InlineData(10)]
    [InlineData(100)]
    [InlineData(1000)]
    public void ACrowdSensesWithinTheFramesBudgetAndAllocatesNothing(int people)
    {
        Entity[] crowd = Crowd(people);
        PerceptionTable perception = _builder.Game.Navigation.Perception;
        SubjectTable subjects = _builder.Senses.Subjects;
        _builder.Run(2);
        for (int i = 0; i < people; i++)
        {
            SubjectState state;
            bool looked = false;
            for (int k = 0; k < people && !looked; k++)
            {
                looked = perception.CanSee(crowd[k], crowd[i]);
            }

            if (looked)
            {
                subjects.TryGet(crowd[i], out state).Should().BeTrue();
                state.Visibility.Should().BeGreaterThan(0);
            }
        }

        int looks = 0;
        int rays = 0;
        int samples = 0;
        int most = 0;
        int mostSamples = 0;
        Straylight.Framework.Game game = _builder.Game;
        long allocated = Allocations.Least(() =>
        {
            looks = 0;
            rays = 0;
            samples = 0;
            for (int frame = 0; frame < 120; frame++)
            {
                game.Engine.Time.Advance(TimeSpan.FromSeconds(SensesExtensionTestsBuilder.FrameSeconds));
                game.RunFrame();
                looks += perception.Looks;
                rays += perception.Rays;
                most = Math.Max(most, perception.Rays);
                samples += subjects.Samples;
                mostSamples = Math.Max(mostSamples, subjects.Samples);
            }
        });

        allocated.Should().Be(0);
        mostSamples.Should().BeLessThanOrEqualTo(_builder.Senses.Settings.SamplesPerFrame);
        most.Should().BeLessThan(perception.RaysPerFrame + 100);
        mostSamples.Should().BeLessThanOrEqualTo(5 + (people / 5), "a crowd is not sampled all at once");
        string? file = Environment.GetEnvironmentVariable("SENSES_COST");
        if (file is not null)
        {
            List<double> times = Measure(game);
            _builder.Senses.Hold(_builder.Tag("Hold.Dialogue"), true);
            List<double> held = Measure(game);
            int records = 0;
            for (int i = 0; i < people; i++)
            {
                records += _builder.Awareness.GetRecords(crowd[i]).Length;
            }

            File.AppendAllText(file, string.Create(CultureInfo.InvariantCulture, $"{people} people: looks {looks / 120.0:0.0}, rays {rays / 120.0:0.0} (most {most}), samples {samples / 120.0:0.0} (most {mostSamples}) a frame, records {records}; whole frame best {times[0]:0.000} ms, median {times[times.Count / 2]:0.000} ms; senses held best {held[0]:0.000} ms, median {held[held.Count / 2]:0.000} ms; {allocated} B in 120 frames\n"));
        }
    }

    private static List<double> Measure(Straylight.Framework.Game game)
    {
        List<double> times = new List<double>();
        for (int frame = 0; frame < 300; frame++)
        {
            game.Engine.Time.Advance(TimeSpan.FromSeconds(SensesExtensionTestsBuilder.FrameSeconds));
            long start = Stopwatch.GetTimestamp();
            game.RunFrame();
            times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }

        times.Sort();
        return times;
    }

    // People two metres apart, each looking its own way with usual eyes, a lamp to every ten and a wall to every twenty.
    private Entity[] Crowd(int people)
    {
        _builder.WithLight(0.2f).Build();
        Entity[] crowd = new Entity[people];
        int side = (int)MathF.Ceiling(MathF.Sqrt(people));
        SensesDescription senses = SensesDescription.Default();
        for (int i = 0; i < people; i++)
        {
            Vector3 place = new Vector3((i % side) * 2, 0, (i / side) * 2);
            Entity person = _builder.Keeper(place, PerceiverDescription.Default(), in senses);
            _builder.Game.Navigation.Perception.AddPerceivable(person, 1.4f, _builder.Tag("Perceivable.Person"));
            _builder.Game.Transforms.SetWorld(person, place, Quaternion.CreateFromAxisAngle(Vector3.UnitY, i * 2.4f));
            crowd[i] = person;
            if (i % 10 == 0)
            {
                Entity lamp = _builder.Place(place + new Vector3(1, 3, 1));
                PointLight light = PointLight.Default();
                light.Range = 6;
                light.Intensity = 3;
                light.CastsShadows = true;
                _builder.Game.Lighting.Lights.AddPoint(lamp, in light);
            }

            if (i % 20 == 0)
            {
                _builder.Wall(place + new Vector3(1, 1.5f, 0), new Vector3(0.1f, 1.5f, 1));
            }
        }

        return crowd;
    }
}
