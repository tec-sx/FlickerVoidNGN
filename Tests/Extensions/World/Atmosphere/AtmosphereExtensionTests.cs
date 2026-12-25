using System.Numerics;
using Straylight.Framework;
using Straylight.Framework.Direction.Moods;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Atmosphere.Tests;

public sealed class AtmosphereExtensionTests : IDisposable
{
    private const string Day = """
        { "values": {
            "sunIntensity": { "keys": [ { "time": 6, "value": 0, "ease": "linear" }, { "time": 12, "value": 3, "ease": "linear" }, { "time": 18, "value": 0, "ease": "linear" } ] },
            "fogColor": { "keys": [ { "time": 12, "value": [0.2, 0.4, 0.6] } ] }
        } }
        """;

    private readonly AtmosphereExtensionTestsBuilder _builder = new AtmosphereExtensionTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void TheScenesDayLaysTheHoursLightFromItsStartHour()
    {
        _builder.WithFile("Environments/Yard.slenv", Day).WithScene(Scene(0, 12)).Build();
        _builder.Run();

        _builder.Game.Clock.Day.Should().Be(1);
        _builder.Game.Clock.Hour.Should().Be(12);
        _builder.Direction.Mood.Current.SunIntensity.Should().BeApproximately(3, 1e-4f);
        Vector3.Distance(_builder.Direction.Mood.Current.FogColor, new Vector3(0.2f, 0.4f, 0.6f)).Should().BeLessThan(1e-4f);
    }

    [Fact]
    public void TheScenesDayStartsOnItsStartDaySoTheMoonCanBeOld()
    {
        string scene = Scene(0, 21).Replace("\"latitude\": 45", "\"latitude\": 45, \"startDay\": 10");
        _builder.WithFile("Environments/Yard.slenv", Day).WithScene(scene).Build();
        _builder.Run();

        _builder.Game.Clock.Day.Should().Be(10);
        _builder.Game.Clock.Hour.Should().Be(21);
        string row = _builder.Write(_builder.Find("0000000000000001"), "sceneEnvironment");
        row.Should().Contain("\"startDay\":10");
    }

    [Fact]
    public void WhileEditingTheScenesDayShowsItsStartHourAndTheClockHolds()
    {
        _builder.WithFile("Environments/Yard.slenv", Day).WithScene(Scene(3600, 12)).Editing().Build();
        _builder.Run(1.5f);

        _builder.Game.IsPlaying.Should().BeFalse();
        _builder.Game.Clock.Hour.Should().Be(12);
        _builder.Direction.Mood.Current.SunIntensity.Should().BeApproximately(3, 1e-4f);
    }

    [Fact]
    public void TheClockRunsAtTheScenesSpeedAndTheLightAndTheFactsFollowIt()
    {
        _builder.WithFile("Environments/Yard.slenv", Day).WithScene(Scene(3600, 9)).Build();
        _builder.Run();
        float morning = _builder.Direction.Mood.Current.SunIntensity;

        _builder.Run(1.5f);

        morning.Should().BeApproximately(1.5f, 0.05f);
        _builder.Game.Clock.Hour.Should().BeApproximately(10.5f, 0.05f);
        _builder.Direction.Mood.Current.SunIntensity.Should().BeApproximately(2.25f, 0.05f);
        _builder.Game.Facts.Get(_builder.Tag("Time.Hour")).AsInt.Should().Be(10);
        _builder.Game.Facts.Get(_builder.Tag("Time.Day")).AsInt.Should().Be(1);
    }

    [Fact]
    public void ANewGameThatStartsAtTheHourTheLastOneEndedAtKnowsTheHour()
    {
        _builder.WithFile("Environments/Yard.slenv", Day).WithScene(Scene(0, 12)).Build();
        _builder.Run();

        _builder.Game.Saves.Reset();
        _builder.Run(0.1f);

        _builder.Game.Clock.Hour.Should().Be(12);
        _builder.Game.Facts.Get(_builder.Tag("Time.Hour")).AsInt.Should().Be(12);
        _builder.Game.Facts.Get(_builder.Tag("Time.Day")).AsInt.Should().Be(1);
    }

    [Fact]
    public void TheSunPathTurnsTheSunHighAtNoonAndBelowTheGroundAtMidnight()
    {
        _builder.WithFile("Environments/Yard.slenv", Day).WithScene(Scene(0, 12)).Build();
        _builder.Run();
        Vector3 noon = _builder.Direction.Mood.Current.SunDirection;

        _builder.Game.Clock.Set(1, 0);
        _builder.Run();

        noon.Y.Should().BeLessThan(-0.5f, "the light falls from high up");
        _builder.Direction.Mood.Current.SunDirection.Y.Should().BeGreaterThan(0, "the sun is under the ground");
    }

    [Fact]
    public void TheLayerIsWrittenOnlyWhenTheHourMoves()
    {
        _builder.WithFile("Environments/Yard.slenv", Day).WithScene(Scene(0, 12)).Build();
        _builder.Run();
        long writes = _builder.Light.Writes;

        _builder.Run(0.5f);

        _builder.Light.Writes.Should().Be(writes);
    }

    [Fact]
    public void TheHoursLightLiesUnderEveryOtherLayer()
    {
        _builder.WithFile("Environments/Yard.slenv", Day).WithScene(Scene(0, 12)).Build();
        _builder.Run();
        MoodFile story = new MoodFile("Story");
        story.Name(MoodValues.SunIntensity);
        story.Values.SetNumber(MoodValues.SunIntensity, 0.5f);

        _builder.Direction.Mood.AddLayer(story, 1, MoodDirector.StoryPriority, 0);
        _builder.Run();

        _builder.Direction.Mood.Current.SunIntensity.Should().BeApproximately(0.5f, 1e-4f);
    }

    [Fact]
    public void ValuesThatAreNotTheWorldsLightAreToldAndLeftOut()
    {
        string file = """
            { "values": {
                "bloom": { "keys": [ { "time": 0, "value": 1 } ] },
                "sunDirection": { "keys": [ { "time": 0, "value": [0, -1, 0] } ] },
                "sunIntensiy": { "keys": [ { "time": 0, "value": 1 } ] },
                "ambient": { "keys": [ { "time": 0, "value": 0.25 } ] }
            } }
            """;
        _builder.WithFile("Environments/Yard.slenv", file).WithScene(Scene(0, 12)).Build();
        _builder.Run();

        string log = _builder.LogText();
        log.Should().Contain("bloom").And.Contain("sunDirection").And.Contain("sunIntensiy");
        _builder.Light.File!.Count.Should().Be(1);
        _builder.Direction.Mood.Current.Ambient.Should().BeApproximately(0.25f, 1e-4f);
    }

    [Fact]
    public void AKeyOutsideWhatItsValueTakesIsToldAndHeldAtItsEdge()
    {
        string file = """
            { "values": {
                "shadowDarkness": { "keys": [ { "time": 0, "value": 3 } ] },
                "sunIntensity": { "keys": [ { "time": 0, "value": -2 } ] }
            } }
            """;
        _builder.WithFile("Environments/Yard.slenv", file).WithScene(Scene(0, 12)).Build();
        _builder.Run();

        string log = _builder.LogText();
        log.Should().Contain("Environments/Yard.slenv: shadowDarkness's key: value 3 is outside what it takes (from 0 to 1), so 1 is used.");
        log.Should().Contain("Environments/Yard.slenv: sunIntensity's key: value -2 is outside what it takes (at least 0), so 0 is used.");
        _builder.Direction.Mood.Current.ShadowDarkness.Should().BeApproximately(1, 1e-4f);
        _builder.Direction.Mood.Current.SunIntensity.Should().BeApproximately(0, 1e-4f);
    }

    [Fact]
    public void ASceneWithoutADayLeavesTheMoodAsItIs()
    {
        _builder.WithScene("""{ "entities": [ { "id": "0000000000000001", "name": "Yard" } ] }""").Build();
        int layers = _builder.Direction.Mood.LayerCount;

        _builder.Run();

        _builder.Direction.Mood.LayerCount.Should().Be(layers);
        _builder.Light.File.Should().BeNull();
    }

    [Fact]
    public void AGameWithoutPresentationReadsTheDayAndItsClockStillRuns()
    {
        _builder.WithFile("Environments/Yard.slenv", Day).WithScene(Scene(3600, 9)).WithoutPresentation().Build();
        _builder.Run(1);

        _builder.Extension.Light.Should().BeNull();
        _builder.Game.Clock.Hour.Should().BeApproximately(10, 0.05f);
    }

    [Fact]
    public void TheScenesDayIsWrittenAsItsFileHoldsIt()
    {
        _builder.WithFile("Environments/Yard.slenv", Day).WithScene(Scene(60, 18)).Build();

        string row = _builder.Write(_builder.Find("0000000000000001"), "sceneEnvironment");

        row.Should().Contain("\"environment\":\"Environments/Yard.slenv\"").And.Contain("\"speed\":60").And.Contain("\"startHour\":18");
    }

    private static string Scene(float speed, float startHour)
    {
        return "{ \"entities\": [ { \"id\": \"0000000000000001\", \"name\": \"Yard\", \"sceneEnvironment\": { \"environment\": \"Environments/Yard.slenv\", "
            + "\"speed\": " + speed.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + ", \"startHour\": " + startHour.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + ", \"latitude\": 45 } } ] }";
    }

    [Fact]
    public void AGameWithoutPresentationHasTheSameFactsOfTheHour()
    {
        _builder.WithoutPresentation().WithScene(Scene(3600, 9)).Build();

        _builder.Run(1.5f);

        _builder.Game.Facts.Get(_builder.Tag("Time.Hour")).AsInt.Should().Be(10);
        _builder.Game.Facts.Get(_builder.Tag("Time.Day")).AsInt.Should().Be(1);
    }

    [Fact]
    public void OfTwoDaysTheLastToStartIsSeenAndTheOneBeforeComesBackAsItLeaves()
    {
        string scene = """
            { "entities": [
              { "id": "0000000000000001", "name": "Yard", "sceneEnvironment": { "environment": "Environments/Yard.slenv", "speed": 60, "startHour": 12 } },
              { "id": "0000000000000002", "name": "Dream", "sceneEnvironment": { "environment": "Environments/Dream.slenv", "speed": 0 } } ] }
            """;
        string dream = """{ "values": { "sunIntensity": { "keys": [ { "time": 0, "value": 9 } ] } } }""";
        _builder.WithFile("Environments/Yard.slenv", Day).WithFile("Environments/Dream.slenv", dream).WithScene(scene).Build();
        _builder.Game.Clock.Speed.Should().Be(0);
        _builder.Run();
        float dreamt = _builder.Direction.Mood.Current.SunIntensity;

        _builder.Game.Entities.Destroy(_builder.Game.Names.Find(new EntityId(2)));
        _builder.Run(0.1f);
        float woken = _builder.Direction.Mood.Current.SunIntensity;
        float speed = _builder.Game.Clock.Speed;
        _builder.Game.Entities.Destroy(_builder.Game.Names.Find(new EntityId(1)));
        _builder.Run(0.1f);

        dreamt.Should().BeApproximately(9, 1e-3f);
        woken.Should().BeApproximately(3, 0.1f);
        speed.Should().Be(60);
        _builder.Game.Clock.Speed.Should().Be(0, "it ran at none before a scene set one");
    }

    [Fact]
    public void AContentCheckReadsAnEnvironmentNoSceneNames()
    {
        _builder.WithFile("Environments/Lost.slenv", "{ \"nobodyReads\": 1 }").Build();

        long problems = ContentCheck.Run(_builder.Game);

        problems.Should().Be(1);
        _builder.LogText().Should().Contain("Environments/Lost.slenv");
    }
}
