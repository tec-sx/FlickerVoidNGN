using Straylight.Editor.Assets.Clips;
using Straylight.Framework.Gameplay.Animation.Clips;
using FlickerVoid.Tools.Builder.Formats;

namespace Straylight.Editor.Assets.Tests.Clips;

public sealed class ClipToolViewModelTests : IDisposable
{
    private readonly ClipToolViewModelTestsBuilder _builder = new();

    [Fact]
    public void TheSourceAndPlaybackShowTheFileAndEditOnlyWhatChanges()
    {
        ClipToolViewModel clip = _builder.WithOpenDoor().Open();

        clip.Name.Should().Be("OpenDoor");
        clip.Model.Should().Be("Characters/Hero.glb");
        clip.Take.Should().Be("OpenDoor");
        clip.Loop.Should().BeFalse();
        clip.IsMover.Should().BeTrue();

        clip.ChooseRootMotionCommand.Execute(RootMotionMode.Animation);
        clip.Loop = true;

        ClipFile file = _builder.Open().Document.File;
        file.RootMotion.Should().Be(RootMotionMode.Animation);
        file.Loop.Should().BeTrue();
        file.Events.Should().HaveCount(2);
    }

    [Fact]
    public void TagsAreAddedOnceAndRemoved()
    {
        ClipToolViewModel clip = _builder.WithOpenDoor().Open();

        clip.AddTag("Use.Door");
        clip.AddTag("Hand.Right");
        clip.AddTag("Use.Door");
        clip.RemoveTagCommand.Execute("Hand.Right");

        _builder.Open().Tags.Should().Equal("Use.Door");
    }

    [Fact]
    public void EventsListByTimeAndAreAddedRetaggedMovedAndRemoved()
    {
        ClipToolViewModel clip = _builder.WithOpenDoor().Open();

        clip.Events.Select(static row => row.Name).Should().Equal("Footstep.Right", "Footstep.Left");

        clip.AddEventCommand.Execute(null);
        clip.EventName = "Interact.Use";
        clip.EventTime = 1.05f;

        ClipToolViewModel reopened = _builder.Open();
        reopened.Events.Select(static row => row.Name).Should().Equal("Footstep.Right", "Interact.Use", "Footstep.Left");
        reopened.SelectedEvent = reopened.Events[1];
        reopened.EventTime.Should().Be(1.05f);
        reopened.RemoveEventCommand.Execute(null);
        _builder.Open().Events.Should().HaveCount(2);
    }

    [Fact]
    public void ACurvesKeysAreAddedAndShapedAndTheCurveRenamed()
    {
        ClipToolViewModel clip = _builder.WithOpenDoor().Open();

        clip.Curves.Single().Detail.Should().Be("0.00 to 1.00");
        clip.SelectedCurve = clip.Curves[0];
        clip.KeyHeading.Should().Be("Key 1 of 2");
        clip.AddKey(1.6f, 0.4f);
        clip.KeyHeading.Should().Be("Key 3 of 3");
        clip.ChooseShapeCommand.Execute(KeyShape.Smooth);
        clip.KeyValue = 0.5f;
        clip.RenameCurve("Look.Weight");

        ClipFile file = _builder.Open().Document.File;
        List<ClipFileKey> keys = file.Curves["Look.Weight"];
        keys.Should().HaveCount(3);
        keys[2].Value.Should().Be(0.5f);
        keys[2].Shape.Should().Be(KeyShape.Smooth);
        file.Curves.Should().NotContainKey("IK.Arm.Right");

        clip.AddCurveCommand.Execute(null);
        _builder.Open().Curves.Select(static row => row.Name).Should().Equal("Look.Weight", "Curve");
    }

    [Fact]
    public void AWarpWindowBendsAJointToATargetOverItsTimes()
    {
        ClipToolViewModel clip = _builder.WithOpenDoor().Open();

        clip.AddWarpCommand.Execute(null);
        clip.WarpJoint = "hand_r";
        clip.WarpTarget = "Handle";
        clip.WarpFrom = 0.45f;
        clip.WarpTo = 1.05f;
        clip.ChooseWarpsCommand.Execute(WarpChannels.Position);

        ClipToolViewModel reopened = _builder.Open();
        reopened.Warps.Single().Name.Should().Be("hand_r to Handle");
        ClipFileWarp warp = reopened.Document.File.Warps.Single();
        warp.From.Should().Be(0.45f);
        warp.To.Should().Be(1.05f);
        warp.Warps.Should().Be(WarpChannels.Position);
    }

    [Fact]
    public void CompressionChoosesAPresetAndOverridesAJointsTolerance()
    {
        ClipToolViewModel clip = _builder.WithOpenDoor().Open();

        clip.Compression = "Fine";
        clip.AddJointOverride("hand_r");
        clip.JointOverrides.Single().Multiplier = 0.5f;

        ClipFile file = _builder.Open().Document.File;
        file.Compression.Should().Be("Fine");
        file.Joints["hand_r"].Should().Be(0.5f);
    }

    public void Dispose() => _builder.Dispose();
}
