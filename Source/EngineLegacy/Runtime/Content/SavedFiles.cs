using System.Diagnostics;

namespace FlickerVoid.EngineLegacy.Runtime.Content;

/// <summary>
/// Watches a folder and its subfolders for files written on disk and hands each one over once, on the thread that collects them,
/// after its writes have settled and it can be read. A file gone by then, such as the temporary file of a save through a rename, is
/// forgotten, and one another program still holds is tried again only after <see cref="HeldTime"/>, as every failed open throws and
/// a debugger stops the whole game on each exception.
/// </summary>
public sealed class SavedFiles : IDisposable
{
    /// <summary>How long a file must go without writes before it counts as saved: editors write a file in several steps.</summary>
    public static readonly TimeSpan SettleTime = TimeSpan.FromMilliseconds(100);

    /// <summary>How long a file another program still holds open waits before it is opened again, rather than on every update.</summary>
    public static readonly TimeSpan HeldTime = TimeSpan.FromMilliseconds(500);

    private static readonly long SettleTicks = (long)(SettleTime.TotalSeconds * Stopwatch.Frequency);
    private static readonly long HeldTicks = (long)(HeldTime.TotalSeconds * Stopwatch.Frequency);

    private readonly Predicate<string> _include;
    private readonly FileSystemWatcher _watcher;

    // Each changed file and the Stopwatch timestamp from which it may be opened.
    private readonly Dictionary<string, long> _pending = [];
    private readonly List<string> _due = [];
    private readonly List<string> _ready = [];

    /// <summary>Starts watching the folder for the files <paramref name="include"/> takes, every file without one.</summary>
    public SavedFiles(string folder, Predicate<string>? include = null)
    {
        _include = include ?? (static _ => true);
        _watcher = new FileSystemWatcher(folder)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime,
        };
        _watcher.Changed += HandleChanged;
        _watcher.Created += HandleChanged;
        _watcher.Renamed += HandleRenamed;
        _watcher.EnableRaisingEvents = true;
    }

    /// <summary>The full paths of the files saved since the last call that have settled and can be read; the list is reused.</summary>
    public IReadOnlyList<string> Collect()
    {
        _ready.Clear();
        _due.Clear();
        long now = Stopwatch.GetTimestamp();
        lock (_pending)
        {
            if (_pending.Count == 0)
            {
                return _ready;
            }

            foreach ((string path, long due) in _pending)
            {
                if (now >= due)
                {
                    _due.Add(path);
                }
            }

            foreach (string path in _due)
            {
                if (!File.Exists(path))
                {
                    _pending.Remove(path);
                }
                else if (CanRead(path))
                {
                    _pending.Remove(path);
                    _ready.Add(path);
                }
                else
                {
                    _pending[path] = now + HeldTicks;
                }
            }
        }

        return _ready;
    }

    public void Dispose()
    {
        _watcher.Dispose();
    }

    private static bool CanRead(string path)
    {
        try
        {
            using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.Read);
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

    private void HandleChanged(object sender, FileSystemEventArgs e)
    {
        Record(e.FullPath);
    }

    private void HandleRenamed(object sender, RenamedEventArgs e)
    {
        Record(e.FullPath);
    }

    /// <summary>Notes a write from the watcher's thread; folders and the files it does not take are skipped.</summary>
    private void Record(string path)
    {
        if (!_include(path) || Directory.Exists(path))
        {
            return;
        }

        long due = Stopwatch.GetTimestamp() + SettleTicks;
        lock (_pending)
        {
            _pending[path] = due;
        }
    }
}
