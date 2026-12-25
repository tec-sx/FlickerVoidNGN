using System;
using System.Collections.Generic;
using System.IO;

using Microsoft.Extensions.Logging;

using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Resources;
using Straylight.Engine.Services.Common;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Memory;
using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Graphics.Textures;

/// <summary>
/// The textures on the GPU, once per device, each a row reached by a <see cref="TextureHandle"/>. The table is only pushed to: what
/// the content build made of a source image (<c>Paper.png</c> becomes <c>Paper.dds</c>) comes in through the Resource Manager
/// (<c>Resources.Load&lt;Texture&gt;</c>), which hands the file to the table's loader, read the first time and again into the same row
/// when it changes; a texture made on the GPU is handed over with <see cref="Add"/>. Loading happens on the main thread, as it uploads.
/// </summary>
public sealed class TextureTable : IDisposable
{
    /// <summary>The rows there are; row 0 is none.</summary>
    public const int Capacity = 16384;

    private readonly GraphicsDevice _device;
    private readonly ResourceManager _resources;
    private readonly MemoryManager _memory;
    private readonly LogCategory _log;
    private readonly SlotAllocator _rows = new SlotAllocator(1, Capacity, Handle.ReuseAfter);
    private readonly byte[] _generation = new byte[Capacity];
    private readonly GpuTexture?[] _textures = new GpuTexture?[Capacity];
    private readonly uint[] _indices = new uint[Capacity];
    private readonly string?[] _names = new string?[Capacity];
    private readonly bool[] _fromFile = new bool[Capacity];
    private readonly Texture?[] _objects = new Texture?[Capacity];
    private readonly Dictionary<string, int> _rowOfName = new Dictionary<string, int>(ResourcePath.Comparer);
    private bool _disposed;

    public TextureTable(GraphicsDevice device, ResourceManager resources, MemoryManager memory, LogCategory log)
    {
        _device = device;
        _resources = resources;
        _memory = memory;
        _log = log;
        TextureLoader loader = new TextureLoader(this);
        string[] extensions = new string[] { DdsFile.Extension };
        ResourceType<Texture> kind = ResourceType.Binary("Texture", loader, extensions);
        resources.Register(kind);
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
        return Path.ChangeExtension(path, DdsFile.Extension);
    }

    /// <summary>The file the content build makes of a painting's impasto, when it has any.</summary>
    public static string GetReliefPath(string path)
    {
        return Path.ChangeExtension(path, ".relief.dds");
    }

    /// <summary>A texture somebody made, such as a baked picture; the table owns it from now and disposes it with the returned texture.</summary>
    public Texture Add(string name, GpuTexture texture)
    {
        if (_rowOfName.ContainsKey(name))
        {
            throw new ArgumentException("A texture named " + name + " is in the table already.", nameof(name));
        }

        int row = TakeRow(name, texture, false);
        return _objects[row]!;
    }

    internal bool TryFind(string name, out TextureHandle texture)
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

    /// <summary>
    /// Puts new contents behind the same handle; the old texture is released once the GPU is done with it. A texture read from a file
    /// changes only with its file.
    /// </summary>
    public void Update(Texture texture, GpuTexture contents)
    {
        int row = GetRow(texture.Handle);
        if (_fromFile[row])
        {
            throw new ArgumentException(texture.Name + " was read from a file and changes with it.", nameof(texture));
        }

        Swap(row, contents);
    }

    /// <summary>
    /// The loader's work: a built image read into a new row, or again into its row when it changed, so every handle to it shows the
    /// new picture (a broken file then keeps the last). Throws a <see cref="ResourceException"/> for a new file that can't be read.
    /// </summary>
    internal Texture LoadFile(Stream file, string path)
    {
        _device.MainThread.Assert();
        if (_disposed)
        {
            throw new ResourceException(path, path + ": the graphics manager is gone.", null);
        }

        string? problem;
        GpuTexture? contents = Read(file, path, out problem);
        int row;
        if (_rowOfName.TryGetValue(path, out row))
        {
            Texture? kept = _objects[row];
            if (!_fromFile[row] || kept == null)
            {
                if (contents != null)
                {
                    contents.Dispose();
                }

                throw new ResourceException(path, path + ": a texture made on the GPU has that name already.", null);
            }

            if (contents == null)
            {
                if (_log.IsOn(LogLevel.Warning))
                {
                    _log.Write(LogLevel.Warning, problem! + " The texture keeps its last picture.");
                }

                return kept;
            }

            Swap(row, contents);
            return kept;
        }

        if (contents == null)
        {
            throw new ResourceException(path, problem!, null);
        }

        row = TakeRow(path, contents, true);
        return _objects[row]!;
    }

    /// <summary>The texture a handle names, or null for none or a released one.</summary>
    internal GpuTexture? Get(TextureHandle texture)
    {
        int row = texture.Value.Index;
        if (texture.IsNone || _generation[row] != texture.Value.Generation)
        {
            return null;
        }

        return _textures[row];
    }

    /// <summary>Where shaders read the texture: its bindless index, the placeholder's for none or a released one.</summary>
    internal uint GetIndex(TextureHandle texture)
    {
        int row = texture.Value.Index;
        if (_generation[row] != texture.Value.Generation)
        {
            return BindlessIndex.None;
        }

        return _indices[row];
    }

    /// <summary>The texture shaders read at a bindless index, for tools; null for none.</summary>
    internal Texture? Find(uint index)
    {
        for (int row = 1; row < Capacity; row++)
        {
            Texture? texture = _objects[row];
            if (texture != null && _indices[row] == index)
            {
                return texture;
            }
        }

        return null;
    }

    internal string? GetName(TextureHandle texture)
    {
        int row = texture.Value.Index;
        if (texture.IsNone || _generation[row] != texture.Value.Generation)
        {
            return null;
        }

        return _names[row];
    }

    /// <summary>Takes a disposed texture out of the table and releases it; its handle names nothing from now, and the Resource Manager forgets its file.</summary>
    internal void Release(Texture texture)
    {
        int row = texture.Handle.Value.Index;
        if (_disposed || texture.Handle.IsNone || _generation[row] != texture.Handle.Value.Generation || _objects[row] != texture)
        {
            return;
        }

        bool fromFile = _fromFile[row];
        ReleaseRow(row);
        if (fromFile)
        {
            _resources.Forget(texture.Name, texture);
        }
    }

    /// <summary>Releases a texture by its handle, as a mesh does with its parts' paintings.</summary>
    internal void Release(TextureHandle texture)
    {
        int row = GetRow(texture);
        Texture? made = _objects[row];
        if (made != null)
        {
            made.Dispose();
            return;
        }

        ReleaseRow(row);
    }

    private void ReleaseRow(int row)
    {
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
        _objects[row] = null;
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

            Texture? made = _objects[row];
            if (made != null)
            {
                made.MarkDisposed();
                _objects[row] = null;
            }
        }

        _rowOfName.Clear();
    }

    private GpuTexture? Read(Stream file, string built, out string? problem)
    {
        NativeBuffer<byte> read = _resources.ReadNative(file, built, MemoryTagType.Textures);
        try
        {
            ReadOnlySpan<byte> bytes = read.AsSpan();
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
            _memory.Free(ref read);
        }
    }

    // The new contents first, then the old let go, so a row is never without a picture; its texture takes the new size.
    private void Swap(int row, GpuTexture contents)
    {
        GpuTexture? old = _textures[row];
        _textures[row] = contents;
        _indices[row] = contents.BindlessIndex;
        Texture? made = _objects[row];
        if (made != null)
        {
            made.Describe(contents.Description.Width, contents.Description.Height);
        }

        if (old != null)
        {
            old.Dispose();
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
        TextureHandle handle = HandleOf(row);
        Texture made = new Texture(this, handle, name);
        made.Describe(texture.Description.Width, texture.Description.Height);
        _objects[row] = made;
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

    // A built file that changed is read again into its row through the Resource Manager, which keeps the same texture for it, so
    // every handle to it shows the new picture; a broken one keeps the last (the loader tells of it).
    private void OnFileChanged(string path)
    {
        int row;
        if (!_rowOfName.TryGetValue(path, out row) || !_fromFile[row])
        {
            return;
        }

        Texture? texture;
        string? problem;
        if (!_resources.TryLoad<Texture>(path, out texture, out problem) && _log.IsOn(LogLevel.Warning))
        {
            _log.Write(LogLevel.Warning, problem! + " The texture keeps its last picture.");
        }
    }
}
