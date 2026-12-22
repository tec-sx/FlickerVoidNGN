using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Kits.Map.Markers;

namespace Straylight.Kits.Map.Tests;

public sealed class MapKitTests : IDisposable
{
    private const string Ada = MapKitTestsBuilder.Ada;
    private const string Inn = MapKitTestsBuilder.Inn;
    private const string Well = MapKitTestsBuilder.Well;

    private readonly MapKitTestsBuilder _builder = new MapKitTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void TheMapInUseIsTheOneUnderTheNavigatorAndAnAvailableInteriorWins()
    {
        _builder.Build();
        _builder.Run();

        string town = _builder.Maps.Layer!.Name;
        _builder.SetFact("Map.Cellar");
        _builder.Run();
        string cellar = _builder.Maps.Layer!.Name;
        _builder.Move(Ada, new Vector3(20, 0, 0));
        _builder.Run();

        town.Should().Be("Streets");
        cellar.Should().Be("Cellar");
        _builder.Maps.Layer!.Name.Should().Be("Streets");
    }

    [Fact]
    public void AMarkerToDiscoverShowsOnlyOnceTheNavigatorCameNearAndSetsItsFact()
    {
        _builder.Build();
        _builder.Run();

        bool before = _builder.Maps.IsVisible(_builder.Find(Well));
        bool innShown = _builder.Maps.IsVisible(_builder.Find(Inn));
        _builder.Move(Ada, new Vector3(6, 0, 0));
        _builder.Run();

        before.Should().BeFalse();
        innShown.Should().BeTrue();
        _builder.Maps.IsVisible(_builder.Find(Well)).Should().BeTrue();
        _builder.Game.Facts.GetBool(_builder.Game.Tags.Get("Found.Well")).Should().BeTrue();
    }

    [Fact]
    public void TheMapShowsItsMarkersWhereTheyLieOnThePicture()
    {
        _builder.Build();
        _builder.Run();
        Span<MapMarkerView> views = new MapMarkerView[8];

        int count = _builder.Maps.GetMapMarkers(views);

        count.Should().Be(1);
        views[0].Place.X.Should().BeApproximately(0.5f, 0.001f);
        views[0].Place.Y.Should().BeApproximately(0.3f, 0.001f);
        views[0].Name.Text.Should().Be("The Lantern");
        views[0].Icon.Should().Be("Icons/Inn.png");
    }

    [Fact]
    public void TheCompassGivesEachMarkerItsBearingFromTheWayFaced()
    {
        _builder.Build();
        _builder.Maps.Discover(_builder.Find(Well));
        _builder.Run();
        Span<CompassMark> marks = new CompassMark[8];

        int north = _builder.Maps.GetCompass(marks, new Vector3(0, 0, -1));
        float inn = marks[0].Bearing;
        float well = marks[1].Bearing;
        _builder.Maps.GetCompass(marks, new Vector3(1, 0, 0));

        north.Should().Be(2);
        inn.Should().BeApproximately(0, 0.001f);
        well.Should().BeApproximately(MathF.PI / 2, 0.001f);
        marks[0].Bearing.Should().BeApproximately(-MathF.PI / 2, 0.001f);
        marks[0].Distance.Should().BeApproximately(20, 0.001f);
    }

    [Fact]
    public void AMarkerOutOfItsCompassRangeIsLeftOffTheCompassUnlessItIsTheWaypoint()
    {
        _builder.Build();
        _builder.Maps.Discover(_builder.Find(Well));
        _builder.Move(Ada, new Vector3(-30, 0, 0));
        _builder.Run();
        Span<CompassMark> marks = new CompassMark[8];

        int far = _builder.Maps.GetCompass(marks, new Vector3(0, 0, -1));
        _builder.Apply("{ \"type\": \"trackMarker\", \"marker\": \"" + Well + "\" }");
        int tracked = _builder.Maps.GetCompass(marks, new Vector3(0, 0, -1));

        far.Should().Be(1);
        tracked.Should().Be(2);
        marks[1].Tracked.Should().BeTrue();
    }

    [Fact]
    public void ASaveKeepsWhatWasFoundAndTheWaypoint()
    {
        _builder.Build();
        _builder.Run();
        _builder.Apply("{ \"type\": \"discoverMarker\", \"marker\": \"" + Well + "\" }");
        _builder.Maps.SetWaypoint(new Vector3(3, 0, 4));
        _builder.Save();
        _builder.Apply("{ \"type\": \"clearWaypoint\" }");

        _builder.Load();
        Vector3 point;
        bool has = _builder.Maps.TryGetWaypoint(out point);

        _builder.Maps.IsDiscovered(_builder.Find(Well)).Should().BeTrue();
        has.Should().BeTrue();
        point.Should().Be(new Vector3(3, 0, 4));
    }

    [Fact]
    public void AMarkerShowsOnlyWhileItsConditionsHold()
    {
        _builder.WithData("Inn.sldata", "{ \"type\": \"marker\", \"id\": \"Marker.Inn\", \"visibleWhen\": [ { \"type\": \"fact\", \"fact\": \"Quest.Started\" } ] }").Build();
        _builder.Run();

        bool before = _builder.Maps.IsVisible(_builder.Find(Inn));
        _builder.SetFact("Quest.Started");
        _builder.Run();

        before.Should().BeFalse();
        _builder.Maps.IsVisible(_builder.Find(Inn)).Should().BeTrue();
    }

    [Fact]
    public void AFoundMarkerMovesTheRulesNumber()
    {
        _builder.Build();
        _builder.Run();
        long start = _builder.Game.RuleChanges.Number;

        _builder.Run();
        long calm = _builder.Game.RuleChanges.Number;
        _builder.Maps.Discover(_builder.Find(Well));

        calm.Should().Be(start);
        _builder.Game.RuleChanges.Number.Should().BeGreaterThan(calm);
    }

    [Fact]
    public void LayersWithNoGroundAreLeftOutAndEdgesGivenTheWrongWayRoundAreTurned()
    {
        _builder.WithData("Town.sldata", """
            { "type": "map", "id": "Map.Town", "layers": [ { "name": "Short", "bounds": [ -5, 5 ] }, { "name": "Flat", "bounds": [ 0, 0, 0, 5 ] },
              { "name": "Far", "bounds": [ -1e60, 0, 5, 5 ] }, { "name": "Turned", "bounds": [ 50, 50, -50, -50 ] } ] }
            """).Build();

        _builder.Run();

        _builder.Maps.Layer!.Name.Should().Be("Turned");
        _builder.Maps.Map!.Layers.Length.Should().Be(1);
        IReadOnlyList<string> problems = _builder.Game.Definitions.Problems;
        problems.Count.Should().Be(4);
        problems[0].Should().Contain("Town.sldata").And.Contain("'Short' is left out");
        problems[3].Should().Contain("'Turned'").And.Contain("are turned");
    }

    [Fact]
    public void AMarkerAFloorAboveIsNotDiscoveredFromBelow()
    {
        _builder.Build();
        _builder.Move(Ada, new Vector3(9, 3.5f, 0));
        _builder.Run();
        bool above = _builder.Maps.IsDiscovered(_builder.Find(Well));

        _builder.Move(Ada, new Vector3(9, 0, 0));
        _builder.Run();

        above.Should().BeFalse();
        _builder.Maps.IsDiscovered(_builder.Find(Well)).Should().BeTrue();
    }

    [Fact]
    public void AWaypointIsFoundAgainAsItsSceneIsLoadedOnceMore()
    {
        _builder.Build();
        _builder.Run();
        _builder.Maps.Track(_builder.Find(Inn));

        _builder.Game.Scenes.Travel("Start.slscene", default);
        _builder.Run(0.1f);
        Vector3 point;
        bool has = _builder.Maps.TryGetWaypoint(out point);

        has.Should().BeTrue();
        point.Should().Be(new Vector3(0, 0, -20));
        _builder.Maps.Tracked.Should().Be(_builder.Find(Inn));
    }

    [Fact]
    public void ARuleAsksWhetherAMarkerWasFound()
    {
        const string Found = "{ \"type\": \"discovered\", \"marker\": \"" + Well + "\" }";
        _builder.Build();
        _builder.Run();

        bool before = _builder.Check(Found);
        _builder.Apply("{ \"type\": \"discoverMarker\", \"marker\": \"" + Well + "\" }");

        before.Should().BeFalse();
        _builder.Check(Found).Should().BeTrue();
    }
}
