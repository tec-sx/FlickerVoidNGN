using System.Numerics;

using Arch.Core;

using FlickerVoid.EditorLegacy.Core.Music;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music;

public sealed class ListenerAreasTests : IDisposable
{
    private readonly ListenerAreasTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void ListsWhatTheMusicAreasTheListenerStandsInAskForOnceEach()
    {
        _builder.WithArea("Inn Room", new Vector3(0, 0, 0), "Music.Street.Inn", "Music.Drums");
        _builder.WithArea("Counter", new Vector3(2, 0, 0), "Music.Drums", "Music.Hats");
        _builder.WithArea("Cellar", new Vector3(40, 0, 0), "Music.Cellar");
        _builder.WithListener(new Vector3(1, 0.5f, 1));

        IReadOnlyList<string> asks = ListenerAreas.FindAsks(_builder.World);

        asks.Should().Equal("Music.Drums", "Music.Hats", "Music.Street.Inn");
    }

    [Fact]
    public void HearsNothingWithoutAListenerOrOutsideEveryArea()
    {
        _builder.WithArea("Inn Room", Vector3.Zero, "Music.Street.Inn");

        ListenerAreas.FindListener(_builder.World).Should().BeNull();
        ListenerAreas.FindAsks(_builder.World).Should().BeEmpty();

        Entity fox = _builder.WithListener(new Vector3(20, 0, 0));

        ListenerAreas.FindListener(_builder.World).Should().Be(fox);
        ListenerAreas.FindAsks(_builder.World).Should().BeEmpty();
    }

    [Fact]
    public void StandsTheListenerAtTheMiddleOfAnAreasFloor()
    {
        Entity area = _builder.WithArea("Inn Room", new Vector3(4, 1, 2), "Music.Street.Inn");

        Vector3 point = ListenerAreas.FindStandingPoint(_builder.World, area);

        point.Should().Be(new Vector3(4, 1, 2));
        _builder.WithListener(point);
        ListenerAreas.FindAsks(_builder.World).Should().Equal("Music.Street.Inn");
    }
}
