using System;
using System.Collections.Generic;
using System.IO;

using Microsoft.Extensions.Logging;

using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Resources;
using Straylight.Engine.Services.Common;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Memory;
using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Managers.Graphics.Textures;

/// <summary>
/// The textures on the GPU, once per device, each a row reached by a <see cref="TextureHandle"/>. A texture file is named by its
/// source image (<c>Paper.png</c>); the table loads what the content build made of it (<c>Paper.dds</c>) the first time and gives the
/// same handle after, and when that file changes it loads it again into the same row. Names are for loading; drawing goes by handle.
/// </summary>
public sealed class TextureTable : IDisposable
{
    /// <summary>The rows there are; row 0 is none.</summary>
    public const int Capacity = 16384;

    private readonly GraphicsDevice _device;
    private readonly ResourceManager _resources;
    private readonly MemoryManager _memory;
    private readonly LogCategory _log;
    private readonly SlotAllocator _rows = new SlotAllocator(1, Capacity);
    private readonly byte[] _generation = new byte[Capacity];
    private readonly GpuTexture?[] _textures = new GpuTexture?[Capacity];
    private readonly uint[] _indices = new uint[Capacity];
    private readonly string?[] _names = new string?[Capacity];
    private readonly bool[] _fromFile = new bool[Capacity];
    private readonly Dictionary<string, int> _rowOfName = new Dictionary<string, int>(ResourcePath.Comparer);
    private bool _disposed;

    public TextureTable(GraphicsDevice device, ResourceManager resources, MemoryManager memory, LogCategory log)
    {
        _device = device;
        _resources = resources;
        _memory = memory;
        _log = log;
        _resources.Changed += OnFileChanged;
    }

    /// <summary>Textures in the table.</summary>
    public int Count
    {
        get
        {
            return _rows.Used;
        }
    }

    /// <summary>The file the content build makes of a texture's source image.</summary>
    public static string GetBuiltPath(string path)
    {
        return Path.ChangeExtension(path, ".dds");
    }

    /// <summary>The file the content build makes of a painting's impasto, when it has any.</summary>
    public static string GetReliefPath(string path)
    {
        return Path.ChangeExtension(path, ".relief.dds");
    }

    /// <summary>The texture built from a source image, loaded the first time; throws a <see cref="ResourceException"/> when it can't be.</summary>
    public TextureHandle Load(string path)
    {
        TextureHandle texture;
        string? problem;
        if (!TryLoad(path, out texture, out problem))
        {
            string built = GetBuiltPath(path);
            throw new ResourceException(built, problem!, null);
        }

        return texture;
    }

    /// <summary>The texture built from a source image, loaded the first time; false with the reason when the file is missing or broken.</summary>
    public bool TryLoad(string path, out TextureHandle texture, out string? problem)
    {
        string normal = ResourcePath.Normalize(path);
        string built = GetBuiltPath(normal);
        return TryLoadBuilt(built, out texture, out problem);
    }

    /// <summary>The relief baked from a painting's impasto, or none when the build made none.</summary>
    public TextureHandle LoadRelief(string path)
    {
        string normal = ResourcePath.Normalize(path);
        string relief = GetReliefPath(normal);
        int row;
        if (_rowOfName.TryGetValue(relief, out row))
        {
            return HandleOf(row);
        }

        if (!_resources.Exists(relief))
        {
            return TextureHandle.None;
        }

        TextureHandle texture;
        string? problem;
        if (!TryLoadBuilt(relief, out texture, out problem) && _log.IsOn(LogLevel.Warning))
        {
            _log.Write(LogLevel.Warning, relief + ": " + problem);
        }

        return texture;
    }

    /// <summary>A texture somebody made, such as a baked picture; the table owns it from now and disposes it on release.</summary>
    public TextureHandle Add(string name, GpuTexture texture)
    {
        if (_rowOfName.ContainsKey(name))
        {
            throw new ArgumentException("A texture named " + name + " is in the table already.", nameof(name));
        }

        int row = TakeRow(name, texture, false);
        return HandleOf(row);
    }

    public bool TryFind(string name, out TextureHandle texture)
    {
        int row;
        if (_rowOfName.TryGetValue(name, out row))
        {
            texture = HandleOf(row);
            return true;
        }

        texture = TextureHandle.None;
        return false;
    }

    /// <summary>Puts new contents behind the same handle; the old texture is released once the GPU is done with it.</summary>
    public void Update(TextureHandle texture, GpuTexture contents)
    {
        int row = GetRow(texture);
        GpuTexture? old = _textures[row];
        _textures[row] = contents;
        _indices[row] = contents.BindlessIndex;
        if (old != null)
        {
            old.Dispose();
        }
    }

    /// <summary>The texture a handle names, or null for none or a released one.</summary>
    public GpuTexture? Get(TextureHandle texture)
    {
        int row = texture.Value.Index;
        if (texture.IsNone || _generation[row] != texture.Value.Generation)
        {
            return null;
        }

        return _textures[row];
    }

    /// <summary>Where shaders read the texture: its bindless index, the placeholder's for none or a released one.</summary>
    public uint GetIndex(TextureHandle texture)
    {
        int row = texture.Value.Index;
        if (_generation[row] != texture.Value.Generation)
        {
            return BindlessIndex.None;
        }

        return _indices[row];
    }

    public string? GetName(TextureHandle texture)
    {
        int row = texture.Value.Index;
        if (texture.IsNone || _generation[row] != texture.Value.Generation)
        {
            return null;
        }

        return _names[row];
    }

    /// <summary>Takes a texture out of the table and releases it; its handle names nothing from now.</summary>
    public void Release(TextureHandle texture)
    {
        int row = GetRow(texture);
        GpuTexture? old = _textures[row];
        string? name = _names[row];
        if (name != null)
        {
            _rowOfName.Remove(name);
        }

        _textures[row] = null;
        _indices[row] = BindlessIndex.None;
        _names[row] = null;
        _fromFile[row] = false;
        byte generation = _generation[row];
        generation++;
        if (generation == 0)
        {
            generation = 1;
        }

        _generation[row] = generation;
        _rows.Free(row);
        if (old != null)
        {
            old.Dispose();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _resources.Changed -= OnFileChanged;
        for (int row = 0; row < Capacity; row++)
        {
            GpuTexture? texture = _textures[row];
            if (texture != null)
            {
                texture.Dispose();
                _textures[row] = null;
            }
        }

        _rowOfName.Clear();
    }

    private bool TryLoadBuilt(string built, out TextureHandle texture, out string? problem)
    {
        int row;
        if (_rowOfName.TryGetValue(built, out row))
        {
            texture = HandleOf(row);
            problem = null;
            return true;
        }

        GpuTexture? contents = Read(built, out problem);
        if (contents == null)
        {
            texture = TextureHandle.None;
            return false;
        }

        row = TakeRow(built, contents, true);
        texture = HandleOf(row);
        return true;
    }

    private GpuTexture? Read(string built, out string? problem)
    {
        if (!_resources.Exists(built))
        {
            problem = built + " doesn't exist; textures are made by the content build.";
            return null;
        }

        NativeBuffer<byte> file = _resources.ReadNative(built, MemoryTagType.Textures);
        try
        {
            ReadOnlySpan<byte> bytes = file.AsSpan();
            TextureDescription description;
            if (!DdsFile.TryRead(bytes, out description, out problem))
            {
                problem = built + ": " + problem + ".";
                return null;
            }

            description.Name = built;
            int size = description.GetDataSize();
            ReadOnlySpan<byte> data = bytes.Slice(DdsFile.HeaderSize, size);
            return _device.CreateTexture(description, data);
        }
        finally
        {
            _memory.Free(ref file);
        }
    }

    private int TakeRow(string name, GpuTexture texture, bool fromFile)
    {
        int row = _rows.Allocate();
        if (_generation[row] == 0)
        {
            _generation[row] = 1;
        }

        _textures[row] = texture;
        _indices[row] = texture.BindlessIndex;
        _names[row] = name;
        _fromFile[row] = fromFile;
        _rowOfName.Add(name, row);
        return row;
    }

    private TextureHandle HandleOf(int row)
    {
        Handle handle = new Handle(row, _generation[row]);
        return new TextureHandle(handle);
    }

    private int GetRow(TextureHandle texture)
    {
        int row = texture.Value.Index;
        if (texture.IsNone || _generation[row] != texture.Value.Generation || _textures[row] == null)
        {
            throw new ArgumentException("The handle names no texture in the table.", nameof(texture));
        }

        return row;
    }

    // A built file that changed is read again into its row, so every handle to it shows the new picture.
    private void OnFileChanged(string path)
    {
        int row;
        if (!_rowOfName.TryGetValue(path, out row) || !_fromFile[row])
        {
            return;
        }

        string? problem;
        GpuTexture? contents = Read(path, out problem);
        if (contents == null)
        {
            if (_log.IsOn(LogLevel.Warning))
            {
                _log.Write(LogLevel.Warning, problem! + " The texture keeps its last picture.");
            }

            return;
        }

        GpuTexture? old = _textures[row];
        _textures[row] = contents;
        _indices[row] = contents.BindlessIndex;
        if (old != null)
        {
            old.Dispose();
        }
    }
}
