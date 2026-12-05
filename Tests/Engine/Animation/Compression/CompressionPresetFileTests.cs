using FlickerVoid.Engine.Animation.Compression;

namespace FlickerVoid.Engine.Animation.Tests.Compression;

public sealed class CompressionPresetFileTests
{
    [Fact]
    public void BecomesSettingsInMetresAndRadiansWithItsMasksJoints()
    {
        CompressionPresetFile file = new()
        {
            LargestError = 2,
            MeasuredAt = 5,
            Rotation = 0.05f,
            Masks = new Dictionary<string, float> { ["Hands"] = 0.25f },
            Rate = 30,
            RemoveKeys = false,
            DropConstant = false,
            Curves = CurveKeeping.Reduce,
        };
        string[] hands = ["hand_l", "hand_r"];

        CompressionSettings settings = file.ToSettings("Body", mask => mask == "Hands" ? hands : []);

        settings.Name.Should().Be("Body");
        settings.Tolerance.Should().BeApproximately(0.002f, 1e-7f);
        settings.PointDistance.Should().BeApproximately(0.05f, 1e-7f);
        settings.Rotation.Should().BeApproximately(float.DegreesToRadians(0.05f), 1e-7f);
        settings.GetTolerance("hand_r").Should().BeApproximately(0.0005f, 1e-7f);
        settings.GetTolerance("head").Should().BeApproximately(0.002f, 1e-7f);
        settings.Rate.Should().Be(30);
        settings.FoldRest.Should().BeFalse();
        settings.KeepStill.Should().BeFalse();
        settings.ReduceCurves.Should().BeTrue();
    }

    [Theory]
    [InlineData("Animations/Hero/Actions/OpenDoor.fvclip", true)]
    [InlineData("Animations/Hero/Walk.fvclip", false)]
    public void AppliesToTheClipsInItsFoldersAndThoseWithItsTags(string clip, bool applies)
    {
        CompressionPresetFile file = new() { AppliesTo = ["Animations/Hero/Actions", "Use.Door"] };

        file.AppliesToClip(clip, []).Should().Be(applies);
        file.AppliesToClip("Animations/Hero/Walk.fvclip", ["Use.Door"]).Should().BeTrue();
    }
}
