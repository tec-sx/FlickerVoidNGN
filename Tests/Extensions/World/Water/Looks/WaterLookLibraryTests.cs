using System.Numerics;
using AwesomeAssertions;
using Straylight.Extensions.Water.Looks;
using Xunit;

namespace Straylight.Extensions.Water.Tests.Looks;

public sealed class WaterLookLibraryTests : IDisposable
{
    private const string Path = "Water/Lake.slwater";

    private WaterLookLibraryTestsBuilder _builder = new WaterLookLibraryTestsBuilder();

    [Fact]
    public void AnEmptyFileIsWaterAtItsDefaults()
    {
        _builder.Files!.Add(Path, "{}");

        WaterLook look = _builder.Build().Find(Path);

        look.Wavelength.Should().Be(6);
        look.Height.Should().Be(0.25f);
        look.Values.Paint.Should().Be(0.6f);
        look.Values.Absorption.Should().Be(new Vector3(0.45f, 0.09f, 0.06f));
        look.MistDensity.Should().Be(0);
        _builder.Told.Should().BeEmpty();
    }

    [Fact]
    public void AFileChangesWhatItNamesAndLeavesTheRest()
    {
        _builder.Files!.Add(Path, """
            {
              "waves": { "wavelength": 28, "seed": 7 },
              "color": { "scatter": [0.1, 0.2, 0.3] },
              "foam": { "crest": 1.1 },
              "sounds": { "loop": "Sounds/Sea.wav" },
            }
            """);

        WaterLook look = _builder.Build().Find(Path);

        look.Wavelength.Should().Be(28);
        look.Seed.Should().Be(7);
        look.Height.Should().Be(0.25f);
        look.Values.Scatter.Should().Be(new Vector3(0.1f, 0.2f, 0.3f));
        look.Values.FoamCrest.Should().Be(1.1f);
        look.LoopSound.Should().Be("Sounds/Sea.wav");
        _builder.Told.Should().BeEmpty();
    }

    [Fact]
    public void NumbersOutsideTheirRangeAreToldAndHeldToIt()
    {
        _builder.Files!.Add(Path, """{ "waves": { "height": 40 }, "color": { "absorption": [1, 2, -3] }, "surface": { "paint": 0 } }""");

        WaterLook look = _builder.Build().Find(Path);

        look.Height.Should().Be(WaterLook.MostHeight);
        look.Values.Absorption.Should().Be(new Vector3(1, 2, 0));
        look.Values.Paint.Should().Be(0.2f);
        _builder.Told.Should().HaveCount(3).And.OnlyContain(line => line.Contains(Path));
    }

    [Fact]
    public void AMisspelledFieldIsTold()
    {
        _builder.Files!.Add(Path, """{ "waves": { "wavelenght": 4 } }""");

        _builder.Build().Find(Path);

        _builder.Told.Should().ContainSingle().Which.Should().Contain("wavelenght");
    }

    [Fact]
    public void AMissingOrBrokenFileIsToldOnceAndIsWaterStill()
    {
        _builder.Files!.Add("Water/Broken.slwater", "{ not json");
        WaterLookLibrary library = _builder.Build();

        WaterLook missing = library.Find("Water/None.slwater");
        library.Find("Water/None.slwater").Should().BeSameAs(missing);
        WaterLook broken = library.Find("Water/Broken.slwater");

        missing.Wavelength.Should().Be(6);
        broken.Wavelength.Should().Be(6);
        _builder.Told.Should().HaveCount(2);
    }

    [Fact]
    public void AChangedFileIsReadAgain()
    {
        _builder.Files!.Add(Path, """{ "waves": { "height": 0.5 } }""");
        WaterLookLibrary library = _builder.Build();
        library.Find(Path).Height.Should().Be(0.5f);
        int version = library.Version;

        _builder.Files.Change(Path, """{ "waves": { "height": 0.7 } }""");
        _builder.Resources.DeliverChanges();

        library.Version.Should().Be(version + 1);
        library.Find(Path).Height.Should().Be(0.7f);
    }

    [Fact]
    public void TheLooksThatShipReadWithNothingToTell()
    {
        _builder.Dispose();
        _builder = WaterLookLibraryTestsBuilder.OverTheLooksAsBuilt();
        WaterLookLibrary library = _builder.Build();
        string[] names = { "CalmLake", "MountainRiver", "GreySea", "CityCanal", "Sewage", "Swamp" };

        List<float> lengths = new List<float>();
        foreach (string name in names)
        {
            lengths.Add(library.Find("Looks/" + name + WaterLook.Extension).Wavelength);
        }

        lengths.Should().Equal(5, 6, 28, 2.5f, 1.5f, 2);
        _builder.Told.Should().BeEmpty();
    }

    public void Dispose()
    {
        _builder.Dispose();
    }
}
