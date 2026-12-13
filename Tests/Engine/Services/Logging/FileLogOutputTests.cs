using Microsoft.Extensions.Logging;

using Straylight.Engine.Services.Logging;

namespace Straylight.Engine.Services.Tests.Logging;

public sealed class FileLogOutputTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "straylight-log-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void WritesOneLinePerMessageIntoANewFile()
    {
        string path = Path.Combine(_folder, "Logs", "Game.log");
        DateTime time = new DateTime(2026, 12, 13, 17, 30, 5, 120, DateTimeKind.Local);
        LogEntry first = new LogEntry(time, "Graphics", LogLevel.Warning, "No ray queries.", null);
        LogEntry second = new LogEntry(time, "Sound", LogLevel.Information, "Opened the device.", null);

        using (FileLogOutput output = new FileLogOutput(path))
        {
            output.Write(in first);
            output.Write(in second);
            output.Flush();
        }

        string[] lines = File.ReadAllLines(path);
        lines.Should().Equal(
            "17:30:05.120 Warning Graphics: No ray queries.",
            "17:30:05.120 Information Sound: Opened the device.");
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }
}
