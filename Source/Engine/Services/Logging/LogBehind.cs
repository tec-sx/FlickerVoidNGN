using System;
using System.Threading;

using Microsoft.Extensions.Logging;

namespace Straylight.Engine.Services.Logging;

/// <summary>
/// Takes written messages into a ring for the log's own thread to hand to the outputs, so the thread that logs pays a copy and
/// never a system call. Two rings change places: one fills while the other is written out.
/// </summary>
internal sealed class LogBehind
{
    private const int MaxLines = 512;
    private const int MaxCharacters = 64 * 1024;

    private readonly Lock _lock = new Lock();
    private readonly AutoResetEvent _waiting = new AutoResetEvent(false);
    private Lines _filling = new Lines();
    private Lines _writing = new Lines();

    /// <summary>Waits until a line has been taken in, or <see cref="Wake"/> was called.</summary>
    public void Wait()
    {
        _waiting.WaitOne();
    }

    public void Wake()
    {
        _waiting.Set();
    }

    /// <summary>Copies the message in; false when the ring has no room for it, and the caller writes it out itself after what waits.</summary>
    public bool TryAdd(in LogEntry entry)
    {
        bool first;
        lock (_lock)
        {
            Lines lines = _filling;
            int length = entry.Message.Length;
            if (lines.Count == MaxLines || lines.Used + length > MaxCharacters)
            {
                return false;
            }

            Span<char> into = new Span<char>(lines.Text, lines.Used, length);
            entry.Message.CopyTo(into);
            int row = lines.Count;
            lines.Starts[row] = lines.Used;
            lines.Lengths[row] = length;
            lines.Levels[row] = entry.Level;
            lines.Categories[row] = entry.Category;
            lines.Times[row] = entry.Time;
            lines.Exceptions[row] = entry.Exception;
            lines.Used += length;
            lines.Count = row + 1;
            first = row == 0;
        }

        // The thread is woken for the first line only; it takes all that came by the time it looks.
        if (first)
        {
            _waiting.Set();
        }

        return true;
    }

    /// <summary>Hands the outputs every line that waits, in the order written; called with the outputs held, by one thread at a time.</summary>
    public void WriteOut(ILogOutput[] outputs)
    {
        Lines lines;
        lock (_lock)
        {
            lines = _filling;
            _filling = _writing;
            _writing = lines;
        }

        for (int row = 0; row < lines.Count; row++)
        {
            ReadOnlySpan<char> message = new ReadOnlySpan<char>(lines.Text, lines.Starts[row], lines.Lengths[row]);
            LogEntry entry = new LogEntry(lines.Times[row], lines.Categories[row], lines.Levels[row], message, lines.Exceptions[row]);
            for (int index = 0; index < outputs.Length; index++)
            {
                outputs[index].Write(in entry);
            }

            lines.Exceptions[row] = null;
        }

        lines.Count = 0;
        lines.Used = 0;
    }

    /// <summary>One ring: the lines' characters in a block and a row of each field.</summary>
    private sealed class Lines
    {
        public readonly char[] Text = new char[MaxCharacters];
        public readonly int[] Starts = new int[MaxLines];
        public readonly int[] Lengths = new int[MaxLines];
        public readonly LogLevel[] Levels = new LogLevel[MaxLines];
        public readonly string[] Categories = new string[MaxLines];
        public readonly DateTime[] Times = new DateTime[MaxLines];
        public readonly Exception?[] Exceptions = new Exception?[MaxLines];
        public int Count;
        public int Used;
    }
}
