using System;

namespace Straylight.Engine.Managers.Graphics.Textures;

/// <summary>
/// A texture on the GPU as the program holds it: the handle materials, moods and canvases name, and its size. A built image comes from
/// the Resource Manager (<c>Resources.Load&lt;Texture&gt;</c>) and stays the same object, behind the same handle, when its file changes;
/// one made on the GPU comes from <see cref="TextureTable.Add"/>. Disposing it frees the texture and has the Resource Manager forget it.
/// </summary>
public sealed class Texture : IDisposable
{
    public readonly TextureHandle Handle;

    /// <summary>The built file it was read from, or the name it was added under.</summary>
    public readonly string Name;

    private readonly TextureTable _table;
    private int _width;
    private int _height;
    private bool _disposed;

    internal Texture(TextureTable table, TextureHandle handle, string name)
    {
        _table = table;
        Handle = handle;
        Name = name;
    }

    public int Width
    {
        get
        {
            return _width;
        }
    }

    public int Height
    {
        get
        {
            return _height;
        }
    }

    public bool IsDisposed
    {
        get
        {
            return _disposed;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _table.Release(this);
    }

    internal void Describe(int width, int height)
    {
        _width = width;
        _height = height;
    }

    internal void MarkDisposed()
    {
        _disposed = true;
    }
}
