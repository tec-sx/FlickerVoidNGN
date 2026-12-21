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

    /// <summary>
    /// The watcher's buffer, the most the system takes: a burst of writes (a content build) overflows the 8 KB it has by default,
    /// and what overflows is lost.
    /// </summary>
    public const int BufferBytes = 65536;

    /// <summary>How far before the last collection a file may have been written and still be told of again after changes were lost.</summary>
    public static readonly TimeSpan LostMargin = TimeSpan.FromSeconds(5);

    private static readonly long SettleTicks = (long)(SettleTime.TotalSeconds * Stopwatch.Frequency);
    private static readonly long HeldTicks = (long)(HeldTime.TotalSeconds * Stopwatch.Frequency);

    private readonly FileSystemWatcher _watcher;
    private readonly Lock _lock;
    private readonly string _folder;

    // Set by the watcher's thread when it lost changes; the next collection looks at the folder itself.
    private volatile bool _lost;
    private int _lostCount;
    private long _collectedAt;

    // Each changed file's full path and the timestamp from which it may be opened.
    private readonly Dictionary<string, long> _pending;
    private readonly List<string> _due;

    public FolderWatcher(string folder)
    {
        _lock = new Lock();
        _pending = new Dictionary<string, long>(StringComparer.Ordinal);
        _due = new List<string>();
        _folder = folder;
        _collectedAt = Stopwatch.GetTimestamp();
        _watcher = new FileSystemWatcher(folder);
        _watcher.InternalBufferSize = BufferBytes;
        _watcher.IncludeSubdirectories = true;
        _watcher.NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime;
        _watcher.Changed += OnChanged;
        _watcher.Created += OnChanged;
        _watcher.Renamed += OnRenamed;
        _watcher.Error += OnError;
        _watcher.EnableRaisingEvents = true;
    }

    /// <summary>Adds the full paths of the files saved since the last call that have settled and can be read.</summary>
    public void Collect(List<string> ready)
    {
        long now = Stopwatch.GetTimestamp();
        long before = _collectedAt;
        _collectedAt = now;
        if (_lost)
        {
            _lost = false;
            FindWrittenSince(now - before);
        }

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

    /// <summary>How many times changes were lost since the last call.</summary>
    public int TakeLost()
    {
        if (Volatile.Read(ref _lostCount) == 0)
        {
            return 0;
        }

        return Interlocked.Exchange(ref _lostCount, 0);
    }

    /// <summary>Notes that changes were lost: the watcher's buffer overflowed, or the system stopped telling it.</summary>
    public void Lose()
    {
        Interlocked.Increment(ref _lostCount);
        _lost = true;
    }

    public void Dispose()
    {
        _watcher.Dispose();
    }

    // The watcher cannot say which changes it lost, so every file written since the collection before this one, and a margin
    // before it, is taken as changed: the folder is read once, which a frame after a lost burst can bear.
    private void FindWrittenSince(long ticksSinceCollected)
    {
        double seconds = (double)ticksSinceCollected / Stopwatch.Frequency;
        DateTime since = DateTime.UtcNow - TimeSpan.FromSeconds(seconds) - LostMargin;
        long due = Stopwatch.GetTimestamp();
        try
        {
            DirectoryInfo folder = new DirectoryInfo(_folder);
            IEnumerable<FileInfo> files = folder.EnumerateFiles("*", SearchOption.AllDirectories);
            foreach (FileInfo file in files)
            {
                if (file.LastWriteTimeUtc < since)
                {
                    continue;
                }

                lock (_lock)
                {
                    _pending.TryAdd(file.FullName, due);
                }
            }
        }
        catch (IOException)
        {
            // A folder removed while it is read: what it held is gone, and the rest was found.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private void OnError(object sender, ErrorEventArgs error)
    {
        Lose();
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
