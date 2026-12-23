using System.Collections.Concurrent;
using Straylight.Framework.Tests.Sweeps;

namespace Straylight.Levels.Tests;

/// <summary>What the data files of every kit hold to: a wrong value is told, and the game starts and plays without it.</summary>
public sealed class DefinitionKindTests
{
    private static readonly string[] Words = new string[] { "gesture", "rounding", "op", "again" };

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(11)]
    [InlineData(12)]
    public void AWrongValueInAnyFieldIsToldAndTheGamePlaysOn(int sample)
    {
        SweepCase whole = new SweepCase("none", "none", DefinitionKindTestsBuilder.Samples[sample], false);
        DefinitionKindTestsBuilder.Play(sample, whole).Should().BeEmpty("the sample as it is has nothing wrong");
        ConcurrentBag<string> errors = new ConcurrentBag<string>();

        SweepResult result = Sweep.Run(DefinitionKindTestsBuilder.Samples[sample], item =>
        {
            string told = DefinitionKindTestsBuilder.Play(sample, item);
            if (told.Contains("Error ", StringComparison.Ordinal) || told.Contains("Critical ", StringComparison.Ordinal))
            {
                errors.Add(item + ": " + told);
            }

            return told.Length > 0;
        }, TimeSpan.FromSeconds(20));

        result.Thrown.Should().BeEmpty();
        result.Hung.Should().BeEmpty();
        errors.Should().BeEmpty();
        // A fact is compared to a number, a text or a switch, and a word of a list (a gesture, a rounding) may be named by its number.
        result.SilentWrongKinds.Should().OnlyContain(item => item.Contains(".value = true", StringComparison.Ordinal) || Words.Any(word => item.Contains(word + " = 0", StringComparison.Ordinal)));
    }
}
