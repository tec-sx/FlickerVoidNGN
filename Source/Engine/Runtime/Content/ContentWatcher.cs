using System.Diagnostics;

using Arch.System;

using FlickerVoid.Engine.Runtime.Loop;

namespace FlickerVoid.Engine.Runtime.Content;

/// <summary>
/// Watches the content folder for files that change on disk and reports each one to the content manager once per frame, on
/// the game thread, after its writes have settled and it can be read. In a development build (one with a
/// <see cref="ContentBuildManifest"/>) it also writes the game's <see cref="ContentSchemas"/> into its source folders and runs
/// the builder over them (<see cref="ContentBuildProcess"/>), so a saved source file reaches the game the same way.
/// </summary>
public sealed class ContentWatcher : ISystem<GameTime>
{
    /// <summary>How long a file must go without writes before it counts as saved: editors write a file in several steps.</summary>
    public static readonly TimeSpan SettleTime = TimeSpan.FromMilliseconds(100);

    /// <summary>How long a file another program still holds open waits before it is opened again, rather than on every update.</summary>
    public static readonly TimeSpan HeldTime = TimeSpan.FromMilliseconds(500);

    private static readonly long SettleTicks = (long)(SettleTime.TotalSeconds * Stopwatch.Frequency);
    private static readonly long HeldTicks = (long)(HeldTime.TotalSeconds * Stopwatch.Frequency);

    private readonly IContentManager _content;
    private readonly ContentSchemas? _schemas;

    // Each changed file and the Stopwatch timestamp from which it may be opened.
    private readonly Dictionary<string, long> _pending = [];
    private readonly List<string> _due = [];
    private readonly List<string> _ready = [];
    private FileSystemWatcher? _watcher;
    private ContentBuildProcess? _builder;

    public ContentWatcher(IContentManager content, ContentSchemas? schemas = null)
    {
        _content = content;
        _schemas = schemas;
    }

    public void Initialize()
    {
        _watcher = new FileSystemWatcher(_content.RootDirectory)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime,
        };
        _watcher.Changed += HandleChanged;
        _watcher.Created += HandleChanged;
        _watcher.Renamed += HandleRenamed;
        _watcher.EnableRaisingEvents = true;
        StartBuilder();
    }

    public void BeforeUpdate(in GameTime t)
    {
    }

    public void Update(in GameTime t)
    {
        CollectSettled();
        foreach (string path in _ready)
        {
            _content.NotifyChanged(path);
        }
    }

    public void AfterUpdate(in GameTime t)
    {
    }

    public void Dispose()
    {
        _builder?.Dispose();
        _watcher?.Dispose();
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

    private void StartBuilder()
    {
        ContentBuildManifest? manifest = ContentBuildManifest.Find(_content.RootDirectory);
        if (manifest is null)
        {
            return;
        }

        foreach (ContentBuildFolder folder in manifest.Folders)
        {
            if (!folder.Engine)
            {
                _ = _schemas?.WriteInBackground(folder.Source);
            }
        }

        string manifestPath = Path.Combine(_content.RootDirectory, ContentBuildManifest.FileName);
        _builder = ContentBuildProcess.Start(manifest, manifestPath);
    }

    /// <summary>
    /// Moves the files that are due and can be opened into the ready list. A file gone since it changed, such as the temporary
    /// file of a save through a rename, is forgotten; one another program still holds waits <see cref="HeldTime"/>, as every
    /// failed open throws, and a debugger stops the whole game on each exception.
    /// </summary>
    private void CollectSettled()
    {
        _ready.Clear();
        _due.Clear();
        long now = Stopwatch.GetTimestamp();
        lock (_pending)
        {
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
    }

    private void HandleChanged(object sender, FileSystemEventArgs e)
    {
        Record(e.FullPath);
    }

    private void HandleRenamed(object sender, RenamedEventArgs e)
    {
        Record(e.FullPath);
    }

    /// <summary>Notes a write from the watcher's thread; folders and the builder's lock, which it keeps open while it runs, are skipped.</summary>
    private void Record(string path)
    {
        string name = Path.GetFileName(path);
        if (name == ContentBuildManifest.LockFileName || Directory.Exists(path))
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
