using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Editor.Core.Music;
using Straylight.Editor.Core.Scenes;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Tests.Music;

[Collection(Straylight.Editor.Tests.GameCollection.Name)]
public sealed class ListenerAreasTests : IDisposable
{
    private readonly ListenerAreasTestsBuilder _builder = new ListenerAreasTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ListsWhatTheMusicAreasTheListenerStandsInAskForOnceEach()
    {
        _builder.WithArea("Inn Room", new Vector3(0, 0, 0), "Music.Inn");
        _builder.WithArea("Counter", new Vector3(2, 0, 0), "Music.Drums");
        _builder.WithArea("Cellar", new Vector3(40, 0, 0), "Music.Cellar");
        _builder.WithListener(new Vector3(1, 0.5f, 1));
        EditorScene scene = _builder.Build();

        IReadOnlyList<string> asks = ListenerAreas.FindAsks(scene);

        asks.Should().Equal("Music.Drums", "Music.Inn");
    }

    [Fact]
    public void HearsNothingWithoutAListenerOrOutsideEveryArea()
    {
        _builder.WithArea("Inn Room", Vector3.Zero, "Music.Inn");
        _builder.WithEntity("Bell", new Vector3(1, 0, 0));
        EditorScene alone = _builder.Build();
        ListenerAreas.FindListener(alone).Should().BeNull();
        ListenerAreas.FindAsks(alone).Should().BeEmpty();
    }

    [Fact]
    public void FindsTheListenerByTheRoleTheAreasAreActivatedBy()
    {
        _builder.WithArea("Inn Room", Vector3.Zero, "Music.Inn");
        _builder.WithListener(new Vector3(20, 0, 0));
        EditorScene scene = _builder.Build();

        Entity? fox = ListenerAreas.FindListener(scene);

        fox.Should().NotBeNull();
        fox!.Name.Should().Be("Fox");
        ListenerAreas.FindAsks(scene).Should().BeEmpty("the fox stands outside the area");
    }

    [Fact]
    public void StandsTheListenerAtTheMiddleOfAnAreasFloor()
    {
        _builder.WithArea("Inn Room", new Vector3(4, 1, 2), "Music.Inn");
        _builder.WithListener(new Vector3(30, 0, 0));
        EditorScene scene = _builder.Build();
        Entity area = scene.Find("Inn Room")!;

        Vector3 point = ListenerAreas.FindStandingPoint(scene, area);

        point.Should().Be(new Vector3(4, -0.5f, 2));
        ListenerAreas.Holds(scene, area, point).Should().BeTrue();
    }

    [Fact]
    public void TakesOnlyTriggersUnderMusicForMusicAreas()
    {
        _builder.WithArea("Bell Yard", Vector3.Zero, "Area.BellYard");
        _builder.WithArea("Inn Room", Vector3.Zero, "Music.Inn");
        EditorScene scene = _builder.Build();

        List<Entity> areas = ListenerAreas.FindAreas(scene);

        areas.Should().ContainSingle().Which.Name.Should().Be("Inn Room");
        ListenerAreas.GetAsk(areas[0]).Should().Be("Music.Inn");
    }
}
