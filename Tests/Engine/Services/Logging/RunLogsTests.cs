using Microsoft.Extensions.Logging;

using Straylight.Engine.Services.Logging;

namespace Straylight.Engine.Services.Tests.Logging;

public sealed class RunLogsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "straylight-runs-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void KeepsTheLogsOfTheLastFiveRuns()
    {
        for (int run = 1; run <= 7; run++)
        {
            WriteARun("Run " + run);
        }

        string[] files = Directory.GetFiles(_folder);
        Array.Sort(files, StringComparer.Ordinal);
        List<string> names = new List<string>();
        foreach (string file in files)
        {
            names.Add(Path.GetFileName(file));
        }

        names.Should().Equal("Game.1.log", "Game.2.log", "Game.3.log", "Game.4.log", "Game.log");
        File.ReadAllText(Path.Combine(_folder, "Game.log")).Should().Contain("Run 7");
        File.ReadAllText(Path.Combine(_folder, "Game.1.log")).Should().Contain("Run 6");
        File.ReadAllText(Path.Combine(_folder, "Game.4.log")).Should().Contain("Run 3");
    }

    [Fact]
    public void ASecondRunAtTheSameTimeWritesAFileOfItsOwn()
    {
        FileLogOutput? first = RunLogs.TryOpen(_folder, "Game");
        FileLogOutput? second = RunLogs.TryOpen(_folder, "Game");
        try
        {
            first.Should().NotBeNull();
            second.Should().NotBeNull();
            second!.Path.Should().NotBe(first!.Path);
            Path.GetFileName(first.Path).Should().Be("Game.log");
            File.Exists(first.Path).Should().BeTrue("the first run's file was not moved away under it");
        }
        finally
        {
            first?.Dispose();
            second?.Dispose();
        }
    }

    [Fact]
    public void GivesNoOutputInsteadOfThrowingWhereNoFileCanBeMade()
    {
        Directory.CreateDirectory(_folder);
        string blocked = Path.Combine(_folder, "NotAFolder");
        File.WriteAllText(blocked, "a file where the folder should be");

        FileLogOutput? output = RunLogs.TryOpen(blocked, "Game");

        output.Should().BeNull();
    }

    [Fact]
    public void NamesAFolderForTheProgramInTheUsersData()
    {
        string folder = RunLogs.GetFolder("Courtyard");

        folder.Should().EndWith(Path.Combine("Straylight", "Courtyard", "Logs"));
        Path.IsPathRooted(folder).Should().BeTrue();
    }

    private void WriteARun(string line)
    {
        FileLogOutput? output = RunLogs.TryOpen(_folder, "Game");
        output.Should().NotBeNull();
        LogEntry entry = new LogEntry(DateTime.Now, "Engine", LogLevel.Information, line, null);
        output!.Write(in entry);
        output.Dispose();
    }
}
