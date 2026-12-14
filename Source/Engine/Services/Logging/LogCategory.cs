using System;
using System.Runtime.CompilerServices;

using Microsoft.Extensions.Logging;

namespace Straylight.Engine.Services.Logging;

/// <summary>
/// One named stream of messages, such as "Graphics". Its owner asks the log for it once and keeps it; checking whether a level is on is
/// one comparison in the caller.
/// </summary>
public sealed class LogCategory
{
    public readonly string Name;

    private readonly Log _log;
    private LogLevel _level;
    private bool _hasOwnLevel;

    internal LogCategory(Log log, string name, LogLevel level, bool hasOwnLevel)
    {
        _log = log;
        Name = name;
        _level = level;
        _hasOwnLevel = hasOwnLevel;
    }

    /// <summary>Messages below it are skipped. Setting it gives the category a level of its own, which the log's level no longer changes.</summary>
    public LogLevel Level
    {
        get => _level;
        set
        {
            _level = value;
            _hasOwnLevel = true;
        }
    }

    internal bool HasOwnLevel => _hasOwnLevel;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool IsOn(LogLevel level)
    {
        return level >= _level;
    }

    /// <summary>Writes a fixed text, or one built with <see cref="LogText"/>, when the level is on.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Write(LogLevel level, ReadOnlySpan<char> message)
    {
        if (level < _level)
        {
            return;
        }

        _log.Dispatch(this, level, message, null);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Write(LogLevel level, ReadOnlySpan<char> message, Exception exception)
    {
        if (level < _level)
        {
            return;
        }

        _log.Dispatch(this, level, message, exception);
    }

    internal void Follow(LogLevel level)
    {
        if (!_hasOwnLevel)
        {
            _level = level;
        }
    }
}
