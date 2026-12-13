using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace Straylight.Engine.Services.Resources;

/// <summary>
/// Watches a folder and its subfolders for files written on disk and hands each one over once, on the thread that collects them,
/// after its writes have settled and it can be read. A file gone by then, such as the temporary file of a save through a rename, is
/// forgotten, and one another program still holds is tried again only after <see cref="HeldTime"/>, as every failed open throws and
/// a debugger stops the whole game on each exception.
/// </summary>
internal sealed class FolderWatcher : IDisposable
{
    /// <summary>How long a file must go without writes before it counts as saved: editors write a file in several steps.</summary>
    public static readonly TimeSpan SettleTime = TimeSpan.FromMilliseconds(100);

    /// <summary>How long a file another program still holds open waits before it is opened again, rather than on every frame.</summary>
    public static readonly TimeSpan HeldTime = TimeSpan.FromMilliseconds(500);

    private static readonly long SettleTicks = (long)(SettleTime.TotalSeconds * Stopwatch.Frequency);
    private static readonly long HeldTicks = (long)(HeldTime.TotalSeconds * Stopwatch.Frequency);

    private readonly FileSystemWatcher _watcher;
    private readonly Lock _lock;

    // Each changed file's full path and the timestamp from which it may be opened.
    private readonly Dictionary<string, long> _pending;
    private readonly List<string> _due;

    public FolderWatcher(string folder)
    {
        _lock = new Lock();
        _pending = new Dictionary<string, long>(StringComparer.Ordinal);
        _due = new List<string>();
        _watcher = new FileSystemWatcher(folder);
        _watcher.IncludeSubdirectories = true;
        _watcher.NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime;
        _watcher.Changed += OnChanged;
        _watcher.Created += OnChanged;
        _watcher.Renamed += OnRenamed;
        _watcher.EnableRaisingEvents = true;
    }

    /// <summary>Adds the full paths of the files saved since the last call that have settled and can be read.</summary>
    public void Collect(List<string> ready)
    {
        long now = Stopwatch.GetTimestamp();
        lock (_lock)
        {
            if (_pending.Count == 0)
            {
                return;
            }

            _due.Clear();
            foreach (KeyValuePair<string, long> pending in _pending)
            {
                if (now >= pending.Value)
                {
                    _due.Add(pending.Key);
                }
            }

            for (int index = 0; index < _due.Count; index++)
            {
                string path = _due[index];
                if (!File.Exists(path))
                {
                    _pending.Remove(path);
                }
                else if (CanRead(path))
                {
                    _pending.Remove(path);
                    ready.Add(path);
                }
                else
                {
                    _pending[path] = now + HeldTicks;
                }
            }
        }
    }

    public void Dispose()
    {
        _watcher.Dispose();
    }

    private static bool CanRead(string path)
    {
        try
        {
            FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            stream.Dispose();
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private void OnChanged(object sender, FileSystemEventArgs change)
    {
        Record(change.FullPath);
    }

    private void OnRenamed(object sender, RenamedEventArgs change)
    {
        Record(change.FullPath);
    }

    /// <summary>Notes a write from the watcher's thread; folders are skipped.</summary>
    private void Record(string path)
    {
        if (Directory.Exists(path))
        {
            return;
        }

        long due = Stopwatch.GetTimestamp() + SettleTicks;
        lock (_lock)
        {
            _pending[path] = due;
        }
    }
}
