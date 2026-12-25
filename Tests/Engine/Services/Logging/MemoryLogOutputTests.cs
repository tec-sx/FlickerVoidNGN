using Microsoft.Extensions.Logging;

using Straylight.Engine.Services.Logging;

namespace Straylight.Engine.Services.Tests.Logging;

public class MemoryLogOutputTests
{
    [Fact]
    public void KeepsTheLastLines()
    {
        MemoryLogOutput output = new MemoryLogOutput(2, 100);

        Write(output, "one");
        Write(output, "two");
        Write(output, "three");

        output.Count.Should().Be(2);
        output.GetText(0).ToString().Should().Be("two");
        output.GetText(1).ToString().Should().Be("three");
    }

    [Fact]
    public void DropsTheOldestLinesWhenItsCharactersRunOut()
    {
        MemoryLogOutput output = new MemoryLogOutput(10, 10);

        Write(output, "aaaa");
        Write(output, "bbbb");
        Write(output, "cccc");

        output.Count.Should().Be(2);
        output.GetText(0).ToString().Should().Be("bbbb");
        output.GetText(1).ToString().Should().Be("cccc");
    }

    [Fact]
    public void KeepsOrderAfterGoingRoundManyTimes()
    {
        MemoryLogOutput output = new MemoryLogOutput(4, 20);

        for (int index = 0; index < 50; index++)
        {
            string text = "line " + index;
            Write(output, text);
        }

        output.Count.Should().BeGreaterThanOrEqualTo(2);
        output.GetText(output.Count - 1).ToString().Should().Be("line 49");
        output.GetText(output.Count - 2).ToString().Should().Be("line 48");
    }

    [Fact]
    public void CutsAMessageLongerThanItsCharacters()
    {
        MemoryLogOutput output = new MemoryLogOutput(4, 5);

        Write(output, "abcdefgh");

        output.GetText(0).ToString().Should().Be("abcde");
    }

    [Fact]
    public void CountsUpItsVersionWithEveryMessage()
    {
        MemoryLogOutput output = new MemoryLogOutput(1, 100);
        long first = output.Version;

        Write(output, "one");
        Write(output, "two");

        output.Version.Should().Be(first + 2);
    }

    [Fact]
    public void KeepsTheTimeLevelAndCategory()
    {
        MemoryLogOutput output = new MemoryLogOutput(4, 100);
        DateTime time = new DateTime(2026, 12, 13, 17, 30, 5, DateTimeKind.Local);
        LogEntry entry = new LogEntry(time, "Sound", LogLevel.Error, "Device lost.", null);

        output.Write(in entry);

        output.GetTime(0).Should().Be(time);
        output.GetLevel(0).Should().Be(LogLevel.Error);
        output.GetCategory(0).Should().Be("Sound");
    }

    private static void Write(MemoryLogOutput output, string text)
    {
        LogEntry entry = new LogEntry(DateTime.Now, "Test", LogLevel.Information, text, null);
        output.Write(in entry);
    }

    [Fact]
    public void GivesAnEmptyLineForOneThatWentWhileTheReaderCounted()
    {
        MemoryLogOutput output = new MemoryLogOutput(4, 100);
        Write(output, "one");

        output.GetText(3).Should().BeEmpty();
        output.GetCategory(3).Should().BeEmpty();
        output.GetLevel(3).Should().Be(LogLevel.None);
    }

    [Fact]
    public void GivesWholeLinesToAReaderWhileAnotherThreadWrites()
    {
        MemoryLogOutput output = new MemoryLogOutput(8, 64);
        bool done = false;
        Thread writer = new Thread(() =>
        {
            for (int line = 0; line < 200000; line++)
            {
                if ((line & 1) == 0)
                {
                    Write(output, "aaaaaaaaaaaaaaaaaaaaaaaa");
                }
                else
                {
                    Write(output, "bbbbbbbbbbbbbbbb");
                }
            }

            Volatile.Write(ref done, true);
        });
        List<string> torn = new List<string>();

        writer.Start();
        while (!Volatile.Read(ref done))
        {
            int count = output.Count;
            for (int index = 0; index < count; index++)
            {
                string text = output.GetText(index);
                if (text.Length != 0 && text != "aaaaaaaaaaaaaaaaaaaaaaaa" && text != "bbbbbbbbbbbbbbbb")
                {
                    torn.Add(text);
                }
            }
        }

        writer.Join();

        torn.Should().BeEmpty();
    }
}
