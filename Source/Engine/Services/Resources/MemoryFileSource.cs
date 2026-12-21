using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Enumeration;
using System.Text;
using System.Threading;

namespace Straylight.Engine.Services.Resources;

/// <summary>
/// Files held in memory, for tests and tools: added by hand, changed by hand as if saved by another program, and written through the
/// Resource Manager when writable. A written file is there once its stream closes.
/// </summary>
public sealed class MemoryFileSource : IFileSource
{
    private readonly string _name;
    private readonly bool _canWrite;
    private readonly Lock _lock;
    private readonly Dictionary<string, byte[]> _files;
    private readonly List<string> _changed;

    public MemoryFileSource(string name, bool writable = true)
    {
        _name = name;
        _canWrite = writable;
        _lock = new Lock();
        _files = new Dictionary<string, byte[]>(ResourcePath.Comparer);
        _changed = new List<string>();
    }

    public string Name => _name;

    public bool CanWrite => _canWrite;

    public void Add(string path, string text)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        Add(path, bytes);
    }

    public void Add(string path, byte[] bytes)
    {
        string normal = ResourcePath.Normalize(path);
        lock (_lock)
        {
            _files[normal] = bytes;
        }
    }

    /// <summary>Changes a file as another program saving it would, so the next frame tells of it.</summary>
    public void Change(string path, string text)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        Change(path, bytes);
    }

    /// <summary>Changes a file as another program saving it would, so the next frame tells of it.</summary>
    public void Change(string path, byte[] bytes)
    {
        string normal = ResourcePath.Normalize(path);
        lock (_lock)
        {
            _files[normal] = bytes;
            _changed.Add(normal);
        }
    }

    public bool Exists(string path)
    {
        lock (_lock)
        {
            return _files.ContainsKey(path);
        }
    }

    public Stream OpenRead(string path)
    {
        byte[]? bytes;
        lock (_lock)
        {
            _files.TryGetValue(path, out bytes);
        }

        if (bytes is null)
        {
            throw new FileNotFoundException(path + " is not in " + _name + ".", path);
        }

        return new MemoryStream(bytes, false);
    }

    public void List(string folder, string pattern, List<string> paths)
    {
        lock (_lock)
        {
            foreach (string path in _files.Keys)
            {
                if (!IsUnder(path, folder))
                {
                    continue;
                }

                ReadOnlySpan<char> name = GetName(path);
                if (FileSystemName.MatchesSimpleExpression(pattern, name, true))
                {
                    paths.Add(path);
                }
            }
        }
    }

    public Stream OpenWrite(string path)
    {
        RefuseUnlessWritable();
        return new WrittenFile(this, path);
    }

    public void CloseWrite(Stream file, bool whole)
    {
        WrittenFile? written = file as WrittenFile;
        if (written is null || !written.IsFrom(this))
        {
            throw new ArgumentException("The stream is not one this source's OpenWrite gave.", nameof(file));
        }

        written.Close(whole);
    }

    public void CreateFolder(string path)
    {
        RefuseUnlessWritable();
    }

    public void Delete(string path)
    {
        RefuseUnlessWritable();
        lock (_lock)
        {
            if (_files.Remove(path))
            {
                return;
            }

            List<string> under = FindUnder(path);
            for (int index = 0; index < under.Count; index++)
            {
                _files.Remove(under[index]);
            }
        }
    }

    public void Move(string path, string newPath)
    {
        RefuseUnlessWritable();
        lock (_lock)
        {
            byte[]? bytes;
            if (_files.Remove(path, out bytes))
            {
                _files[newPath] = bytes;
                return;
            }

            List<string> under = FindUnder(path);
            for (int index = 0; index < under.Count; index++)
            {
                string old = under[index];
                byte[] moved = _files[old];
                _files.Remove(old);
                string renamed = string.Concat(newPath, old.AsSpan(path.Length));
                _files[renamed] = moved;
            }
        }
    }

    public string? GetFullPath(string path)
    {
        return null;
    }

    public void CollectChanges(List<string> changed)
    {
        lock (_lock)
        {
            changed.AddRange(_changed);
            _changed.Clear();
        }
    }

    private static bool IsUnder(string path, string folder)
    {
        if (folder.Length == 0)
        {
            return true;
        }

        StringComparison comparison = StringComparison.Ordinal;
        if (OperatingSystem.IsWindows())
        {
            comparison = StringComparison.OrdinalIgnoreCase;
        }

        return path.Length > folder.Length && path[folder.Length] == '/' && path.StartsWith(folder, comparison);
    }

    private static ReadOnlySpan<char> GetName(string path)
    {
        int slash = path.LastIndexOf('/');
        return path.AsSpan(slash + 1);
    }

    private List<string> FindUnder(string folder)
    {
        List<string> under = new List<string>();
        foreach (string path in _files.Keys)
        {
            if (IsUnder(path, folder))
            {
                under.Add(path);
            }
        }

        return under;
    }

    private void RefuseUnlessWritable()
    {
        if (!_canWrite)
        {
            throw new UnauthorizedAccessException(_name + " can't be written to.");
        }
    }

    private void Commit(string path, byte[] bytes)
    {
        lock (_lock)
        {
            _files[path] = bytes;
        }
    }

    /// <summary>A file being written, there for readers once closed whole.</summary>
    private sealed class WrittenFile : MemoryStream
    {
        private readonly MemoryFileSource _source;
        private readonly string _path;

        public WrittenFile(MemoryFileSource source, string path)
        {
            _source = source;
            _path = path;
        }

        public bool IsFrom(MemoryFileSource source)
        {
            return ReferenceEquals(_source, source);
        }

        public void Close(bool whole)
        {
            if (whole)
            {
                byte[] bytes = ToArray();
                _source.Commit(_path, bytes);
            }

            Dispose();
        }
    }
}
