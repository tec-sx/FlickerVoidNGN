using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Straylight.Framework.Entities;
using static Straylight.Extensions.Acts.Tests.ActTableTestsBuilder;

namespace Straylight.Extensions.Acts.Tests;

/// <summary>What acts cost a frame, told in the test's output; only a bound far over it is held, as machines differ.</summary>
public class ActCostTests
{
    private const int Groups = 4;

    [Fact]
    public void FourActsOfFourWhoWalkCostLittleOverTheSameSixteenPeople()
    {
        double apart = Measure(false, out _);
        double act;
        double together = Measure(true, out act);
        string text = string.Create(CultureInfo.InvariantCulture, $"A frame: 16 people of whom 4 walk {apart:0.0000} ms, in four acts of four that walk {together:0.0000} ms; the acts' own step {act:0.0000} ms.");
        TestContext.Current.TestOutputHelper!.WriteLine(text);
        TestContext.Current.AddAttachment("cost", text);

        act.Should().BeLessThan(0.5);
    }

    // The median of 240 frames, and of the acts' own step in as many more.
    private static double Measure(bool acts, out double own)
    {
        ActTableTestsBuilder made = new ActTableTestsBuilder().WithAct(FourAbreast());
        for (int i = 0; i < Groups * 4; i++)
        {
            Vector3 place = new Vector3((((i / 4) % 2) * 7) - 3.5f + (((i % 4) - 1.5f) * 0.6f), 0, ((i / 8) * 7) - 6);
            made.WithPerson((0xb0 + i).ToString("x16", CultureInfo.InvariantCulture), place);
        }

        using ActTableTestsBuilder builder = made.Build();
        Entity[] people = new Entity[Groups * 4];
        for (int i = 0; i < people.Length; i++)
        {
            people[i] = builder.Find((0xb0 + i).ToString("x16", CultureInfo.InvariantCulture));
        }

        for (int group = 0; acts && group < Groups; group++)
        {
            Dictionary<string, Entity> given = new Dictionary<string, Entity> { ["Third"] = people[(group * 4) + 2], ["Fourth"] = people[(group * 4) + 3] };
            int run = builder.Acts.Start(Act, people[group * 4], people[(group * 4) + 1], given);
            builder.RunTo(run, ActStateType.Hold);
        }

        List<double> frames = new List<double>();
        List<double> steps = new List<double>();
        for (int frame = 0; frame < 240; frame++)
        {
            for (int group = 0; frame % 120 == 0 && group < Groups; group++)
            {
                Vector3 at = builder.Game.Transforms.GetWorldPosition(people[group * 4]);
                float way = frame == 0 ? 4 : -4;
                builder.Movers.MoveTo(people[group * 4], at + new Vector3(0, 0, way), false);
            }

            long start = Stopwatch.GetTimestamp();
            builder.Frame();
            frames.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            start = Stopwatch.GetTimestamp();
            builder.Acts.Update(0);
            steps.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }

        frames.Sort();
        steps.Sort();
        own = steps[steps.Count / 2];
        return frames[frames.Count / 2];
    }

    private static string FourAbreast()
    {
        string[] names = new string[] { "Lead", "Other", "Third", "Fourth" };
        string[] lanes = new string[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            string whom = names[(i + 1) % names.Length];
            lanes[i] = "{ \"binding\": \"" + names[i] + "\", \"kind\": \"reach\", \"clips\": [ { \"type\": \"reach\", \"limb\": \"Arm.Right\", \"target\": { \"binding\": \"" + whom + "\", \"place\": \"spine\" }, \"start\": 0, \"length\": 4 } ] }, "
                + "{ \"binding\": \"" + names[i] + "\", \"kind\": \"look\", \"clips\": [ { \"type\": \"look\", \"target\": { \"binding\": \"" + whom + "\", \"place\": \"spine\" }, \"start\": 1, \"length\": 2 } ] }";
        }

        return "{ \"roles\": [ { \"name\": \"Lead\" }, { \"name\": \"Other\" }, { \"name\": \"Third\", \"from\": \"given\" }, { \"name\": \"Fourth\", \"from\": \"given\" } ], \"spot\": { \"at\": \"Lead\", \"follows\": \"Lead\" }, \"versions\": [ "
            + "{ \"name\": \"Usual\", \"marks\": { \"Lead\": { \"at\": [0, 0] }, \"Other\": { \"at\": [0.6, 0] }, \"Third\": { \"at\": [1.2, 0] }, \"Fourth\": { \"at\": [1.8, 0] } }, \"enter\": { \"lanes\": [ " + Play("Lead", "Give.slclip", 0.5f) + " ] }"
            + Part("hold", lanes) + " } ] }";
    }
}
