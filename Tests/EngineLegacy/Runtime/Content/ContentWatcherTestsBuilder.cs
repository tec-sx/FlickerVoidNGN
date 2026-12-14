using System.Diagnostics;
using System.Runtime.ExceptionServices;

using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Loop;

namespace FlickerVoid.EngineLegacy.Runtime.Tests.Content;

/// <summary>
/// Builds the content watcher under test over a content manager on a new temporary folder, records the files the manager
/// reports as changed and the exceptions thrown while the watcher updates, and deletes the folder when disposed.
/// </summary>
internal sealed class ContentWatcherTestsBuilder : IDisposable
{
    private readonly ContentManagerTestsBuilder _content = new();
    private readonly List<string> _changed = [];
    private ContentWatcher? _watcher;
    private int _updatingThread;

    public IReadOnlyList<string> Changed => _changed;

    /// <summary>Exceptions thrown while the watcher updated, caught or not: a debugger stops the whole game on each one.</summary>
    public int Exceptions { get; private set; }

    public ContentWatcherTestsBuilder WithFile(string path, string text)
    {
        _content.WithFile(path, text);
        return this;
    }

    public ContentWatcher Build()
    {
        ContentManager content = _content.Build();
        content.Changed += _changed.Add;
        _watcher = new ContentWatcher(content);
        _watcher.Initialize();
        AppDomain.CurrentDomain.FirstChanceException += CountException;
        return _watcher;
    }

    /// <summary>The full path the watcher reports for a content path, with the platform's separators.</summary>
    public string FullPath(string path) => Path.GetFullPath(path, _content.RootDirectory);

    public void WriteFile(string path, string text)
    {
        _content.WithFile(path, text);
    }

    public void ReplaceFile(string source, string destination)
    {
        string sourcePath = FullPath(source);
        string destinationPath = FullPath(destination);
        File.Move(sourcePath, destinationPath, overwrite: true);
    }

    /// <summary>Keeps a content file open with no sharing until the stream is disposed, as a program that holds a file does.</summary>
    public FileStream HoldFile(string path)
    {
        string fullPath = FullPath(path);
        return new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.None);
    }

    /// <summary>Takes the lock a watching builder keeps in the content folder while it runs, as the builder takes it.</summary>
    public FileStream HoldBuildersLock()
    {
        string path = FullPath(ContentBuildManifest.LockFileName);
        return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
    }

    /// <summary>Updates the watcher as a game would each frame until it reports a change or the time is up.</summary>
    public IReadOnlyList<string> UpdateUntilChanged(TimeSpan limit)
    {
        Stopwatch elapsed = Stopwatch.StartNew();
        while (_changed.Count == 0 && elapsed.Elapsed < limit)
        {
            UpdateOnce();
        }

        return _changed;
    }

    /// <summary>Updates the watcher each frame for the given time.</summary>
    public IReadOnlyList<string> UpdateFor(TimeSpan duration)
    {
        Stopwatch elapsed = Stopwatch.StartNew();
        while (elapsed.Elapsed < duration)
        {
            UpdateOnce();
        }

        return _changed;
    }

    public void Dispose()
    {
        AppDomain.CurrentDomain.FirstChanceException -= CountException;
        _watcher?.Dispose();
        _content.Dispose();
    }

    private void UpdateOnce()
    {
        GameTime frame = new(TimeSpan.FromMilliseconds(16), TimeSpan.Zero, 0);
        _updatingThread = Environment.CurrentManagedThreadId;
        _watcher!.Update(in frame);
        _updatingThread = 0;
        Thread.Sleep(5);
    }

    /// <summary>Counts exceptions thrown on the thread that updates the watcher while it does; other tests' threads never match.</summary>
    private void CountException(object? sender, FirstChanceExceptionEventArgs args)
    {
        if (Environment.CurrentManagedThreadId == _updatingThread)
        {
            Exceptions++;
        }
    }
}
