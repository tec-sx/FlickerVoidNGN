using Microsoft.Extensions.Logging;

using Straylight.Engine.Services.Logging;

namespace Straylight.Engine.Services.Tests.Logging;

public class LogTests
{
    private readonly LogTestsBuilder _builder = new LogTestsBuilder();

    [Fact]
    public void MakesEachCategoryOnceByName()
    {
        Log log = _builder.Build();

        LogCategory first = log.Category("Graphics");
        LogCategory second = log.Category("graphics");

        second.Should().BeSameAs(first);
        log.Categories.Length.Should().Be(1);
        first.Name.Should().Be("Graphics");
    }

    [Fact]
    public void WritesAMessageWithItsCategoryAndLevel()
    {
        Log log = _builder.Build();
        LogCategory graphics = log.Category("Graphics");

        graphics.Write(LogLevel.Warning, "No ray queries.");

        _builder.Output.Count.Should().Be(1);
        _builder.Output.GetText(0).ToString().Should().Be("No ray queries.");
        _builder.Output.GetCategory(0).Should().Be("Graphics");
        _builder.Output.GetLevel(0).Should().Be(LogLevel.Warning);
    }

    [Fact]
    public void SkipsMessagesBelowTheCategorysLevel()
    {
        Log log = _builder.WithLevel(LogLevel.Warning).Build();
        LogCategory sound = log.Category("Sound");

        bool on = sound.IsOn(LogLevel.Information);
        sound.Write(LogLevel.Information, "Opened the device.");

        on.Should().BeFalse();
        _builder.Output.Count.Should().Be(0);
    }

    [Fact]
    public void CategoriesWithoutALevelOfTheirOwnFollowTheLog()
    {
        Log log = _builder.Build();
        LogCategory sound = log.Category("Sound");
        LogCategory graphics = log.Category("Graphics");
        graphics.Level = LogLevel.Debug;

        log.Level = LogLevel.Error;

        sound.Level.Should().Be(LogLevel.Error);
        graphics.Level.Should().Be(LogLevel.Debug);
    }

    [Fact]
    public void ALevelSetByNameWaitsForItsCategory()
    {
        Log log = _builder.Build();

        log.SetLevel("Input", LogLevel.Trace);
        LogCategory input = log.Category("Input");
        log.Level = LogLevel.Error;

        input.Level.Should().Be(LogLevel.Trace);
    }

    [Fact]
    public void StopsWritingToARemovedOutput()
    {
        Log log = _builder.Build();
        LogCategory graphics = log.Category("Graphics");

        bool removed = log.RemoveOutput(_builder.Output);
        graphics.Write(LogLevel.Error, "Lost the device.");

        removed.Should().BeTrue();
        _builder.Output.Count.Should().Be(0);
    }

    [Fact]
    public void CarriesTheException()
    {
        Log log = _builder.Build();
        LogCategory resources = log.Category("Resources");
        InvalidOperationException problem = new InvalidOperationException("Broken.");
        RecordingOutput recording = new RecordingOutput();
        log.AddOutput(recording);

        resources.Write(LogLevel.Error, "Could not read Sky.slenv.", problem);

        recording.Exception.Should().BeSameAs(problem);
        recording.Message.Should().Be("Could not read Sky.slenv.");
    }

    [Fact]
    public void WritingABuiltMessageAllocatesNothing()
    {
        Log log = _builder.Build();
        LogCategory graphics = log.Category("Graphics");
        WriteFrameMessage(graphics, 1);

        long before = GC.GetAllocatedBytesForCurrentThread();
        WriteFrameMessage(graphics, 2);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        allocated.Should().Be(0);
        _builder.Output.GetText(1).ToString().Should().Be("Frame 2 took 1.5 ms");
    }

    [Fact]
    public void LoggersFromTheFactoryWriteIntoTheirCategory()
    {
        Log log = _builder.WithLevel(LogLevel.Warning).Build();
        ILoggerFactory factory = log.AsFactory();
        ILogger logger = factory.CreateLogger("Physics");

        bool information = logger.IsEnabled(LogLevel.Information);
        logger.LogWarning("Body {Name} fell through the floor.", "Crate");

        information.Should().BeFalse();
        _builder.Output.GetText(0).ToString().Should().Be("Body Crate fell through the floor.");
        _builder.Output.GetCategory(0).Should().Be("Physics");
        log.Category("Physics").Should().NotBeNull();
    }

    private static void WriteFrameMessage(LogCategory category, int frame)
    {
        Span<char> buffer = stackalloc char[64];
        LogText text = new LogText(buffer);
        text.Append("Frame ");
        text.Append(frame);
        text.Append(" took ");
        text.Append(1.5f);
        text.Append(" ms");
        category.Write(LogLevel.Information, text.AsSpan());
    }

    private sealed class RecordingOutput : ILogOutput
    {
        public string Message { get; private set; } = "";

        public Exception? Exception { get; private set; }

        public void Write(in LogEntry entry)
        {
            Message = entry.Message.ToString();
            Exception = entry.Exception;
        }

        public void Flush()
        {
        }
    }
}
