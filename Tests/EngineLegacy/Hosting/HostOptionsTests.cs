using AwesomeAssertions;

using Xunit;

namespace FlickerVoid.EngineLegacy.Hosting.Tests;

public sealed class HostOptionsTests
{
    [Fact]
    public void ReadsTheSceneMoodFrameLimitSavesValidationAndDebug()
    {
        HostOptions options = new HostOptionsTestsBuilder()
            .WithArguments("--scene", "Scenes/Main.fvscene", "--mood", "Moods/Day.fvmood", "--frames", "3", "--saves", "MySaves", "--validation", "--debug")
            .Build();

        options.Scene.Should().Be("Scenes/Main.fvscene");
        options.Mood.Should().Be("Moods/Day.fvmood");
        options.FrameLimit.Should().Be(3);
        options.SaveFolder.Should().Be("MySaves");
        options.Debug.Should().BeTrue();
        options.Validation.Should().BeTrue();
    }

    [Fact]
    public void DefaultsToTheStartupSceneAndTheContentBesideTheProgram()
    {
        HostOptions options = new HostOptionsTestsBuilder().WithStartupScene("Scenes/Main.fvscene").Build();

        options.Scene.Should().Be("Scenes/Main.fvscene");
        options.Mood.Should().BeNull();
        options.FrameLimit.Should().Be(0);
        options.Validation.Should().BeFalse();
        options.SaveFolder.Should().BeNull();
        string expected = Path.Combine(AppContext.BaseDirectory, "Content");
        options.ContentFolder.Should().Be(expected);
    }

    [Fact]
    public void ReportsTheFirstFrameWhenAsked()
    {
        HostOptions asked = new HostOptionsTestsBuilder().WithArguments("--ready").Build();
        HostOptions plain = new HostOptionsTestsBuilder().Build();

        asked.ReportsReady.Should().BeTrue("the editor's Play waits for the line to close its splash");
        plain.ReportsReady.Should().BeFalse();
    }

    [Fact]
    public void RejectsAnUnknownOption()
    {
        HostOptionsTestsBuilder builder = new HostOptionsTestsBuilder().WithArguments("--fast");

        Action parse = () => builder.Build();

        parse.Should().Throw<ArgumentException>().WithMessage("*--fast*");
    }

    [Fact]
    public void RejectsAnOptionWithoutItsValue()
    {
        HostOptionsTestsBuilder builder = new HostOptionsTestsBuilder().WithArguments("--scene");

        Action parse = () => builder.Build();

        parse.Should().Throw<ArgumentException>().WithMessage("*--scene*");
    }
}
