using FlickerVoid.EngineLegacy.Animation.Compression;

namespace FlickerVoid.EngineLegacy.Animation.Tests.Compression;

public sealed class CompressionPresetFileTests
{
    private readonly CompressionPresetFileTestsBuilder _builder = new();

    [Fact]
    public void BecomesSettingsInMetresAndRadiansWithItsMasksJoints()
    {
        CompressionPresetFile file = _builder.WithMask("Hands", "hand_l", "hand_r").Build(static file =>
        {
            file.LargestError = 2;
            file.MeasuredAt = 5;
            file.Rotation = 0.05f;
            file.Masks = new Dictionary<string, float> { ["Hands"] = 0.25f };
            file.Rate = 30;
            file.RemoveKeys = false;
            file.DropConstant = false;
            file.Curves = CurveKeeping.Reduce;
        });

        CompressionSettings settings = file.ToSettings("Body", _builder.MaskJoints);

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
        CompressionPresetFile file = _builder.Build(static file => file.AppliesTo = ["Animations/Hero/Actions", "Use.Door"]);

        file.AppliesToClip(clip, []).Should().Be(applies);
        file.AppliesToClip("Animations/Hero/Walk.fvclip", ["Use.Door"]).Should().BeTrue();
    }

    [Fact]
    public void AJointInMasksThatOverlapTakesTheTightestMultiplier()
    {
        CompressionPresetFile file = _builder.WithMask("Arms", "upperarm_l", "hand_l").WithMask("Hands", "hand_l").Build(static file =>
            file.Masks = new Dictionary<string, float> { ["Hands"] = 0.25f, ["Arms"] = 0.5f });

        CompressionSettings settings = file.ToSettings("Body", _builder.MaskJoints);

        settings.GetTolerance("hand_l").Should().BeApproximately(0.00025f, 1e-7f);
        settings.GetTolerance("upperarm_l").Should().BeApproximately(0.0005f, 1e-7f);
    }

    [Fact]
    public void MeasuresNoNearerThanAMillimetre()
    {
        CompressionPresetFile file = _builder.Build(static file => file.MeasuredAt = 0);

        CompressionSettings settings = file.ToSettings("Body", _builder.MaskJoints);

        settings.PointDistance.Should().BeApproximately(0.001f, 1e-7f, "points at the joint itself would leave a leaf's turn unmeasured");
    }
}
