namespace Straylight.Framework.Tests.Sweeps;

public sealed class SweepTests
{
    [Fact]
    public void GivesEveryFieldInsideObjectsAndListsEachWrongValueTakesItOutAndMisspellsItOnce()
    {
        List<SweepCase> cases = Sweep.Cases("""{ "range": 4.5, "shake": { "position": 0.5 }, "keys": [ { "time": 1 } ] }""");

        List<string> paths = cases.Select(item => item.Path).Distinct().ToList();
        paths.Should().Equal("range", "shake", "shake.position", "keys", "keys.0.time");
        cases.Should().HaveCount(5 * (Sweep.WrongValues.Length + 2));
        Sweep.WrongValues.Should().HaveCount(18);
        cases.Should().Contain(item => item.Path == "keys.0.time" && item.Value == "\"x\"" && item.Json.Contains("\"time\":\"x\"") && item.WrongKind);
        cases.Should().Contain(item => item.Path == "range" && item.Value == "1e30" && !item.WrongKind);
        cases.Should().Contain(item => item.Path == "shake" && item.Value == "(taken out)" && !item.Json.Contains("shake"));
        cases.Should().Contain(item => item.Path == "range" && item.Value == Sweep.Misspelled && item.Json.Contains("\"rangex\":4.5") && item.WrongKind);
    }

    [Fact]
    public void CountsWhatThrewHungWasToldAndPassedSilentlyWithTheWrongKindsAmongThem()
    {
        SweepResult result = Sweep.Run("""{ "a": 1 }""", Classify, TimeSpan.FromSeconds(1));

        result.Cases.Should().Be(20);
        result.Thrown.Should().ContainSingle().Which.Should().StartWith("a = -1: InvalidOperationException");
        result.Hung.Should().ContainSingle().Which.Should().Be("a = 0");
        result.Told.Should().Be(1);
        result.Silent.Should().Be(17);
        result.SilentWrongKinds.Should().HaveCount(8);
    }

    private static bool Classify(SweepCase item)
    {
        if (item.Value == "-1")
        {
            throw new InvalidOperationException("wrong");
        }

        if (item.Value == "0")
        {
            Thread.Sleep(5000);
        }

        return item.Value == "\"x\"";
    }
}
