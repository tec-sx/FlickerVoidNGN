using System;

using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Meshes;

/// <summary>
/// A mesh on the GPU as the program holds it: the handle a render scene's rows name, and what the CPU needs to know of it, kept here
/// so nothing has to ask the graphics manager. A model file's mesh comes from the Resource Manager (<c>Resources.Load&lt;Mesh&gt;</c>)
/// and stays the same object, behind the same handle, when its file changes; one made in code comes from <see cref="MeshTable.Add"/>.
/// Disposing it frees its buffers and has the Resource Manager forget it.
/// </summary>
public sealed class Mesh : IDisposable
{
    public readonly MeshHandle Handle;

    /// <summary>The model file it was read from, or the name it was made under.</summary>
    public readonly string Name;

    private readonly MeshTable _table;
    private Bounds _box;
    private BoundingSphere _sphere;
    private int _partCount;
    private int _levelCount;
    private int _jointCount;
    private uint _version;
    private string[] _morphs;
    private bool _disposed;

    internal Mesh(MeshTable table, MeshHandle handle, string name)
    {
        _table = table;
        Handle = handle;
        Name = name;
        _box = Bounds.Empty;
        _morphs = Array.Empty<string>();
    }

    /// <summary>The box around the mesh in its own space, grown by as far as its morphs can move it.</summary>
    public Bounds Box
    {
        get
        {
            return _box;
        }
    }

    /// <summary>The ball around the mesh in its own space, which a render scene's row takes moved by the row's world.</summary>
    public BoundingSphere Sphere
    {
        get
        {
            return _sphere;
        }
    }

    /// <summary>Its parts, which a render scene's row gives a material each.</summary>
    public int PartCount
    {
        get
        {
            return _partCount;
        }
    }

    /// <summary>Its levels of detail; 1 for a mesh without.</summary>
    public int LevelCount
    {
        get
        {
            return _levelCount;
        }
    }

    /// <summary>The joints its skins name, which a pose gives; 0 for a mesh without skins.</summary>
    public int JointCount
    {
        get
        {
            return _jointCount;
        }
    }

    /// <summary>Another number after each change of its contents, which no other mesh's have.</summary>
    public uint Version
    {
        get
        {
            return _version;
        }
    }

    /// <summary>The names of its morphs, in the order a pose weighs them.</summary>
    public ReadOnlySpan<string> Morphs
    {
        get
        {
            return _morphs;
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

    internal void Describe(uint version, Bounds box, BoundingSphere sphere, int partCount, int levelCount, int jointCount, string[] morphs)
    {
        _version = version;
        _box = box;
        _sphere = sphere;
        _partCount = partCount;
        _levelCount = levelCount;
        _jointCount = jointCount;
        _morphs = morphs;
    }

    /// <summary>Marks it disposed when its row goes another way, such as with the graphics manager.</summary>
    internal void MarkDisposed()
    {
        _disposed = true;
    }
}
