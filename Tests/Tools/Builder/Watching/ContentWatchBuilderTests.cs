using FlickerVoid.EngineLegacy.Runtime.Content;

namespace FlickerVoid.Tools.Builder.Tests.Watching;

public sealed class ContentWatchBuilderTests : IDisposable
{
    private readonly ContentWatchBuilderTestsBuilder _builder = new();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void RebuildsASavedSourceFileWithinASecond()
    {
        _builder.WithSource("Notes/Hello.txt", "hello").Build();

        _builder.WriteSource("Notes/Hello.txt", "hello again");
        bool built = _builder.UpdateUntilBuilt(TimeSpan.FromSeconds(1));

        built.Should().BeTrue();
        _builder.ReadOutput("Notes/Hello.upper").Should().Be("HELLO AGAIN");
    }

    [Fact]
    public void WritesWhatFailedToTheStatusUntilTheFileBuilds()
    {
        _builder.WithSource("Notes/Hello.txt", "hello").Build();

        _builder.WriteSource("Notes/Hello.txt", "fail");
        _builder.UpdateUntilBuilt(TimeSpan.FromSeconds(5));
        ContentBuildStatus failed = _builder.ReadStatus();
        _builder.WriteSource("Notes/Hello.txt", "hello again");
        _builder.UpdateUntilBuilt(TimeSpan.FromSeconds(5));
        ContentBuildStatus fixedStatus = _builder.ReadStatus();

        failed.IsBuilding.Should().BeFalse();
        failed.FindProblem("Notes/Hello.txt")!.Message.Should().Be("The file asks to fail.");
        fixedStatus.Failed.Should().BeEmpty();
    }

    [Fact]
    public void StartsIdleSoAnEarlierSessionsStatusIsGone()
    {
        ContentBuildProblem problem = new("Notes/Hello.txt", "The file asks to fail.");
        ContentBuildStatus earlier = new("Notes/Hello.txt", 1, 3, [problem]);

        _builder.WithSource("Notes/Hello.txt", "hello").WithStatus(earlier).Build();

        ContentBuildStatus status = _builder.ReadStatus();
        status.IsBuilding.Should().BeFalse();
        status.Failed.Should().BeEmpty();
    }

    [Fact]
    public void BuildsNothingWhileNoSourceChanges()
    {
        _builder.WithSource("Notes/Hello.txt", "hello").Build();

        bool built = _builder.UpdateUntilBuilt(TimeSpan.FromMilliseconds(300));

        built.Should().BeFalse();
        _builder.Importer.Imported.Should().Equal("Notes/Hello.txt");
    }
}
