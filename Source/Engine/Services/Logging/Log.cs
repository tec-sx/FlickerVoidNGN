using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

using Microsoft.Extensions.Logging;

namespace Straylight.Engine.Services.Logging;

/// <summary>
/// The lowest service: named categories, a verbosity for each, and the outputs written messages go to. It owns its outputs and
/// disposes them with itself. Any thread may write; outputs are called one message at a time, by the thread that writes or,
/// with <see cref="LogOptions.WriteBehind"/>, by the log's own thread for messages below a warning.
/// </summary>
public sealed class Log : IDisposable
{
    private readonly Lock _lock;
    private readonly List<LogCategory> _categories;
    private readonly Dictionary<string, LogCategory> _byName;
    private readonly Dictionary<string, LogLevel> _waitingLevels;
    private readonly TimeSpan _utcOffset;
    private ILogOutput[] _outputs;
    private LogLevel _level;
    private LogFactory? _factory;
    private UnhandledExceptionEventHandler? _onUnhandled;
    private readonly LogBehind? _behind;
    private readonly Thread? _writer;
    private volatile bool _closing;

    /// <summary>Whether a line was written that no flush followed; written under the lock, read at the end of a frame.</summary>
    private volatile bool _unflushed;
    private long _problems;

    public Log(LogOptions options)
    {
        _lock = new Lock();
        _categories = new List<LogCategory>();
        _byName = new Dictionary<string, LogCategory>(StringComparer.OrdinalIgnoreCase);
        _waitingLevels = new Dictionary<string, LogLevel>(StringComparer.OrdinalIgnoreCase);
        DateTime now = DateTime.UtcNow;
        _utcOffset = TimeZoneInfo.Local.GetUtcOffset(now);
        _outputs = (ILogOutput[])options.Outputs.Clone();
        _level = options.Level;
        if (options.RecordCrashes)
        {
            _onUnhandled = OnUnhandled;
            AppDomain.CurrentDomain.UnhandledException += _onUnhandled;
        }

        if (options.WriteBehind)
        {
            _behind = new LogBehind();
            _writer = new Thread(WriteBehind);
            _writer.Name = "Log";
            _writer.IsBackground = true;
            _writer.Start();
        }
    }

    /// <summary>The warnings and errors written since the log was made.</summary>
    public long Problems
    {
        get
        {
            return Interlocked.Read(ref _problems);
        }
    }

    /// <summary>Every category made so far, in the order they were made.</summary>
    public ReadOnlySpan<LogCategory> Categories
    {
        get
        {
            return CollectionsMarshal.AsSpan(_categories);
        }
    }

    /// <summary>The level of categories that set none of their own.</summary>
    public LogLevel Level
    {
        get => _level;
        set
        {
            lock (_lock)
            {
                _level = value;
                foreach (LogCategory category in _categories)
                {
                    category.Follow(value);
                }
            }
        }
    }

    /// <summary>Gets the category or makes it. Each owner calls it once, as it starts, and keeps the result.</summary>
    public LogCategory Category(string name)
    {
        lock (_lock)
        {
            LogCategory? known;
            if (_byName.TryGetValue(name, out known))
            {
                return known;
            }

            LogCategory category;
            LogLevel own;
            if (_waitingLevels.Remove(name, out own))
            {
                category = new LogCategory(this, name, own, true);
            }
            else
            {
                category = new LogCategory(this, name, _level, false);
            }

            _categories.Add(category);
            _byName.Add(name, category);
            return category;
        }
    }

    /// <summary>Gives a category a level of its own, such as from the console; a category not made yet gets it when it is made.</summary>
    public void SetLevel(string category, LogLevel level)
    {
        lock (_lock)
        {
            LogCategory? known;
            if (_byName.TryGetValue(category, out known))
            {
                known.Level = level;
                return;
            }

            _waitingLevels[category] = level;
        }
    }

    public void AddOutput(ILogOutput output)
    {
        lock (_lock)
        {
            ILogOutput[] outputs = new ILogOutput[_outputs.Length + 1];
            _outputs.CopyTo(outputs, 0);
            outputs[_outputs.Length] = output;
            _outputs = outputs;
        }
    }

    /// <summary>Stops writing to the output; the caller owns it again.</summary>
    public bool RemoveOutput(ILogOutput output)
    {
        lock (_lock)
        {
            int index = Array.IndexOf(_outputs, output);
            if (index < 0)
            {
                return false;
            }

            ILogOutput[] outputs = new ILogOutput[_outputs.Length - 1];
            Array.Copy(_outputs, 0, outputs, 0, index);
            Array.Copy(_outputs, index + 1, outputs, index, _outputs.Length - index - 1);
            _outputs = outputs;
            return true;
        }
    }

    /// <summary>A logger factory for libraries and Framework code that ask for one; each logger writes into the category of its name.</summary>
    public ILoggerFactory AsFactory()
    {
        lock (_lock)
        {
            if (_factory is null)
            {
                _factory = new LogFactory(this);
            }

            return _factory;
        }
    }

    /// <summary>Writes what waits and flushes every output before it returns.</summary>
    public void Flush()
    {
        lock (_lock)
        {
            if (_behind != null)
            {
                _behind.WriteOut(_outputs);
            }

            foreach (ILogOutput output in _outputs)
            {
                output.Flush();
            }

            _unflushed = false;
        }
    }

    /// <summary>
    /// Flushes the outputs when a line was written since the last flush, so what a frame logged is in the file once the frame is
    /// over. A frame that wrote nothing pays one read of a flag.
    /// </summary>
    public void EndFrame()
    {
        if (_unflushed)
        {
            Flush();
        }
    }

    /// <summary>Writes an exception nothing caught, at Critical, which flushes: the last lines of a program that ends on it.</summary>
    internal void RecordCrash(Exception exception)
    {
        lock (_lock)
        {
            if (_outputs.Length == 0)
            {
                return;
            }
        }

        LogCategory program = Category("Program");
        Dispatch(program, LogLevel.Critical, "The program ends on an exception nothing caught.", exception);
    }

    public void Dispose()
    {
        if (_onUnhandled != null)
        {
            AppDomain.CurrentDomain.UnhandledException -= _onUnhandled;
            _onUnhandled = null;
        }

        if (_writer != null)
        {
            _closing = true;
            _behind!.Wake();
            _writer.Join();
        }

        lock (_lock)
        {
            if (_behind != null)
            {
                _behind.WriteOut(_outputs);
            }

            foreach (ILogOutput output in _outputs)
            {
                output.Flush();
                IDisposable? disposable = output as IDisposable;
                if (disposable != null)
                {
                    disposable.Dispose();
                }
            }

            _outputs = Array.Empty<ILogOutput>();
        }
    }

    internal void Dispatch(LogCategory category, LogLevel level, ReadOnlySpan<char> message, Exception? exception)
    {
        DateTime utc = DateTime.UtcNow;
        long ticks = utc.Ticks + _utcOffset.Ticks;
        DateTime time = new DateTime(ticks, DateTimeKind.Local);
        LogEntry entry = new LogEntry(time, category.Name, level, message, exception);
        LogBehind? behind = _behind;
        if (behind != null && level < LogLevel.Warning && behind.TryAdd(in entry))
        {
            return;
        }

        lock (_lock)
        {
            ILogOutput[] outputs = _outputs;
            if (behind != null)
            {
                behind.WriteOut(outputs);
            }

            for (int index = 0; index < outputs.Length; index++)
            {
                outputs[index].Write(in entry);
            }

            // A warning or worse may be the last thing a program says, so it is not left in a buffer.
            if (level >= LogLevel.Warning)
            {
                _problems++;
                for (int index = 0; index < outputs.Length; index++)
                {
                    outputs[index].Flush();
                }

                _unflushed = false;
            }
            else
            {
                _unflushed = true;
            }
        }
    }

    /// <summary>The log's own thread: hands the outputs what waits each time a line comes, and flushes them, so a file is whole soon after.</summary>
    private void WriteBehind()
    {
        LogBehind behind = _behind!;
        while (!_closing)
        {
            behind.Wait();
            Flush();
        }
    }

    /// <summary>The runtime's last call before it ends the program on an exception; nothing thrown here may hide that exception.</summary>
    private void OnUnhandled(object sender, UnhandledExceptionEventArgs arguments)
    {
        Exception? exception = arguments.ExceptionObject as Exception;
        if (exception == null)
        {
            return;
        }

        try
        {
            RecordCrash(exception);
        }
        catch (Exception)
        {
        }
    }
}
