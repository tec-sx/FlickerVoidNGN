using System;
using System.Linq;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Game;

namespace Straylight.Editor.Core.Tests.Inspector;

public sealed class ComponentViewModelTests : IDisposable
{
    private readonly ComponentViewModelTestsBuilder _builder = new ComponentViewModelTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ProjectionSwitchesKeepTheInactiveValueAndDoNotWriteDisplayedDefaults()
    {
        SceneEntity camera = _builder.Open(ComponentViewModelTestsBuilder.Camera, "Camera");
        string before = camera.Entry.ToJsonString();
        ComponentViewModel component = _builder.Show(camera, "camera");
        LensViewModel lens = (LensViewModel)component.Body;
        component.Refresh();
        lens.IsPerspective.Should().BeTrue();
        lens.Height.Value.Should().Be(10);
        camera.Entry.ToJsonString().Should().Be(before);

        lens.ProjectionIndex = 1;
        lens.IsPerspective.Should().BeFalse();
        camera.Entry["camera"]!["projection"]!.GetValue<string>().Should().Be("orthographic");
        camera.Entry["camera"]!["height"].Should().BeNull();
        lens.Height.Value = 12;
        lens.ProjectionIndex = 0;
        lens.FieldOfView.Value.Should().Be(64);
        lens.Advanced.Should().ContainSingle();
        JsonNode row = camera.Entry["camera"]!;
        row["height"]!.GetValue<double>().Should().Be(12);
        row["near"].Should().BeNull();
        row["far"].Should().BeNull();
        row["extra"]!.GetValue<bool>().Should().BeTrue();
    }

    [Fact]
    public void FollowUsesTheRealTargetAndOnlyShowsAimSettingsUsedByItsLookMode()
    {
        SceneEntity camera = _builder.Open(ComponentViewModelTestsBuilder.Camera, "Camera");
        ComponentViewModel component = _builder.Show(camera, "follow");
        FollowViewModel follow = (FollowViewModel)component.Body;
        follow.Target.Name.Should().Be("Fox");
        follow.ShowsLookOffset.Should().BeTrue();
        follow.Look.Value = "withTarget";
        follow.ShowsLookOffset.Should().BeFalse();
        follow.ShowsTurnSettle.Should().BeTrue();
        follow.Look.Value = "none";
        follow.ShowsTurnSettle.Should().BeFalse();
    }

    [Fact]
    public void WaterShowsItsShapesRowsWithUnitsAndCountsItsPoints()
    {
        SceneEntity brook = _builder.Open(ComponentViewModelTestsBuilder.River, "Brook");
        SceneEntity sea = _builder.Scene.Find("Sea")!;
        ComponentViewModel river = _builder.Show(brook, "water");
        ComponentViewModel wide = _builder.Show(sea, "water");
        WaterViewModel water = (WaterViewModel)river.Body;
        string river3 = river.Summary;
        RangedNumberFieldViewModel bank = (RangedNumberFieldViewModel)water.Rows[2];

        bank.Value = 3;

        water.Shape.Should().Be("River");
        water.PointsText.Should().Be("3");
        river3.Should().Be("River, 3 points");
        water.Rows.Select(row => row.Label).Should().Equal("Look", "Carve", "Bank", "Sound");
        water.Rows[0].Should().BeOfType<AssetFieldViewModel>();
        bank.Unit.Should().Be("m");
        bank.Highest.Should().Be(20);
        brook.Entry["water"]!["bank"]!.GetValue<double>().Should().Be(3);
        ((WaterViewModel)wide.Body).Rows.Select(row => row.Label).Should().Equal("Look", "Heading", "Shore", "Sound");
        ((WaterViewModel)wide.Body).HasPoints.Should().BeFalse();
        wide.Summary.Should().Be("Sea");
    }

    [Fact]
    public void WadingHasItsDepthInMetresWithinItsRange()
    {
        SceneEntity walker = _builder.Open(ComponentViewModelTestsBuilder.River, "Walker");

        ComponentViewModel wades = _builder.Show(walker, "wades");

        RangedNumberFieldViewModel depth = wades.Fields.OfType<RangedNumberFieldViewModel>().Single();
        depth.Unit.Should().Be("m");
        depth.Lowest.Should().BeApproximately(0.2, 0.001);
        depth.Highest.Should().Be(5);
        wades.Fields.Should().HaveCount(2, "how deep it floats and whether it swims");
    }

    [Fact]
    public void MovingACornerUsesArchitectClearanceAndPreservesExtensionsInOneUndo()
    {
        SceneEntity hall = _builder.Open(ComponentViewModelTestsBuilder.Hall, "Hall");
        string before = hall.Entry.ToJsonString();
        ComponentViewModel component = _builder.Show(hall, "building");
        BuildingViewModel building = component.Building!;
        BuildingStoreyViewModel storey = building.Selected!;
        storey.Name.Should().Be("Gallery");
        storey.Corners[1].Id.Should().Be(22);
        storey.Parts[0].Selected!.Fields[0].Should().BeOfType<ReadOnlyFieldViewModel>();
        component.Fields.Should().NotContainItemsAssignableTo<JsonListFieldViewModel>();
        hall.Entry.ToJsonString().Should().Be(before);

        storey.Corners[1].X = 4;
        JsonNode row = hall.Entry["building"]!;
        JsonNode floor = row["storeys"]![0]!;
        floor["corners"]![1]!["x"]!.GetValue<double>().Should().Be(4);
        floor["corners"]![0]!["note"]!.GetValue<string>().Should().Be("kept");
        floor["openings"]![0]!["along"]!.GetValue<double>().Should().BeApproximately(3.3, 0.001);
        row["weathering"]!.GetValue<double>().Should().Be(0.5);
        _builder.Scene.History.Undo();
        hall.Entry.ToJsonString().Should().Be(before);
    }

    [Fact]
    public void ADecalShowsHowOftenItsPictureLiesEachWayAndItsOrderStaysWhole()
    {
        SceneEntity poster = _builder.Open(ComponentViewModelTestsBuilder.Marks, "Poster");
        string before = poster.Entry.ToJsonString();
        ComponentViewModel decal = _builder.Show(poster, "decal");
        decal.Fields.Select(field => field.Label).Should().Equal("Material", "Opacity", "Order", "Tiling");
        RangedNumberFieldViewModel order = (RangedNumberFieldViewModel)decal.Fields[2];
        PairFieldViewModel tiling = (PairFieldViewModel)decal.Fields[3];
        tiling.First.Should().Be(1);
        poster.Entry.ToJsonString().Should().Be(before, "showing writes nothing");

        tiling.Second = 6;
        order.Value = 1.667;

        poster.Entry["decal"]!.ToJsonString().Should().Be("""{"opacity":0.8,"tiling":[1,6],"order":2}""");
        _builder.Scene.History.Undo();
        poster.Entry["decal"]!.ToJsonString().Should().Be("""{"opacity":0.8,"tiling":[1,6]}""");
        _builder.Scene.History.Undo();
        poster.Entry.ToJsonString().Should().Be(before);
    }

    [Fact]
    public void AScreenShowsEveryFieldSoItCanBeLaidOnAWall()
    {
        SceneEntity sign = _builder.Open(ComponentViewModelTestsBuilder.Marks, "Sign");
        ComponentViewModel screen = _builder.Show(sign, "screen");
        screen.Fields.Select(field => field.Label).Should().Equal("View", "Size", "Density", "Material", "Laid", "Pointer");
        PairFieldViewModel size = (PairFieldViewModel)screen.Fields[1];
        RangedNumberFieldViewModel laid = (RangedNumberFieldViewModel)screen.Fields[4];
        size.Unit.Should().Be("m");
        laid.Unit.Should().Be("m");

        size.First = 0;
        laid.Value = 0.3;

        size.First.Should().Be(0.01, "a screen of no size is refused");
        sign.Entry["screen"]!.ToJsonString().Should().Be("""{"view":"Sign.slview","size":[0.01,1.35],"laid":0.3}""");
    }

    [Fact]
    public void APerceiverShowsEveryFieldWithItsUnitAndWritesNoneUntilChanged()
    {
        SceneEntity keeper = _builder.Open(ComponentViewModelTestsBuilder.Keeper, "Keeper");
        string before = keeper.Entry.ToJsonString();

        ComponentViewModel component = _builder.Show(keeper, "perceiver");
        PerceiverViewModel perceiver = (PerceiverViewModel)component.Body;
        component.Refresh();
        string untouched = keeper.Entry.ToJsonString();
        perceiver.SightAngle.Value = 90;

        untouched.Should().Be(before);
        component.Summary.Should().Be("12 m · 90° · hears 15 m");
        perceiver.FocusAngle.Should().Be(60);
        perceiver.SightRange.Unit.Should().Be("m");
        perceiver.NearRange.Maximum.Should().Be(5);
        perceiver.Rows.OfType<AssetFieldViewModel>().Should().ContainSingle(field => field.Label == "Notices");
        keeper.Entry["perceiver"]!["sightAngle"]!.GetValue<double>().Should().Be(90);
        keeper.Entry["perceiver"]!["nearRange"].Should().BeNull();
    }

    [Fact]
    public void SensesSayInOneLineHowFastTheyGrowSureAndCalm()
    {
        SceneEntity keeper = _builder.Open(ComponentViewModelTestsBuilder.Keeper, "Keeper");

        ComponentViewModel component = _builder.Show(keeper, "senses");
        string never = component.Summary;
        SensesViewModel senses = (SensesViewModel)component.Body;
        senses.CalmSeconds.Value = 30;

        never.Should().Be("sure in 1.5 s · never calms · remembers 24 h");
        component.Summary.Should().Be("sure in 1.5 s · calms in 30 s · remembers 24 h");
        component.Icon.Should().Be("Eye");
    }
}
