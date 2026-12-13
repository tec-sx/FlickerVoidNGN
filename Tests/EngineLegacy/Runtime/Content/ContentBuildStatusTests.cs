using FlickerVoid.EngineLegacy.Runtime.Content;

namespace FlickerVoid.EngineLegacy.Runtime.Tests.Content;

public sealed class ContentBuildStatusTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory().FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void ReadsWhatTheBuilderWrote()
    {
        ContentBuildStatus written = new("Characters/Fox.glb", 1, 3, [new ContentBuildProblem("Wall.png", "Bad header.")]);

        written.Write(_folder);
        ContentBuildStatus read = ContentBuildStatus.Read(_folder);

        read.Building.Should().Be("Characters/Fox.glb");
        read.Done.Should().Be(1);
        read.Total.Should().Be(3);
        read.FindProblem("Wall.png")!.Message.Should().Be("Bad header.");
        read.FindProblem("Characters/Fox.glb").Should().BeNull();
    }

    [Fact]
    public void IsIdleWhereTheBuilderWroteNothing()
    {
        ContentBuildStatus read = ContentBuildStatus.Read(_folder);

        read.IsBuilding.Should().BeFalse();
        read.Failed.Should().BeEmpty();
    }
}
