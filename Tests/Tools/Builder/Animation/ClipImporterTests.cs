using System.Numerics;

using Straylight.Framework.Gameplay.Animation.Clips;
using FlickerVoid.Tools.Builder.Animation;

namespace FlickerVoid.Tools.Builder.Tests.Animation;

public sealed class ClipImporterTests : IDisposable
{
    private static readonly Vector3[] Slide = [.. Enumerable.Range(0, 25).Select(static key => new Vector3(key / 24f, 0, 0))];

    private readonly ClipImporterTestsBuilder _builder = new();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ItsVersionCarriesTheBuiltClipsFormatSoAChangeBuildsClipsAgain()
    {
        int version = new ClipImporter().Version;

        (version % 100).Should().Be(ClipBinary.Version);
        (version / 100).Should().Be(ClipImporter.OwnVersion);
    }

    [Fact]
    public void BakesTheTakeItNamesAsItsFileSays()
    {
        _builder.WithModel("Walker.glb", static model => model.WithTriangle().WithMovingJoint(1 / 24f, Slide));
        _builder.WithClip("Slide.slclip", """{ "source": "Walker.glb#Move", "loop": false, "rootMotion": "None", "events": [{ "name": "Step", "time": 0.5 }], "tags": ["Walk"] }""");
        AssetBuilder builder = _builder.Build();

        BuildReport report = _builder.BuildAll(builder);

        report.Failed.Should().BeEmpty();
        Clip clip = _builder.ReadClip("Slide.slclip");
        clip.Name.Should().Be("Move");
        clip.FrameRate.Should().Be(24, "the take's keys were made 24 a second");
        clip.Duration.Should().BeApproximately(1, 1e-5f);
        clip.Loop.Should().BeFalse();
        clip.Joints.Should().Equal("Root", "Moving");
        clip.Events.Should().ContainSingle().Which.Should().Be(new ClipEvent("Step", 0.5f));
        clip.Tags.Should().Equal("Walk");
    }

    [Fact]
    public void FailsWhenItNamesItsModelInAnotherCase()
    {
        _builder.WithModel("Walker.glb", static model => model.WithTriangle().WithMovingJoint(1 / 24f, Slide));
        _builder.WithClip("Slide.slclip", """{ "source": "walker.GLB#Move" }""");
        AssetBuilder builder = _builder.Build();

        BuildReport report = _builder.BuildAll(builder);

        report.Failed.Should().ContainSingle().Which.Message.Should().Contain("walker.GLB").And.Contain("Walker.glb");
    }

    [Fact]
    public void LeavesTheClipFileBesideTheBakedClipForTheEditorToRead()
    {
        const string json = """{ "source": "Walker.glb#Move", "loop": true }""";
        _builder.WithModel("Walker.glb", static model => model.WithTriangle().WithMovingJoint(1 / 24f, Slide));
        _builder.WithClip("Slide.slclip", json);
        AssetBuilder builder = _builder.Build();

        _builder.BuildAll(builder);

        _builder.ReadOutputText("Slide.slclip").Should().Be(json);
    }

    [Fact]
    public void BakesAnUnnamedTakeByTheNameTheRigGivesIt()
    {
        _builder.WithModel("Walker.glb", static model => model.WithTriangle().WithMovingJoint(1 / 24f, Slide).WithUnnamedTake());
        _builder.WithClip("Slide.slclip", """{ "source": "Walker.glb#Take 0" }""");
        AssetBuilder builder = _builder.Build();

        BuildReport report = _builder.BuildAll(builder);

        report.Failed.Should().BeEmpty();
        _builder.ReadClip("Slide.slclip").Duration.Should().BeApproximately(1, 1e-5f);
    }

    [Fact]
    public void BakesTheModelsFirstTakeWhenItNamesNone()
    {
        _builder.WithModel("Walker.glb", static model => model.WithTriangle().WithMovingJoint(1 / 24f, Slide));
        _builder.WithClip("Slide.slclip", """{ "source": "Walker.glb" }""");
        AssetBuilder builder = _builder.Build();

        _builder.BuildAll(builder);

        _builder.ReadClip("Slide.slclip").Name.Should().Be("Move");
    }

    [Fact]
    public void ScalesTheTakeAsItsModelsSettingsSayAndBuildsAgainWhenTheyChange()
    {
        _builder.WithModel("Walker.glb", static model => model.WithTriangle().WithMovingJoint(1 / 24f, Slide));
        _builder.WithClip("Slide.slclip", """{ "source": "Walker.glb#Move", "rootMotion": "None" }""");
        AssetBuilder builder = _builder.Build();
        _builder.BuildAll(builder);
        float plain = _builder.SampleJoint("Slide.slclip", "Moving", 0.5f).X;
        _builder.WithModelSettings("Walker.glb", """{ "scale": 2 }""");

        BuildReport report = _builder.BuildAll(builder);

        report.Built.Should().Contain("Slide.slclip");
        plain.Should().BeApproximately(0.5f, 1e-3f);
        _builder.SampleJoint("Slide.slclip", "Moving", 0.5f).X.Should().BeApproximately(1, 2e-3f);
    }

    [Fact]
    public void BuildsAgainWhenItsModelChanges()
    {
        _builder.WithModel("Walker.glb", static model => model.WithTriangle().WithMovingJoint(1 / 24f, Slide));
        _builder.WithClip("Slide.slclip", """{ "source": "Walker.glb#Move" }""");
        AssetBuilder builder = _builder.Build();
        _builder.BuildAll(builder);
        _builder.WithModel("Walker.glb", static model => model.WithTriangle().WithMovingJoint(Vector3.Zero, Vector3.UnitX, 2));

        BuildReport report = _builder.BuildAll(builder);

        report.Built.Should().Contain("Slide.slclip");
        _builder.ReadClip("Slide.slclip").Duration.Should().BeApproximately(2, 1e-5f);
    }

    [Fact]
    public void CompressesWithThePresetFileItNamesAndBuildsAgainWhenItChanges()
    {
        _builder.WithModel("Walker.glb", static model => model.WithTriangle().WithMovingJoint(1 / 24f, Slide));
        _builder.WithClip("Presets/Twelve.slcompression", """{ "rate": 12 }""");
        _builder.WithClip("Slide.slclip", """{ "source": "Walker.glb#Move", "compression": "Presets/Twelve.slcompression" }""");
        AssetBuilder builder = _builder.Build();
        _builder.BuildAll(builder);
        _builder.ReadClip("Slide.slclip").FrameRate.Should().Be(12);
        _builder.WithClip("Presets/Twelve.slcompression", """{ "rate": 6 }""");

        BuildReport report = _builder.BuildAll(builder);

        report.Built.Should().Contain("Slide.slclip");
        _builder.ReadClip("Slide.slclip").FrameRate.Should().Be(6);
    }

    [Fact]
    public void AClipNamingNoPresetTakesTheOneThatAppliesToItsFolder()
    {
        _builder.WithModel("Walker.glb", static model => model.WithTriangle().WithMovingJoint(1 / 24f, Slide));
        _builder.WithClip("Presets/Actions.slcompression", """{ "rate": 12, "appliesTo": ["Actions"] }""");
        _builder.WithClip("Actions/Slide.slclip", """{ "source": "Walker.glb#Move" }""");
        _builder.WithClip("Slide.slclip", """{ "source": "Walker.glb#Move" }""");
        AssetBuilder builder = _builder.Build();

        _builder.BuildAll(builder);

        _builder.ReadClip("Actions/Slide.slclip").FrameRate.Should().Be(12, "a clip naming no compression takes the preset that applies");
        _builder.ReadClip("Slide.slclip").FrameRate.Should().Be(24, "no preset applies, so it is built as Body");
    }

    [Fact]
    public void BuildsAClipAgainWhenAPresetThatAppliesToItIsAdded()
    {
        _builder.WithModel("Walker.glb", static model => model.WithTriangle().WithMovingJoint(1 / 24f, Slide));
        _builder.WithClip("Actions/Slide.slclip", """{ "source": "Walker.glb#Move" }""");
        AssetBuilder builder = _builder.Build();
        _builder.BuildAll(builder);

        _builder.WithClip("Presets/Actions.slcompression", """{ "rate": 12, "appliesTo": ["Actions"] }""");
        BuildReport report = _builder.BuildAll(builder);

        report.Built.Should().Contain("Actions/Slide.slclip");
        _builder.ReadClip("Actions/Slide.slclip").FrameRate.Should().Be(12);
    }

    [Theory]
    [InlineData("""{ "source": "" }""")]
    [InlineData("""{ "source": "Walker.glb#Jump" }""")]
    [InlineData("""{ "source": "Walker.glb#Move", "compression": "Tight" }""")]
    public void FailsAClipThatCannotBeBuilt(string json)
    {
        _builder.WithModel("Walker.glb", static model => model.WithTriangle().WithMovingJoint(1 / 24f, Slide));
        _builder.WithClip("Slide.slclip", json);
        AssetBuilder builder = _builder.Build();

        BuildReport report = _builder.BuildAll(builder);

        report.Failed.Should().ContainSingle().Which.Path.Should().Be("Slide.slclip");
    }
}
