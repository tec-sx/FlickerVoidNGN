using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace Straylight.Engine.Services.Resources;

/// <summary>
/// Files in a folder on disk. When it watches, it reports files saved by other programs, such as an editor or the builder, once
/// their writes settle; files it wrote itself are not reported back, as the Resource Manager already told of them.
/// </summary>
public sealed class FolderSource : IFileSource, IDisposable
{
    /// <summary>The folder's full path.</summary>
    public readonly string Root;

    private readonly string _root;
    private readonly FolderWatcher? _watcher;
    private readonly Lock _lock;

    // Files this source wrote, by full path, with the write time they had when closed, so the watcher's echo of them is dropped.
    private readonly Dictionary<string, DateTime> _written;
    private readonly List<string> _saved;

    public FolderSource(string root, bool watch = false)
    {
        _root = Path.GetFullPath(root);
        Root = _root;
        _lock = new Lock();
        _written = new Dictionary<string, DateTime>(StringComparer.Ordinal);
        _saved = new List<string>();
        Directory.CreateDirectory(_root);
        if (watch)
        {
            _watcher = new FolderWatcher(_root);
        }
    }

    public string Name => _root;

    public bool CanWrite => true;

    public bool Exists(string path)
    {
        string full = ToFull(path);
        return File.Exists(full);
    }

    public Stream OpenRead(string path)
    {
        string full = ToFull(path);
        return new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.SequentialScan);
    }

    public void List(string folder, string pattern, List<string> paths)
    {
        string full = ToFull(folder);
        if (!Directory.Exists(full))
        {
            return;
        }

        IEnumerable<string> files = Directory.EnumerateFiles(full, pattern, SearchOption.AllDirectories);
        foreach (string file in files)
        {
            string relative = ToRelative(file);
            paths.Add(relative);
        }
    }

    public Stream OpenWrite(string path)
    {
        string full = ToFull(path);
        string? folder = Path.GetDirectoryName(full);
        if (folder is not null)
        {
            Directory.CreateDirectory(folder);
        }

        return new WrittenFile(this, full);
    }

    public void CreateFolder(string path)
    {
        string full = ToFull(path);
        Directory.CreateDirectory(full);
    }

    public void Delete(string path)
    {
        string full = ToFull(path);
        if (File.Exists(full))
        {
            File.Delete(full);
            return;
        }

        if (Directory.Exists(full))
        {
            Directory.Delete(full, true);
        }
    }

    public void Move(string path, string newPath)
    {
        string full = ToFull(path);
        string newFull = ToFull(newPath);
        string? folder = Path.GetDirectoryName(newFull);
        if (folder is not null)
        {
            Directory.CreateDirectory(folder);
        }

        if (File.Exists(full))
        {
            File.Move(full, newFull);
            Remember(newFull);
            return;
        }

        Directory.Move(full, newFull);
    }

    public string? GetFullPath(string path)
    {
        return ToFull(path);
    }

    public void CollectChanges(List<string> changed)
    {
        if (_watcher is null)
        {
            return;
        }

        _saved.Clear();
        _watcher.Collect(_saved);
        for (int index = 0; index < _saved.Count; index++)
        {
            string full = _saved[index];
            if (IsOwnWrite(full))
            {
                continue;
            }

            string relative = ToRelative(full);
            changed.Add(relative);
        }
    }

    public void Dispose()
    {
        _watcher?.Dispose();
    }

    private string ToFull(string path)
    {
        if (path.Length == 0)
        {
            return _root;
        }

        if (Path.DirectorySeparatorChar != '/')
        {
            path = path.Replace('/', Path.DirectorySeparatorChar);
        }

        return Path.Combine(_root, path);
    }

    private string ToRelative(string full)
    {
        string relative = Path.GetRelativePath(_root, full);
        if (Path.DirectorySeparatorChar != '/')
        {
            relative = relative.Replace(Path.DirectorySeparatorChar, '/');
        }

        return relative;
    }

    /// <summary>Notes a file this source has just written, as it is on disk now.</summary>
    private void Remember(string full)
    {
        if (_watcher is null)
        {
            return;
        }

        DateTime written = File.GetLastWriteTimeUtc(full);
        lock (_lock)
        {
            _written[full] = written;
        }
    }

    /// <summary>True when the watcher saw this source's own write, and the file has not been written since.</summary>
    private bool IsOwnWrite(string full)
    {
        DateTime written;
        lock (_lock)
        {
            if (!_written.Remove(full, out written))
            {
                return false;
            }
        }

        DateTime now = File.GetLastWriteTimeUtc(full);
        return now == written;
    }

    /// <summary>A file being written; once closed, the source remembers it so the watcher's echo of the write is dropped.</summary>
    private sealed class WrittenFile : FileStream
    {
        private readonly FolderSource _source;
        private readonly string _full;

        public WrittenFile(FolderSource source, string full)
            : base(full, FileMode.Create, FileAccess.Write, FileShare.Read)
        {
            _source = source;
            _full = full;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                _source.Remember(_full);
            }
        }
    }
}
