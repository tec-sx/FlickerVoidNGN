using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

using Microsoft.Extensions.Logging;

namespace Straylight.Engine.Services.Logging;

/// <summary>
/// The lowest service: named categories, a verbosity for each, and the outputs written messages go to. It owns its outputs and
/// disposes them with itself. Any thread may write; outputs are called one message at a time.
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
            if (_byName.TryGetValue(name, out LogCategory? known))
            {
                return known;
            }

            LogCategory category;
            if (_waitingLevels.Remove(name, out LogLevel own))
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
            if (_byName.TryGetValue(category, out LogCategory? known))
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

    public void Flush()
    {
        lock (_lock)
        {
            foreach (ILogOutput output in _outputs)
            {
                output.Flush();
            }
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            foreach (ILogOutput output in _outputs)
            {
                output.Flush();
                if (output is IDisposable disposable)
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
        lock (_lock)
        {
            ILogOutput[] outputs = _outputs;
            for (int index = 0; index < outputs.Length; index++)
            {
                outputs[index].Write(in entry);
            }
        }
    }
}
