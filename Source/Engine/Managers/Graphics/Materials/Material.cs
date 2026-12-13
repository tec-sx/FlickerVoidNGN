using System;

namespace Straylight.Engine.Managers.Graphics.Materials;

/// <summary>
/// A material on the GPU as the program holds it: the handle a render scene's rows give their parts, and how the passes draw it. It
/// comes from the Resource Manager (<c>Resources.Load&lt;Material&gt;</c>) and stays the same object, behind the same handle, when its
/// file, a parent, its master or a texture it names changes. Disposing it frees its values and has the Resource Manager forget it.
/// </summary>
public sealed class Material : IDisposable
{
    public readonly MaterialHandle Handle;

    /// <summary>The material file it was read from.</summary>
    public readonly string Name;

    private readonly MaterialTable _table;
    private MaterialFile _file;
    private MaterialFlags _flags;
    private bool _disposed;

    internal Material(MaterialTable table, MaterialHandle handle, string name, MaterialFile file)
    {
        _table = table;
        Handle = handle;
        Name = name;
        _file = file;
    }

    /// <summary>Whether the passes draw it apart: see through, with holes, or from both sides.</summary>
    public MaterialFlags Flags
    {
        get
        {
            return _flags;
        }
    }

    public bool IsDisposed
    {
        get
        {
            return _disposed;
        }
    }

    /// <summary>The file's own values and parent, as read; its children take what they leave from it.</summary>
    internal MaterialFile File
    {
        get
        {
            return _file;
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

    internal void Describe(MaterialFile file, MaterialFlags flags)
    {
        _file = file;
        _flags = flags;
    }

    internal void MarkDisposed()
    {
        _disposed = true;
    }
}
