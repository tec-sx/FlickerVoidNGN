using FlickerVoid.EngineLegacy.Runtime.Content;

namespace FlickerVoid.EngineLegacy.Runtime.Tests.Content;

public sealed class ContentWatcherTests : IDisposable
{
    private readonly ContentWatcherTestsBuilder _builder = new();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ReportsAnEditedFileWithinASecond()
    {
        _builder.WithFile("Moods/Day.fvmood", "{}").Build();

        _builder.WriteFile("Moods/Day.fvmood", """{ "ambient": 0.5 }""");
        IReadOnlyList<string> changed = _builder.UpdateUntilChanged(TimeSpan.FromSeconds(1));

        string fullPath = _builder.FullPath("Moods/Day.fvmood");
        changed.Should().Equal(fullPath);
    }

    [Fact]
    public void ReportsSeveralWritesToOneFileOnce()
    {
        _builder.WithFile("Paper.png", "a").Build();

        _builder.WriteFile("Paper.png", "b");
        _builder.WriteFile("Paper.png", "c");
        _builder.WriteFile("Paper.png", "d");
        _builder.UpdateUntilChanged(TimeSpan.FromSeconds(1));
        IReadOnlyList<string> changed = _builder.UpdateFor(TimeSpan.FromMilliseconds(300));

        changed.Should().ContainSingle("the writes came in quick succession");
    }

    [Fact]
    public void ReportsAFileSavedThroughARename()
    {
        _builder.WithFile("Room.fvscene", "{}").Build();

        _builder.WriteFile("Room.fvscene.tmp", """{ "entities": [] }""");
        _builder.ReplaceFile("Room.fvscene.tmp", "Room.fvscene");
        _builder.UpdateUntilChanged(TimeSpan.FromSeconds(1));

        string fullPath = _builder.FullPath("Room.fvscene");
        _builder.Changed.Should().Contain(fullPath);
    }

    [Fact]
    public void LeavesTheBuildersLockAlone()
    {
        _builder.Build();

        using FileStream held = _builder.HoldBuildersLock();
        IReadOnlyList<string> changed = _builder.UpdateFor(TimeSpan.FromMilliseconds(300));

        changed.Should().BeEmpty();
        _builder.Exceptions.Should().Be(0, "the builder keeps its lock open while it runs, and a debugger stops the game on every exception");
    }

    [Fact]
    public void ForgetsAFileGoneBeforeItSettled()
    {
        _builder.WithFile("Room.fvscene", "{}").Build();

        _builder.WriteFile("Room.fvscene.tmp", """{ "entities": [] }""");
        _builder.ReplaceFile("Room.fvscene.tmp", "Room.fvscene");
        _builder.UpdateUntilChanged(TimeSpan.FromSeconds(1));
        _builder.UpdateFor(TimeSpan.FromMilliseconds(300));

        _builder.Exceptions.Should().Be(0, "the temporary file the save went through is gone, so there is nothing to open");
    }

    [Fact]
    public void OpensAFileAnotherProgramHoldsOnlyNowAndThenUntilItLetsGo()
    {
        _builder.WithFile("Paper.png", "a").Build();

        _builder.WriteFile("Paper.png", "b");
        int changedWhileHeld;
        using (FileStream held = _builder.HoldFile("Paper.png"))
        {
            changedWhileHeld = _builder.UpdateFor(TimeSpan.FromMilliseconds(300)).Count;
        }

        _builder.UpdateUntilChanged(TimeSpan.FromSeconds(1));

        string fullPath = _builder.FullPath("Paper.png");
        changedWhileHeld.Should().Be(0);
        _builder.Changed.Should().Contain(fullPath);
        _builder.Exceptions.Should().BeLessThanOrEqualTo(2, "a held file is opened again only after a wait, not on every update");
    }
}
