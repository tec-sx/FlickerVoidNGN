using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;

using Microsoft.Extensions.Logging;
using Silk.NET.Vulkan;

using Straylight.Engine.Managers.Graphics.Vulkan;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;

using VkPipelineCache = Silk.NET.Vulkan.PipelineCache;

namespace Straylight.Engine.Managers.Graphics.Pipelines;

/// <summary>
/// The device's one pipeline cache: what the driver compiled for every pipeline made, read from the driver's file when the device
/// opens and written back once new pipelines have been made and none for <see cref="SettleSeconds"/>, and as the device closes, so
/// the next run compiles nothing it compiled before. Another program's file written meanwhile is merged in, not lost. Without a
/// folder the cache lasts for the run.
/// </summary>
internal sealed unsafe class GpuPipelineCache : IDisposable
{
    /// <summary>The seconds without a new pipeline after which the file is written.</summary>
    public const double SettleSeconds = 2;

    /// <summary>As <see cref="SettleSeconds"/>, shorter for tests.</summary>
    internal double Settle = SettleSeconds;

    /// <summary>The file, or null when none is kept.</summary>
    public readonly string? FilePath;

    internal VkPipelineCache Handle;

    private readonly Vk _vk;
    private readonly Device _device;
    private readonly LogCategory _log;
    private readonly uint _vendor;
    private readonly uint _model;
    private readonly byte[] _id = new byte[PipelineCacheFile.IdSize];
    private nuint _keptSize;
    private int _made;
    private int _madeWhenKept;
    private long _lastMade;
    private long _fileLength = -1;
    private DateTime _fileTime;
    private bool _failureTold;

    // For tests on drivers whose cache holds nothing to write, as lavapipe's: the cache's bytes are the driver's header and one
    // number for each different pipeline made, and the driver's own cache stays empty.
    private ulong[]? _standIn;
    private int _standInCount;

    public GpuPipelineCache(Vk vk, Device device, in PhysicalDeviceProperties properties, string? folder, bool standIn, LogCategory log)
    {
        if (standIn)
        {
            _standIn = new ulong[16];
        }

        _vk = vk;
        _device = device;
        _log = log;
        _vendor = properties.VendorID;
        _model = properties.DeviceID;
        for (int index = 0; index < _id.Length; index++)
        {
            _id[index] = properties.PipelineCacheUuid[index];
        }

        if (folder != null)
        {
            string name = PipelineCacheFile.GetName(_vendor, _model, _id);
            FilePath = Path.Combine(folder, name);
        }

        byte[]? bytes = ReadFile();
        Handle = Create(bytes);
        LoadedBytes = 0;
        if (bytes != null)
        {
            LoadedBytes = bytes.Length;
        }

        _keptSize = GetSize();
        if (bytes != null && _log.IsOn(LogLevel.Information))
        {
            string count = bytes.Length.ToString(CultureInfo.InvariantCulture);
            _log.Write(LogLevel.Information, "Read " + count + " bytes of compiled pipelines from " + FilePath + ".");
        }
    }

    /// <summary>The bytes the cache started from; 0 when it started empty.</summary>
    public int LoadedBytes { get; }

    /// <summary>Pipelines made on the device since it opened.</summary>
    public int Made
    {
        get { return _made; }
    }

    /// <summary>How often the file was written.</summary>
    public int Writes { get; private set; }

    /// <summary>Notes that a pipeline was made with the cache from the shaders' code; the second is empty for a compute pipeline.</summary>
    public void CountMade(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second)
    {
        _made++;
        _lastMade = Stopwatch.GetTimestamp();
        if (_standIn != null)
        {
            ulong key = Hash(Hash(14695981039346656037UL, first), second);
            AddStandIn(key);
        }
    }

    /// <summary>Whether pipelines were made since the file was last looked at.</summary>
    public bool HasNew
    {
        get { return _made != _madeWhenKept; }
    }

    /// <summary>Writes the file when new pipelines were made and none for <see cref="SettleSeconds"/> before the time given.</summary>
    public void SaveWhenSettled(long timestamp)
    {
        if (_made == _madeWhenKept)
        {
            return;
        }

        double seconds = (double)(timestamp - _lastMade) / Stopwatch.Frequency;
        if (seconds >= Settle)
        {
            Save();
        }
    }

    /// <summary>
    /// Writes the file when the cache holds more than when it was last read or written; false when there is nothing new, no file is
    /// kept or it cannot be written, which is told once as a warning.
    /// </summary>
    public bool Save()
    {
        _madeWhenKept = _made;
        if (FilePath == null)
        {
            return false;
        }

        nuint size = GetSize();
        if (size == _keptSize || size < PipelineCacheFile.HeaderSize)
        {
            return false;
        }

        try
        {
            MergeFile();
            return Write();
        }
        catch (Exception exception) when (IsFilesProblem(exception))
        {
            if (!_failureTold)
            {
                _failureTold = true;
                _log.Write(LogLevel.Warning, "The compiled pipelines could not be written to " + FilePath + " (" + exception.Message + "), so the next run compiles them again.");
            }

            return false;
        }
    }

    public void Dispose()
    {
        if (Handle.Handle == 0)
        {
            return;
        }

        Save();
        _vk.DestroyPipelineCache(_device, Handle, null);
        Handle = default;
    }

    private static bool IsFilesProblem(Exception exception)
    {
        return exception is IOException || exception is UnauthorizedAccessException || exception is NotSupportedException || exception is ArgumentException;
    }

    /// <summary>The file's bytes when they are this driver's cache; null for no file, another driver's, one too large, or one that cannot be read.</summary>
    private byte[]? ReadFile()
    {
        if (FilePath == null)
        {
            return null;
        }

        try
        {
            FileInfo file = new FileInfo(FilePath);
            if (!file.Exists)
            {
                return null;
            }

            _fileLength = file.Length;
            _fileTime = file.LastWriteTimeUtc;
            if (file.Length > PipelineCacheFile.MaxBytes)
            {
                return null;
            }

            byte[] bytes = File.ReadAllBytes(FilePath);
            if (PipelineCacheFile.IsFor(bytes, _vendor, _model, _id))
            {
                return bytes;
            }
        }
        catch (Exception exception) when (IsFilesProblem(exception))
        {
        }

        return null;
    }

    /// <summary>A cache starting from the bytes, or an empty one when there are none or the driver refuses them.</summary>
    private VkPipelineCache Create(byte[]? bytes)
    {
        PipelineCacheCreateInfo info = new PipelineCacheCreateInfo();
        info.SType = StructureType.PipelineCacheCreateInfo;
        VkPipelineCache cache;
        if (bytes != null && _standIn != null)
        {
            ReadOnlySpan<byte> numbers = bytes.AsSpan(PipelineCacheFile.HeaderSize);
            ReadOnlySpan<ulong> keys = MemoryMarshal.Cast<byte, ulong>(numbers);
            for (int index = 0; index < keys.Length; index++)
            {
                AddStandIn(keys[index]);
            }
        }
        else if (bytes != null)
        {
            fixed (byte* data = bytes)
            {
                info.InitialDataSize = (nuint)bytes.Length;
                info.PInitialData = data;
                Result result = _vk.CreatePipelineCache(_device, &info, null, out cache);
                if (result == Result.Success)
                {
                    return cache;
                }
            }
        }

        info.InitialDataSize = 0;
        info.PInitialData = null;
        VulkanResult.Check(_vk.CreatePipelineCache(_device, &info, null, out cache));
        return cache;
    }

    private nuint GetSize()
    {
        if (_standIn != null)
        {
            return (nuint)(PipelineCacheFile.HeaderSize + (_standInCount * sizeof(ulong)));
        }

        nuint size = 0;
        Result result = _vk.GetPipelineCacheData(_device, Handle, &size, null);
        if (result != Result.Success)
        {
            return 0;
        }

        return size;
    }

    /// <summary>Takes in what another program wrote to the file since this one read or wrote it.</summary>
    private void MergeFile()
    {
        FileInfo file = new FileInfo(FilePath!);
        if (!file.Exists)
        {
            return;
        }

        if (file.Length == _fileLength && file.LastWriteTimeUtc == _fileTime)
        {
            return;
        }

        byte[]? bytes = ReadFile();
        if (bytes == null)
        {
            return;
        }

        VkPipelineCache others = Create(bytes);
        _vk.MergePipelineCaches(_device, Handle, 1, &others);
        _vk.DestroyPipelineCache(_device, others, null);
    }

    /// <summary>Copies the cache's bytes, as many as there is room for.</summary>
    private Result GetData(void* data, ref nuint size)
    {
        nuint room = size;
        if (_standIn == null)
        {
            Result whole = _vk.GetPipelineCacheData(_device, Handle, &room, data);
            size = room;
            return whole;
        }

        nuint header = PipelineCacheFile.HeaderSize;
        Result result = _vk.GetPipelineCacheData(_device, Handle, &header, data);
        if (result != Result.Success && result != Result.Incomplete)
        {
            return result;
        }

        Span<byte> numbers = new Span<byte>((byte*)data + PipelineCacheFile.HeaderSize, (int)size - PipelineCacheFile.HeaderSize);
        ReadOnlySpan<ulong> keys = new ReadOnlySpan<ulong>(_standIn, 0, _standInCount);
        ReadOnlySpan<byte> written = MemoryMarshal.AsBytes(keys);
        written.CopyTo(numbers);
        return Result.Success;
    }

    private void AddStandIn(ulong key)
    {
        ulong[] keys = _standIn!;
        for (int index = 0; index < _standInCount; index++)
        {
            if (keys[index] == key)
            {
                return;
            }
        }

        if (_standInCount == keys.Length)
        {
            Array.Resize(ref keys, _standInCount * 2);
            _standIn = keys;
        }

        keys[_standInCount] = key;
        _standInCount++;
    }

    private static ulong Hash(ulong hash, ReadOnlySpan<byte> bytes)
    {
        for (int index = 0; index < bytes.Length; index++)
        {
            hash = (hash ^ bytes[index]) * 1099511628211UL;
        }

        return hash;
    }

    /// <summary>Writes the cache beside the file, under a name of this process's own, and renames it over the file.</summary>
    private bool Write()
    {
        nuint size = GetSize();
        if (size < PipelineCacheFile.HeaderSize)
        {
            return false;
        }

        void* data = NativeMemory.Alloc(size);
        try
        {
            Result result = GetData(data, ref size);
            if (result != Result.Success && result != Result.Incomplete)
            {
                return false;
            }

            string folder = Path.GetDirectoryName(FilePath!)!;
            Directory.CreateDirectory(folder);
            string process = Environment.ProcessId.ToString(CultureInfo.InvariantCulture);
            string temp = FilePath + "." + process + SafeFile.TempExtension;
            ReadOnlySpan<byte> bytes = new ReadOnlySpan<byte>(data, (int)size);
            SafeFile.Write(FilePath!, temp, bytes);
        }
        finally
        {
            NativeMemory.Free(data);
        }

        FileInfo written = new FileInfo(FilePath!);
        _fileLength = written.Length;
        _fileTime = written.LastWriteTimeUtc;
        _keptSize = GetSize();
        Writes++;
        if (_log.IsOn(LogLevel.Information))
        {
            string count = _fileLength.ToString(CultureInfo.InvariantCulture);
            _log.Write(LogLevel.Information, "Wrote " + count + " bytes of compiled pipelines to " + FilePath + ".");
        }

        return true;
    }
}
