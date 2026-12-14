using System;
using System.IO;
using System.Text;

namespace Straylight.Engine.Services.Logging;

/// <summary>
/// Writes each message as a line to a file made anew, such as Game.log in the player's folder. The one file the engine writes without
/// the Resource Manager, as the log has to work before it and while it fails.
/// </summary>
public sealed class FileLogOutput : ILogOutput, IDisposable
{
    public readonly string Path;

    private readonly StreamWriter _writer;
    private char[] _prefix;

    public FileLogOutput(string path)
    {
        Path = path;
        string? folder = System.IO.Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(folder))
        {
            Directory.CreateDirectory(folder);
        }

        FileStream stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read, 4096);
        UTF8Encoding encoding = new UTF8Encoding(false);
        _writer = new StreamWriter(stream, encoding, 65536);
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

    public void Dispose()
    {
        _writer.Dispose();
    }
}
