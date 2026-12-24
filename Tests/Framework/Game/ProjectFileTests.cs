using System.Text;
using Straylight.Engine.Services.Resources;

namespace Straylight.Framework.Tests;

public sealed class ProjectFileTests
{
    [Fact]
    public void ReadsWhatTheGameIsCalledAndWhereItStarts()
    {
        ProjectFile project = Read("""
            {
              // The world.
              "name": "Hollow Town", "version": "0.3", "startScene": "Scenes/Main.slscene", "splash": "../Splash.jpg",
            }
            """);

        project.Name.Should().Be("Hollow Town");
        project.Version.Should().Be("0.3");
        project.StartScene.Should().Be("Scenes/Main.slscene");
        project.Splash.Should().Be("../Splash.jpg");
    }

    [Fact]
    public void WithNothingInItTakesTheFilesNameAndStartsInAnEmptyWorld()
    {
        ProjectFile project = Read("{}");

        project.Name.Should().Be("Hollow");
        project.Version.Should().BeEmpty();
        project.StartScene.Should().BeNull();
        project.Splash.Should().BeNull();
    }

    [Theory]
    [InlineData("""{ "startscene": "Scenes/Main.slscene" }""", "*Config/Hollow.slproject*startscene*")]
    [InlineData("""{ "version": 3 }""", "*Config/Hollow.slproject*version*")]
    [InlineData("{ name", "*Config/Hollow.slproject*")]
    [InlineData("[]", "*Config/Hollow.slproject*")]
    public void AMistakeInItIsToldWithTheFile(string json, string told)
    {
        Action read = () => Read(json);

        read.Should().Throw<ResourceException>().WithMessage(told);
    }

    [Fact]
    public void AGameHasOneProjectFile()
    {
        MemoryFileSource content = new MemoryFileSource("content");
        ProjectFile.Find(content).Should().BeNull();
        content.Add("Config/Hollow.slproject", "{}");
        content.Add("Config/Hollow.sltags", "{}");
        ProjectFile.Find(content).Should().Be("Config/Hollow.slproject");
        content.Add("Config/Other.slproject", "{}");

        Action find = () => ProjectFile.Find(content);

        find.Should().Throw<ResourceException>().WithMessage("*Hollow.slproject*Other.slproject*");
    }

    private static ProjectFile Read(string json)
    {
        using MemoryStream file = new MemoryStream(Encoding.UTF8.GetBytes(json));
        return ProjectFile.Read(file, "Config/Hollow.slproject");
    }
}
