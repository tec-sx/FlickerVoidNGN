using System.Text;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Water.Tests;

public sealed class WaterKindTests : IDisposable
{
    private const string River = "{\"shape\":\"river\",\"look\":\"Extensions/Water/Looks/MountainRiver.slwater\",\"points\":[[12,31,4,5,0.8,1.2],[30,30.4,9,6,0.9,1]],\"carve\":false,\"bank\":1.5,\"sound\":true}";
    private const string Lake = "{\"shape\":\"lake\",\"look\":\"Extensions/Water/Looks/CalmLake.slwater\",\"heading\":40,\"outline\":[[-30,-18],[33,-9],[-6,24]],\"depth\":2,\"carve\":false,\"bank\":1.5,\"sound\":true}";
    private const string Sea = "{\"shape\":\"sea\",\"look\":\"Extensions/Water/Looks/GreySea.slwater\",\"heading\":250,\"shore\":1024,\"sound\":true}";
    private const string Floats = "{\"buoyancy\":1.4,\"linearDrag\":0.5,\"angularDrag\":0.05,\"wake\":1,\"extent\":[0,0,0]}";
    private const string Wades = "{\"floatDepth\":1.25,\"swims\":true}";

    private readonly WaterTableTestsBuilder _builder = new WaterTableTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Theory]
    [InlineData("water", River)]
    [InlineData("water", Lake)]
    [InlineData("water", Sea)]
    public void ARowIsWrittenAsItWasRead(string kind, string row)
    {
        _builder.WithScene(Entity(1, kind, row)).Editing().Build();
        _builder.Run(1);

        Write(kind).Should().Be(row);
        _builder.Warnings().Should().BeEmpty();
    }

    [Theory]
    [InlineData("floats", Floats, "\"rigidBody\": { \"kind\": \"dynamic\", \"mass\": 20, \"shape\": { \"box\": [0.4, 0.4, 0.4] } }")]
    [InlineData("wades", Wades, "\"mover\": { \"speed\": 1.5 }")]
    public void ARowBesideWhatItNeedsIsWrittenAsItWasRead(string kind, string row, string beside)
    {
        _builder.WithScene(Entity(1, kind, row + ", " + beside)).Editing().Build();
        _builder.Run(1);

        Write(kind).Should().Be(row);
        _builder.Warnings().Should().BeEmpty();
    }

    [Theory]
    [InlineData("floats", Floats, "dynamic rigidBody")]
    [InlineData("wades", Wades, "mover")]
    public void ARowWithoutWhatItNeedsIsTold(string kind, string row, string told)
    {
        _builder.WithScene(Entity(1, kind, row)).Editing().Build();

        _builder.Warnings().Should().Contain(told);
    }

    [Theory]
    [InlineData("{\"shape\":\"river\",\"points\":[[0,0,0,4,1,1]]}", "1 points")]
    [InlineData("{\"shape\":\"lake\",\"outline\":[[0,0],[1,1]]}", "2 points")]
    public void ABodyWithTooFewPointsIsToldAndLeftOut(string row, string told)
    {
        WaterTable waters = _builder.WithScene(Entity(1, "water", row)).Editing().Build();

        waters.Count.Should().Be(0);
        _builder.Warnings().Should().Contain(told);
    }

    [Fact]
    public void ASecondSeaIsToldAndLeftOut()
    {
        WaterTable waters = _builder.WithScene(Entity(1, "water", Sea) + ", " + Entity(2, "water", Sea)).Editing().Build();

        waters.Count.Should().Be(1);
        _builder.Warnings().Should().Contain("one sea");
    }

    private static string Entity(int id, string kind, string row)
    {
        return "{ \"id\": \"" + id.ToString("x16") + "\", \"name\": \"Thing " + id + "\", \"transform\": { \"position\": [0, 0, 0] }, \"" + kind + "\": " + row + " }";
    }

    private string Write(string key)
    {
        Entity entity = _builder.Game.Names.Find(EntityId.Parse("0000000000000001"));
        ComponentKind kind = _builder.Game.Components.Find(key)!;
        kind.Has(entity).Should().BeTrue();
        using MemoryStream stream = new MemoryStream();
        using (Utf8JsonWriter writer = new Utf8JsonWriter(stream))
        {
            kind.Write(entity, writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
