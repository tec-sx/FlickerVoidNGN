using Microsoft.Extensions.Logging;

using Straylight.Engine.Services.Logging;

namespace Straylight.Engine.Services.Tests.Logging;

public class LogBehindTests
{
    private readonly LogTestsBuilder _builder = new LogTestsBuilder();

    [Fact]
    public void ReturnsBeforeASlowOutputHasWritten()
    {
        SlowOutput slow = new SlowOutput();
        using Log log = _builder.WritingBehind().WithOutput(slow).Build();
        LogCategory sound = log.Category("Sound");

        sound.Write(LogLevel.Information, "Opened the device.");
        bool written = slow.Lines.Count > 0;
        slow.Go.Set();
        log.Flush();

        written.Should().BeFalse("the output still waited when the call came back");
        slow.Lines.Should().Equal("Opened the device.");
    }

    [Fact]
    public void WritesWhatWaitsByItselfSoon()
    {
        using Log log = _builder.WritingBehind().Build();
        LogCategory sound = log.Category("Sound");

        sound.Write(LogLevel.Information, "Opened the device.");
        bool arrived = SpinWait.SpinUntil(() => _builder.Output.Count == 1, TimeSpan.FromSeconds(5));

        arrived.Should().BeTrue();
        _builder.Output.GetText(0).Should().Be("Opened the device.");
        _builder.Output.GetCategory(0).Should().Be("Sound");
    }

    [Fact]
    public void WritesAWarningBeforeTheCallReturnsWithAllThatCameBeforeIt()
    {
        CountingOutput counting = new CountingOutput();
        using Log log = _builder.WritingBehind().WithOutput(counting).Build();
        LogCategory sound = log.Category("Sound");
        for (int line = 0; line < 50; line++)
        {
            sound.Write(LogLevel.Information, "Line " + line);
        }

        sound.Write(LogLevel.Warning, "No device.");

        counting.Lines.Should().HaveCount(51);
        counting.Lines[50].Should().Be("No device.");
        counting.Lines[49].Should().Be("Line 49");
        counting.FlushedAt.Should().Be(51, "a warning may be the last thing a program says");
    }

    [Fact]
    public void LosesNothingAndKeepsEachThreadsOrderWhenMoreIsLoggedThanTheRingHolds()
    {
        CountingOutput counting = new CountingOutput();
        Log log = _builder.WritingBehind().WithOutput(counting).Build();
        LogCategory first = log.Category("First");
        LogCategory second = log.Category("Second");
        string filler = new string('x', 200);

        Thread other = new Thread(() =>
        {
            for (int line = 0; line < 20000; line++)
            {
                second.Write(LogLevel.Information, "b" + line + filler);
            }
        });
        other.Start();
        for (int line = 0; line < 20000; line++)
        {
            first.Write(LogLevel.Information, "a" + line + filler);
        }

        other.Join();
        log.Dispose();

        counting.Lines.Should().HaveCount(40000);
        List<string> ofFirst = counting.Lines.FindAll(text => text[0] == 'a');
        ofFirst.Should().HaveCount(20000);
        for (int line = 0; line < ofFirst.Count; line++)
        {
            ofFirst[line].Should().StartWith("a" + line + "x");
        }
    }

    [Fact]
    public void KeepsAnExceptionWithItsLine()
    {
        CountingOutput counting = new CountingOutput();
        using Log log = _builder.WritingBehind().WithOutput(counting).Build();
        LogCategory sound = log.Category("Sound");
        InvalidOperationException failure = new InvalidOperationException("No.");

        sound.Write(LogLevel.Information, "A source failed.", failure);
        log.Flush();

        counting.Exceptions.Should().Equal(failure);
    }

    private sealed class SlowOutput : ILogOutput
    {
        public readonly ManualResetEventSlim Go = new ManualResetEventSlim();
        public readonly List<string> Lines = new List<string>();

        public void Write(in LogEntry entry)
        {
            Go.Wait();
            Lines.Add(entry.Message.ToString());
        }

        public void Flush()
        {
        }
    }

    private sealed class CountingOutput : ILogOutput
    {
        public readonly List<string> Lines = new List<string>();
        public readonly List<Exception> Exceptions = new List<Exception>();
        public int FlushedAt;

        public void Write(in LogEntry entry)
        {
            Lines.Add(entry.Message.ToString());
            if (entry.Exception != null)
            {
                Exceptions.Add(entry.Exception);
            }
        }

        public void Flush()
        {
            FlushedAt = Lines.Count;
        }
    }
}
