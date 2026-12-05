using System.Numerics;

using FlickerVoid.Engine.Animation.Clips;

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
    public void BakesTheTakeItNamesAsItsFileSays()
    {
        _builder.WithModel("Walker.glb", static model => model.WithTriangle().WithMovingJoint(1 / 24f, Slide));
        _builder.WithClip("Slide.fvclip", """{ "source": "Walker.glb#Move", "loop": false, "rootMotion": "None", "events": [{ "name": "Step", "time": 0.5 }], "tags": ["Walk"] }""");
        AssetBuilder builder = _builder.Build();

        BuildReport report = _builder.BuildAll(builder);

        report.Failed.Should().BeEmpty();
        Clip clip = _builder.ReadClip("Slide.fvclip");
        clip.Name.Should().Be("Move");
        clip.FrameRate.Should().Be(24, "the take's keys were made 24 a second");
        clip.Duration.Should().BeApproximately(1, 1e-5f);
        clip.Loop.Should().BeFalse();
        clip.Joints.Should().Equal("Root", "Moving");
        clip.Events.Should().ContainSingle().Which.Should().Be(new ClipEvent("Step", 0.5f));
        clip.Tags.Should().Equal("Walk");
    }

    [Fact]
    public void BakesAnUnnamedTakeByTheNameTheRigGivesIt()
    {
        _builder.WithModel("Walker.glb", static model => model.WithTriangle().WithMovingJoint(1 / 24f, Slide).WithUnnamedTake());
        _builder.WithClip("Slide.fvclip", """{ "source": "Walker.glb#Take 0" }""");
        AssetBuilder builder = _builder.Build();

        BuildReport report = _builder.BuildAll(builder);

        report.Failed.Should().BeEmpty();
        _builder.ReadClip("Slide.fvclip").Duration.Should().BeApproximately(1, 1e-5f);
    }

    [Fact]
    public void BakesTheModelsFirstTakeWhenItNamesNone()
    {
        _builder.WithModel("Walker.glb", static model => model.WithTriangle().WithMovingJoint(1 / 24f, Slide));
        _builder.WithClip("Slide.fvclip", """{ "source": "Walker.glb" }""");
        AssetBuilder builder = _builder.Build();

        _builder.BuildAll(builder);

        _builder.ReadClip("Slide.fvclip").Name.Should().Be("Move");
    }

    [Fact]
    public void ScalesTheTakeAsItsModelsSettingsSayAndBuildsAgainWhenTheyChange()
    {
        _builder.WithModel("Walker.glb", static model => model.WithTriangle().WithMovingJoint(1 / 24f, Slide));
        _builder.WithClip("Slide.fvclip", """{ "source": "Walker.glb#Move", "rootMotion": "None" }""");
        AssetBuilder builder = _builder.Build();
        _builder.BuildAll(builder);
        float plain = _builder.SampleJoint("Slide.fvclip", "Moving", 0.5f).X;
        _builder.WithModelSettings("Walker.glb", """{ "scale": 2 }""");

        BuildReport report = _builder.BuildAll(builder);

        report.Built.Should().Contain("Slide.fvclip");
        plain.Should().BeApproximately(0.5f, 1e-3f);
        _builder.SampleJoint("Slide.fvclip", "Moving", 0.5f).X.Should().BeApproximately(1, 2e-3f);
    }

    [Fact]
    public void BuildsAgainWhenItsModelChanges()
    {
        _builder.WithModel("Walker.glb", static model => model.WithTriangle().WithMovingJoint(1 / 24f, Slide));
        _builder.WithClip("Slide.fvclip", """{ "source": "Walker.glb#Move" }""");
        AssetBuilder builder = _builder.Build();
        _builder.BuildAll(builder);
        _builder.WithModel("Walker.glb", static model => model.WithTriangle().WithMovingJoint(Vector3.Zero, Vector3.UnitX, 2));

        BuildReport report = _builder.BuildAll(builder);

        report.Built.Should().Contain("Slide.fvclip");
        _builder.ReadClip("Slide.fvclip").Duration.Should().BeApproximately(2, 1e-5f);
    }

    [Theory]
    [InlineData("""{ "source": "" }""")]
    [InlineData("""{ "source": "Walker.glb#Jump" }""")]
    [InlineData("""{ "source": "Walker.glb#Move", "compression": "Tight" }""")]
    public void FailsAClipThatCannotBeBuilt(string json)
    {
        _builder.WithModel("Walker.glb", static model => model.WithTriangle().WithMovingJoint(1 / 24f, Slide));
        _builder.WithClip("Slide.fvclip", json);
        AssetBuilder builder = _builder.Build();

        BuildReport report = _builder.BuildAll(builder);

        report.Failed.Should().ContainSingle().Which.Path.Should().Be("Slide.fvclip");
    }
}
