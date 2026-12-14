using System.Diagnostics;

using FlickerVoid.EngineLegacy.Runtime.Content;

namespace FlickerVoid.Tools.Builder.Watching;

/// <summary>
/// Watches source content folders and builds a folder again once a file in it was saved and its writes have settled, so a
/// running game sees the built file change; the build cache keeps it to the files that changed. Given the content root, it
/// writes what it builds and what failed there (<see cref="ContentBuildStatus"/>) for the editor to show, starting idle.
/// </summary>
public sealed class ContentWatchBuilder : IDisposable
{
    /// <summary>How long a folder must go without writes before it is built: editors save a file in several steps.</summary>
    public static readonly TimeSpan SettleTime = TimeSpan.FromMilliseconds(100);

    private readonly AssetBuilder _builder;
    private readonly List<FileSystemWatcher> _watchers = [];
    private readonly Dictionary<ContentBuildFolder, long> _pending = [];
    private readonly List<ContentBuildFolder> _ready = [];
    private readonly string? _contentRoot;
    private readonly SortedDictionary<string, string> _failed = new(StringComparer.Ordinal);
    private bool _unwritten;

    public ContentWatchBuilder(AssetBuilder builder, IReadOnlyList<ContentBuildFolder> folders, string? contentRoot = null)
    {
        _builder = builder;
        _contentRoot = contentRoot;
        foreach (ContentBuildFolder folder in folders)
        {
            FileSystemWatcher watcher = new(folder.Source)
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime,
            };
            watcher.Changed += (_, _) => Record(folder);
            watcher.Created += (_, _) => Record(folder);
            watcher.Deleted += (_, _) => Record(folder);
            watcher.Renamed += (_, _) => Record(folder);
            watcher.EnableRaisingEvents = true;
            _watchers.Add(watcher);
        }

        WriteStatus(null, 0, 0);
    }

    /// <summary>Builds each folder whose writes have settled and returns their reports; call it in a loop.</summary>
    public IReadOnlyList<BuildReport> BuildSettled()
    {
        CollectSettled();
        List<BuildReport> reports = [];
        foreach (ContentBuildFolder folder in _ready)
        {
            BuildReport report = _builder.Build(folder.Source, folder.Output, (path, done, total) => WriteBuilding(folder, path, done, total));
            Remember(folder, report);
            reports.Add(report);
        }

        if (_ready.Count > 0 || _unwritten)
        {
            WriteStatus(null, 0, 0);
        }

        return reports;
    }

    public void Dispose()
    {
        foreach (FileSystemWatcher watcher in _watchers)
        {
            watcher.Dispose();
        }
    }

    private void CollectSettled()
    {
        _ready.Clear();
        long now = Stopwatch.GetTimestamp();
        lock (_pending)
        {
            foreach ((ContentBuildFolder folder, long written) in _pending)
            {
                TimeSpan quiet = Stopwatch.GetElapsedTime(written, now);
                if (quiet >= SettleTime)
                {
                    _ready.Add(folder);
                }
            }

            foreach (ContentBuildFolder folder in _ready)
            {
                _pending.Remove(folder);
            }
        }
    }

    private void WriteBuilding(ContentBuildFolder folder, string path, int done, int total)
    {
        string contentPath = ToContentPath(folder, path);
        WriteStatus(contentPath, done, total);
    }

    /// <summary>Keeps each failure until its file builds or goes.</summary>
    private void Remember(ContentBuildFolder folder, BuildReport report)
    {
        IEnumerable<string> cleared = report.Built.Concat(report.Removed);
        foreach (string path in cleared)
        {
            string contentPath = ToContentPath(folder, path);
            _failed.Remove(contentPath);
        }

        foreach (BuildFailure failure in report.Failed)
        {
            string contentPath = ToContentPath(folder, failure.Path);
            _failed[contentPath] = failure.Message;
        }
    }

    private void WriteStatus(string? building, int done, int total)
    {
        if (_contentRoot is null)
        {
            return;
        }

        List<ContentBuildProblem> failed = [.. _failed.Select(static pair => new ContentBuildProblem(pair.Key, pair.Value))];
        ContentBuildStatus status = new(building, done, total, failed);
        try
        {
            status.Write(_contentRoot);
            _unwritten = false;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The editor reading it at that moment on Windows: the next call writes it again.
            _unwritten = true;
        }
    }

    private string ToContentPath(ContentBuildFolder folder, string path)
    {
        string fullPath = AssetPaths.ToFullPath(folder.Output, path);
        return AssetPaths.ToRelativePath(_contentRoot ?? folder.Output, fullPath);
    }

    /// <summary>Notes a write from a watcher's thread.</summary>
    private void Record(ContentBuildFolder folder)
    {
        long now = Stopwatch.GetTimestamp();
        lock (_pending)
        {
            _pending[folder] = now;
        }
    }
}
