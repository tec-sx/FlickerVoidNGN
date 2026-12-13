using System;
using System.IO;

namespace Straylight.Engine.Services.Logging;

/// <summary>Writes each message as a line to the terminal.</summary>
public sealed class ConsoleLogOutput : ILogOutput
{
    private readonly TextWriter _writer;
    private char[] _prefix;

    public ConsoleLogOutput()
    {
        _writer = Console.Out;
        _prefix = new char[128];
    }

    public void Write(in LogEntry entry)
    {
        int needed = LogLine.GetPrefixLength(entry.Category);
        if (needed > _prefix.Length)
        {
            _prefix = new char[needed];
        }

        int length = LogLine.WritePrefix(in entry, _prefix);
        ReadOnlySpan<char> prefix = new ReadOnlySpan<char>(_prefix, 0, length);
        _writer.Write(prefix);
        _writer.Write(entry.Message);
        _writer.WriteLine();
        if (entry.Exception is not null)
        {
            string exception = entry.Exception.ToString();
            _writer.WriteLine(exception);
        }
    }

    public void Flush()
    {
        _writer.Flush();
    }
}
