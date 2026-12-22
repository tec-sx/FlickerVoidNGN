using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json.Serialization.Metadata;
using System.Threading;

using Microsoft.Extensions.Logging;

using Straylight.Engine.Services.Common;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Memory;

namespace Straylight.Engine.Services.Resources;

/// <summary>
/// Every file the engine and the game read or write, through one set of relative paths over its sources (a later source wins), each
/// object kept once by path. A change, from a write here or a file saved on disk, is told at the start of the next frame: the kept
/// object is dropped and <see cref="Changed"/> raised on the main thread, where the part that declared the file's kind, which owns
/// what its loader makes, reads it again or frees the old one. Loading may happen on any thread.
/// </summary>
public sealed class ResourceManager : IDisposable
{
    private readonly LogCategory _log;
    private readonly MemoryManager _memory;
    private readonly Lock _lock;
    private readonly MainThread _thread = MainThread.Here();
    private readonly Dictionary<string, object> _loaded;
    private readonly Dictionary<string, PendingLoad> _loading;

    // Goes up under the lock with every delivery of changes, so a load that read across one keeps nothing that may be old.
    private int _deliveries;
    private readonly Dictionary<string, Registration> _kinds;
    private readonly Dictionary<string, Registration>.AlternateLookup<ReadOnlySpan<char>> _kindsBySpan;
    private readonly List<string> _queued;
    private readonly List<string> _delivering;
    private readonly HashSet<string> _delivered;
    private IFileSource[] _sources;
    private long _bytesRead;

    public ResourceManager(ResourceOptions options, LogCategory log, MemoryManager memory)
    {
        _log = log;
        _memory = memory;
        _lock = new Lock();
        _loaded = new Dictionary<string, object>(ResourcePath.Comparer);
        _loading = new Dictionary<string, PendingLoad>(ResourcePath.Comparer);
        _kinds = new Dictionary<string, Registration>(StringComparer.OrdinalIgnoreCase);
        _kindsBySpan = _kinds.GetAlternateLookup<ReadOnlySpan<char>>();
        _queued = new List<string>();
        _delivering = new List<string>();
        _delivered = new HashSet<string>(ResourcePath.Comparer);
        _sources = (IFileSource[])options.Sources.Clone();
    }

    /// <summary>Where files come from, the last winning.</summary>
    public ReadOnlySpan<IFileSource> Sources
    {
        get
        {
            return _sources;
        }
    }

    /// <summary>A file changed, by its relative path; raised at the start of a frame, after the kept object was dropped.</summary>
    public event Action<string>? Changed;

    /// <summary>Adds a source over the others, such as a project's folder once it is opened.</summary>
    public void Mount(IFileSource source)
    {
        lock (_lock)
        {
            IFileSource[] sources = new IFileSource[_sources.Length + 1];
            Array.Copy(_sources, sources, _sources.Length);
            sources[_sources.Length] = source;
            _sources = sources;
        }
    }

    /// <summary>Declares a kind of file by its extensions; an extension can belong to one kind only.</summary>
    public void Register<T>(ResourceType<T> type)
        where T : class
    {
        Registration registration = new Registration(type.Name, type);
        lock (_lock)
        {
            foreach (string extension in type.Extensions)
            {
                Registration? taken;
                if (_kinds.TryGetValue(extension, out taken))
                {
                    throw new InvalidOperationException(extension + " files are " + taken.Name + " files already.");
                }

                _kinds.Add(extension, registration);
            }
        }
    }

    /// <summary>The object of a file of a registered kind, read the first time and kept; throws <see cref="ResourceException"/>.</summary>
    public T Load<T>(string path)
        where T : class
    {
        string normal = ResourcePath.Normalize(path);
        string? problem;
        T? resource = LoadRegistered<T>(normal, out problem);
        if (resource is null)
        {
            throw new ResourceException(normal, problem!, null);
        }

        return resource;
    }

    /// <summary>The object of a JSON file of no registered kind, such as a settings file, read the first time and kept.</summary>
    public T Load<T>(string path, JsonTypeInfo<T> typeInfo)
        where T : class
    {
        string normal = ResourcePath.Normalize(path);
        string? problem;
        T? kept = FindLoaded<T>(normal, out problem);
        if (kept is not null)
        {
            return kept;
        }

        if (problem is not null)
        {
            throw new ResourceException(normal, problem, null);
        }

        int deliveries = Volatile.Read(ref _deliveries);
        IFileSource? source = FindSource(normal);
        if (source is null)
        {
            throw new ResourceException(normal, normal + ": no such file.", null);
        }

        Stream file = OpenFile(source, normal);
        T resource;
        try
        {
            resource = JsonFiles.Read(file, typeInfo, normal);
        }
        finally
        {
            file.Dispose();
        }

        return Keep(normal, resource, deliveries);
    }

    /// <summary>As <see cref="Load{T}(string)"/>, but a missing, broken or wrong file gives its problem instead of throwing.</summary>
    public bool TryLoad<T>(string path, out T? resource, out string? problem)
        where T : class
    {
        string normal = ResourcePath.Normalize(path);
        try
        {
            resource = LoadRegistered<T>(normal, out problem);
        }
        catch (ResourceException exception)
        {
            resource = null;
            problem = exception.Message;
        }

        return resource is not null;
    }

    /// <summary>
    /// Forgets the kept object of a file and disposes it when it is disposable (a mesh's buffers, a clip's samples), so the next load
    /// reads the file again.
    /// </summary>
    public bool Unload(string path)
    {
        string normal = ResourcePath.Normalize(path);
        object? kept;
        lock (_lock)
        {
            if (!_loaded.Remove(normal, out kept))
            {
                return false;
            }
        }

        IDisposable? disposable = kept as IDisposable;
        if (disposable != null)
        {
            disposable.Dispose();
        }

        return true;
    }

    /// <summary>
    /// Forgets the kept object of a file without disposing it, but only while it is this one: what an object read from a file calls
    /// as it is disposed, so the next load reads the file again.
    /// </summary>
    public bool Forget(string path, object resource)
    {
        string normal = ResourcePath.Normalize(path);
        lock (_lock)
        {
            object? kept;
            if (!_loaded.TryGetValue(normal, out kept) || !ReferenceEquals(kept, resource))
            {
                return false;
            }

            _loaded.Remove(normal);
        }

        return true;
    }

    public bool Exists(string path)
    {
        string normal = ResourcePath.Normalize(path);
        IFileSource? source = FindSource(normal);
        return source is not null;
    }

    /// <summary>The file's bytes as a stream from the source that wins; the caller disposes it.</summary>
    public Stream Open(string path)
    {
        string normal = ResourcePath.Normalize(path);
        IFileSource source = FindSourceOrThrow(normal);
        return OpenFile(source, normal);
    }

    public byte[] ReadBytes(string path)
    {
        string normal = ResourcePath.Normalize(path);
        IFileSource source = FindSourceOrThrow(normal);
        Stream file = OpenFile(source, normal);
        try
        {
            if (file.CanSeek)
            {
                byte[] bytes = new byte[file.Length];
                file.ReadExactly(bytes);
                return bytes;
            }

            MemoryStream copy = new MemoryStream();
            file.CopyTo(copy);
            return copy.ToArray();
        }
        finally
        {
            file.Dispose();
        }
    }

    /// <summary>A UTF-8 text file, without the byte order mark some editors write.</summary>
    public string ReadText(string path)
    {
        byte[] bytes = ReadBytes(path);
        ReadOnlySpan<byte> text = bytes;
        if (text.Length >= 3 && text[0] == 0xEF && text[1] == 0xBB && text[2] == 0xBF)
        {
            text = text.Slice(3);
        }

        return Encoding.UTF8.GetString(text);
    }

    /// <summary>A whole file read into native memory the collector never sees, for sounds, textures and large data; the caller frees it.</summary>
    public NativeBuffer<byte> ReadNative(string path, MemoryTagType tag)
    {
        string normal = ResourcePath.Normalize(path);
        IFileSource source = FindSourceOrThrow(normal);
        Stream file = OpenFile(source, normal);
        try
        {
            return ReadNative(file, normal, tag);
        }
        finally
        {
            file.Dispose();
        }
    }

    /// <summary>The rest of an opened file read into native memory, as a kind's loader reads a large file it was handed; the caller frees it.</summary>
    public NativeBuffer<byte> ReadNative(Stream file, string path, MemoryTagType tag)
    {
        Stream whole = file;
        MemoryStream? copy = null;
        if (!file.CanSeek)
        {
            copy = new MemoryStream();
            file.CopyTo(copy);
            copy.Position = 0;
            whole = copy;
        }

        try
        {
            long length = whole.Length - whole.Position;
            if (length > int.MaxValue)
            {
                throw new ResourceException(path, path + ": a file larger than 2 GB can't be read whole.", null);
            }

            NativeBuffer<byte> buffer = _memory.AllocateUncleared<byte>((int)length, tag);
            try
            {
                whole.ReadExactly(buffer.AsSpan());
            }
            catch (IOException exception)
            {
                _memory.Free(ref buffer);
                throw new ResourceException(path, path + ": " + exception.Message, exception);
            }

            return buffer;
        }
        finally
        {
            if (copy != null)
            {
                copy.Dispose();
            }
        }
    }

    /// <summary>The paths of the files under the folder, in its subfolders too, that match the pattern (such as "*.slmood"), sorted, each once.</summary>
    public string[] List(string folder, string pattern = "*")
    {
        string normal = ResourcePath.Normalize(folder);
        IFileSource[] sources = _sources;
        List<string> paths = new List<string>();
        for (int index = 0; index < sources.Length; index++)
        {
            sources[index].List(normal, pattern, paths);
        }

        paths.Sort(ResourcePath.Comparer);
        int kept = 0;
        for (int index = 0; index < paths.Count; index++)
        {
            if (kept > 0 && ResourcePath.Comparer.Equals(paths[kept - 1], paths[index]))
            {
                continue;
            }

            paths[kept] = paths[index];
            kept++;
        }

        paths.RemoveRange(kept, paths.Count - kept);
        return paths.ToArray();
    }

    /// <summary>
    /// Writes a whole file into the last writable source; the change is told at the next frame. The file is replaced in one step
    /// once it is written whole; when the write throws, it is as it was.
    /// </summary>
    public void Write(string path, ReadOnlySpan<byte> bytes)
    {
        string normal = ResourcePath.Normalize(path);
        IFileSource source = FindWritable(normal);
        Stream file = source.OpenWrite(normal);
        bool whole = false;
        try
        {
            file.Write(bytes);
            whole = true;
        }
        finally
        {
            source.CloseWrite(file, whole);
        }

        NotifyChanged(normal);
    }

    /// <summary>Writes a UTF-8 text file, as <see cref="Write(string, ReadOnlySpan{byte})"/> does.</summary>
    public void WriteText(string path, string text)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        Write(path, bytes);
    }

    /// <summary>
    /// Writes an object through its kind's loader, into the last writable source; the change is told at the next frame. When the
    /// loader throws half way, the file is as it was.
    /// </summary>
    public void Save<T>(string path, T resource)
        where T : class
    {
        string normal = ResourcePath.Normalize(path);
        string? problem;
        ResourceType<T>? type = FindType<T>(normal, out problem);
        if (type is null)
        {
            throw new ResourceException(normal, problem!, null);
        }

        if (!type.Loader.CanSave)
        {
            throw new ResourceException(normal, normal + ": " + type.Name + " files can't be written.", null);
        }

        IFileSource source = FindWritable(normal);
        Stream file = source.OpenWrite(normal);
        bool whole = false;
        try
        {
            type.Loader.Save(resource, file);
            whole = true;
        }
        finally
        {
            source.CloseWrite(file, whole);
        }

        NotifyChanged(normal);
    }

    // A watched folder whose watcher lost changes has told of every file written since about its last collection instead.
    private void TellLostChanges(IFileSource source)
    {
        FolderSource? folder = source as FolderSource;
        if (folder is null)
        {
            return;
        }

        int lost = folder.TakeLostChanges();
        if (lost > 0)
        {
            _log.Write(LogLevel.Warning, "The watcher of " + folder.Root + " lost changes in a burst of writes, so every file written there since about the last frame is taken as changed.");
        }
    }

    public void CreateFolder(string path)
    {
        string normal = ResourcePath.Normalize(path);
        IFileSource source = FindWritable(normal);
        source.CreateFolder(normal);
    }

    /// <summary>Deletes a file or a whole folder from the last writable source that has it, telling of each file at the next frame.</summary>
    public void Delete(string path)
    {
        string normal = ResourcePath.Normalize(path);
        List<string> affected = new List<string>();
        IFileSource source = FindWritableHolding(normal, affected);
        source.Delete(normal);
        for (int index = 0; index < affected.Count; index++)
        {
            NotifyChanged(affected[index]);
        }
    }

    /// <summary>Moves or renames a file or a whole folder in the last writable source that has it, telling of the old paths, then the new.</summary>
    public void Move(string path, string newPath)
    {
        string normal = ResourcePath.Normalize(path);
        string newNormal = ResourcePath.Normalize(newPath);
        List<string> affected = new List<string>();
        IFileSource source = FindWritableHolding(normal, affected);
        source.Move(normal, newNormal);
        int count = affected.Count;
        for (int index = 0; index < count; index++)
        {
            NotifyChanged(affected[index]);
        }

        for (int index = 0; index < count; index++)
        {
            string moved = string.Concat(newNormal, affected[index].AsSpan(normal.Length));
            NotifyChanged(moved);
        }
    }

    /// <summary>Where the file is on disk, for programs outside the engine; null when it is in no folder.</summary>
    public string? GetFullPath(string path)
    {
        string normal = ResourcePath.Normalize(path);
        IFileSource? source = FindSource(normal);
        if (source is null)
        {
            return null;
        }

        return source.GetFullPath(normal);
    }

    /// <summary>Tells of a file changed by something else, such as the builder; told at the next frame. Any thread.</summary>
    public void NotifyChanged(string path)
    {
        string normal = ResourcePath.Normalize(path);
        lock (_lock)
        {
            _queued.Add(normal);
        }
    }

    /// <summary>At the start of a frame, on the main thread: drops the kept objects of changed files and raises <see cref="Changed"/> for each, once.</summary>
    public void DeliverChanges()
    {
        _thread.Assert();
        _delivering.Clear();
        _delivered.Clear();
        lock (_lock)
        {
            _delivering.AddRange(_queued);
            _queued.Clear();
        }

        IFileSource[] sources = _sources;
        for (int index = 0; index < sources.Length; index++)
        {
            sources[index].CollectChanges(_delivering);
            TellLostChanges(sources[index]);
        }

        if (_delivering.Count == 0)
        {
            return;
        }

        lock (_lock)
        {
            _deliveries++;
            for (int index = 0; index < _delivering.Count; index++)
            {
                _loaded.Remove(_delivering[index]);
            }
        }

        Action<string>? changed = Changed;
        for (int index = 0; index < _delivering.Count; index++)
        {
            string path = _delivering[index];
            if (!_delivered.Add(path))
            {
                continue;
            }

            if (_log.IsOn(LogLevel.Debug))
            {
                LogChanged(path);
            }

            changed?.Invoke(path);
        }
    }

    public void GetStatistics(ref ResourceStatistics statistics)
    {
        lock (_lock)
        {
            statistics.Loaded = _loaded.Count;
            statistics.PendingChanges = _queued.Count;
        }

        statistics.Bytes = Interlocked.Read(ref _bytesRead);
        statistics.Sources = _sources.Length;
    }

    /// <summary>Stops watching folders; kept objects stay with the parts that declared their kinds.</summary>
    public void Dispose()
    {
        IFileSource[] sources = _sources;
        for (int index = 0; index < sources.Length; index++)
        {
            IDisposable? disposable = sources[index] as IDisposable;
            disposable?.Dispose();
        }

        lock (_lock)
        {
            _loaded.Clear();
        }
    }

    private void LogChanged(string path)
    {
        Span<char> buffer = stackalloc char[256];
        LogText text = new LogText(buffer);
        text.Append(path);
        text.Append(" changed.");
        _log.Write(LogLevel.Debug, text.AsSpan());
    }

    // One thread reads a file at a time: a second thread that asks for it meanwhile waits and takes the first one's object, so the
    // file's memory is made once. A file that names itself through the files its loader loads is a problem, not a wait for ever.
    private T? LoadRegistered<T>(string normal, out string? problem)
        where T : class
    {
        ResourceType<T>? type = null;
        PendingLoad? mine = null;
        int thread = Environment.CurrentManagedThreadId;
        while (mine is null)
        {
            T? kept = FindLoaded<T>(normal, out problem);
            if (kept is not null || problem is not null)
            {
                return kept;
            }

            if (type is null)
            {
                type = FindType<T>(normal, out problem);
                if (type is null)
                {
                    return null;
                }
            }

            PendingLoad? other = null;
            lock (_lock)
            {
                if (_loaded.ContainsKey(normal))
                {
                    continue;
                }

                if (!_loading.TryGetValue(normal, out other))
                {
                    mine = new PendingLoad(thread);
                    _loading.Add(normal, mine);
                }
            }

            if (other is not null)
            {
                if (other.Thread == thread)
                {
                    problem = normal + ": the files it names come back to it.";
                    return null;
                }

                other.Wait();
            }
        }

        try
        {
            int deliveries = Volatile.Read(ref _deliveries);
            IFileSource? source = FindSource(normal);
            if (source is null)
            {
                problem = normal + ": no such file.";
                return null;
            }

            Stream file = OpenFile(source, normal);
            T resource;
            try
            {
                resource = type!.Loader.Load(file, normal);
            }
            catch (Exception exception) when (IsFilesProblem(exception))
            {
                throw new ResourceException(normal, normal + ": " + exception.Message, exception);
            }
            finally
            {
                file.Dispose();
            }

            problem = null;
            return Keep(normal, resource, deliveries);
        }
        finally
        {
            lock (_lock)
            {
                _loading.Remove(normal);
            }

            mine.Finish();
        }
    }

    // Whatever a loader throws on a file is the file's problem (a damaged header makes a loader overflow, index past an array or
    // ask a library for nonsense), but for memory running out, which is the program's, and a problem already named with its path.
    private static bool IsFilesProblem(Exception exception)
    {
        if (exception is ResourceException || exception is OutOfMemoryException)
        {
            return false;
        }

        return true;
    }

    /// <summary>The kept object of the path; a kept object of another type is a problem.</summary>
    private T? FindLoaded<T>(string normal, out string? problem)
        where T : class
    {
        problem = null;
        object? found;
        lock (_lock)
        {
            if (!_loaded.TryGetValue(normal, out found))
            {
                return null;
            }
        }

        T? typed = found as T;
        if (typed is null)
        {
            problem = normal + ": kept as another type, not " + typeof(T).Name + ".";
        }

        return typed;
    }

    /// <summary>
    /// Keeps what a load read, unless another thread kept one first, which wins, or changes were delivered while it read: then only
    /// its caller has it, and the next load reads anew.
    /// </summary>
    private T Keep<T>(string normal, T resource, int deliveries)
        where T : class
    {
        lock (_lock)
        {
            if (_deliveries != deliveries)
            {
                return resource;
            }

            object? found;
            if (_loaded.TryGetValue(normal, out found))
            {
                T? typed = found as T;
                if (typed is not null)
                {
                    return typed;
                }
            }

            _loaded[normal] = resource;
        }

        return resource;
    }

    /// <summary>The kind of the file by its extension: "Walk.slclip.bin" tries ".slclip.bin", then ".bin".</summary>
    private ResourceType<T>? FindType<T>(string normal, out string? problem)
        where T : class
    {
        Registration? registration = null;
        int slash = normal.LastIndexOf('/');
        ReadOnlySpan<char> name = normal.AsSpan(slash + 1);
        lock (_lock)
        {
            for (int index = 0; index < name.Length; index++)
            {
                if (name[index] != '.')
                {
                    continue;
                }

                ReadOnlySpan<char> extension = name.Slice(index);
                if (_kindsBySpan.TryGetValue(extension, out registration))
                {
                    break;
                }
            }
        }

        if (registration is null)
        {
            problem = normal + ": no kind of file is registered for its extension.";
            return null;
        }

        ResourceType<T>? type = registration.Type as ResourceType<T>;
        if (type is null)
        {
            problem = normal + ": a " + registration.Name + " file, not " + typeof(T).Name + ".";
            return null;
        }

        problem = null;
        return type;
    }

    /// <summary>The last source that has the file.</summary>
    private IFileSource? FindSource(string normal)
    {
        IFileSource[] sources = _sources;
        for (int index = sources.Length - 1; index >= 0; index--)
        {
            if (sources[index].Exists(normal))
            {
                return sources[index];
            }
        }

        return null;
    }

    private IFileSource FindSourceOrThrow(string normal)
    {
        IFileSource? source = FindSource(normal);
        if (source is null)
        {
            throw new ResourceException(normal, normal + ": no such file.", null);
        }

        return source;
    }

    private IFileSource FindWritable(string normal)
    {
        IFileSource[] sources = _sources;
        for (int index = sources.Length - 1; index >= 0; index--)
        {
            if (sources[index].CanWrite)
            {
                return sources[index];
            }
        }

        throw new ResourceException(normal, normal + ": no source can be written to.", null);
    }

    /// <summary>The last writable source holding the file or folder, with the files affected.</summary>
    private IFileSource FindWritableHolding(string normal, List<string> affected)
    {
        IFileSource[] sources = _sources;
        for (int index = sources.Length - 1; index >= 0; index--)
        {
            IFileSource source = sources[index];
            if (!source.CanWrite)
            {
                continue;
            }

            if (source.Exists(normal))
            {
                affected.Add(normal);
                return source;
            }

            source.List(normal, "*", affected);
            if (affected.Count > 0)
            {
                affected.Sort(ResourcePath.Comparer);
                return source;
            }
        }

        throw new ResourceException(normal, normal + ": in no source that can be written to.", null);
    }

    private Stream OpenFile(IFileSource source, string normal)
    {
        Stream file;
        try
        {
            file = source.OpenRead(normal);
        }
        catch (IOException exception)
        {
            throw new ResourceException(normal, normal + ": " + exception.Message, exception);
        }
        catch (UnauthorizedAccessException exception)
        {
            throw new ResourceException(normal, normal + ": " + exception.Message, exception);
        }

        if (file.CanSeek)
        {
            Interlocked.Add(ref _bytesRead, file.Length);
        }

        return file;
    }

    /// <summary>A file being read, with the thread that reads it, which the threads that ask for it meanwhile wait for.</summary>
    private sealed class PendingLoad
    {
        public readonly int Thread;
        private bool _finished;

        public PendingLoad(int thread)
        {
            Thread = thread;
        }

        public void Wait()
        {
            lock (this)
            {
                while (!_finished)
                {
                    Monitor.Wait(this);
                }
            }
        }

        public void Finish()
        {
            lock (this)
            {
                _finished = true;
                Monitor.PulseAll(this);
            }
        }
    }

    /// <summary>A registered kind with its name, so a file of another type can say what it is.</summary>
    private sealed class Registration
    {
        public readonly string Name;
        public readonly object Type;

        public Registration(string name, object type)
        {
            Name = name;
            Type = type;
        }
    }
}
