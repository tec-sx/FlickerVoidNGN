using System;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Game;

namespace Straylight.Editor.Core.Tests.Inspector;

[Collection(Straylight.Editor.Tests.GameCollection.Name)]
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
}
