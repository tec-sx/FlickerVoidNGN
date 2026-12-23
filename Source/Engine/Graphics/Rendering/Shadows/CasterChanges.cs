using System;
using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Rendering.Geometry;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Rendering.Shadows;

/// <summary>
/// What changed among the scene's casters since shadows were last drawn, by a copy of the rows as they were then. A row that is posed,
/// or whose place changed in the last <see cref="RestFrames"/> frames, is moving, and is drawn anew each frame over the still ones. Whatever
/// else changed (a row added, gone, or with another mesh, material or level, a batch) leaves the balls it filled, so only the
/// shadow views those reach into draw their still casters again.
/// </summary>
internal sealed class CasterChanges
{
    /// <summary>How many frames a row stands before it is drawn with the still ones, so what stops and goes doesn't draw them again each time.</summary>
    public const int RestFrames = 30;

    private const int BlockRows = 64;

    private const byte Absent = 0;
    private const byte Still = 1;
    private const byte Moving = 2;

    private readonly CasterBalls _changed = new CasterBalls();
    private readonly CasterBalls _moving = new CasterBalls();
    private int _count;
    private byte[] _state = Array.Empty<byte>();
    private byte[] _rest = Array.Empty<byte>();
    private int[] _ids = Array.Empty<int>();
    private Matrix4x4[] _world = Array.Empty<Matrix4x4>();
    private MeshHandle[] _mesh = Array.Empty<MeshHandle>();
    private uint[] _meshVersion = Array.Empty<uint>();
    private sbyte[] _level = Array.Empty<sbyte>();
    private MeshFlags[] _flags = Array.Empty<MeshFlags>();
    private int[] _materialStart = Array.Empty<int>();
    private int[] _materialCount = Array.Empty<int>();
    private Vector4[] _ball = Array.Empty<Vector4>();
    private MaterialHandle[] _materials = Array.Empty<MaterialHandle>();
    private int _materialTotal;
    private int _batchCount;
    private int[] _batchLook = Array.Empty<int>();
    private Vector4[] _batchBall = Array.Empty<Vector4>();
    private uint _meshesVersion;
    private int _materialEdits;
    private bool _all;

    /// <summary>Compares the frame's rows and batches with the ones shadows were last drawn with, and keeps them for the next.</summary>
    public void Find(RenderContext context)
    {
        _changed.Clear();
        _moving.Clear();

        // An edited material may cast where it did not, or have other holes, wherever it is worn.
        int edits = context.Materials.Edits;
        _all = edits != _materialEdits;
        _materialEdits = edits;
        FindRows(context);
        FindBatches(context);
    }

    /// <summary>Whether a still caster in the frustum changed.</summary>
    public bool ReachInto(in Frustum frustum)
    {
        if (_all)
        {
            return true;
        }

        return _changed.Count > 0 && _changed.Cull(frustum).Length > 0;
    }

    /// <summary>The moving rows in the frustum, good until the next call.</summary>
    public ReadOnlySpan<int> CullMoving(in Frustum frustum)
    {
        if (_moving.Count == 0)
        {
            return ReadOnlySpan<int>.Empty;
        }

        return _moving.Cull(frustum);
    }

    public bool IsMoving(int row)
    {
        return _state[row] == Moving;
    }

    private void FindRows(RenderContext context)
    {
        MeshInstances meshes = context.Scene.Meshes;
        int count = meshes.Count;
        EnsureRoom(count);
        uint version = context.Meshes.Version;
        bool same = version == _meshesVersion && HasSameMaterials(meshes);
        _meshesVersion = version;
        sbyte[] levels = context.RowLevel;
        int[] poses = meshes.Pose;
        for (int first = 0; first < count; first += BlockRows)
        {
            int end = Math.Min(first + BlockRows, count);
            bool unchanged = same && end <= _count && IsSameBlock(meshes, levels, first, end - first);
            for (int row = first; row < end; row++)
            {
                if (!unchanged || poses[row] >= 0 || _state[row] == Moving)
                {
                    Follow(context, row);
                }
            }
        }

        for (int row = count; row < _count; row++)
        {
            if (_state[row] == Still)
            {
                AddBall(_changed, row, _ball[row]);
            }
        }

        _count = count;
        if (!same)
        {
            KeepMaterials(meshes);
        }
    }

    /// <summary>Whether a run of rows is, to the bit, as it was.</summary>
    private bool IsSameBlock(MeshInstances meshes, sbyte[] levels, int first, int length)
    {
        return IsSame(meshes.World, _world, first, length)
            && IsSame(meshes.Mesh, _mesh, first, length)
            && IsSame(meshes.Id, _ids, first, length)
            && IsSame(meshes.Flags, _flags, first, length)
            && IsSame(levels, _level, first, length);
    }

    private static bool IsSame<T>(T[] now, T[] before, int first, int length)
        where T : unmanaged
    {
        ReadOnlySpan<T> left = new ReadOnlySpan<T>(now, first, length);
        ReadOnlySpan<T> right = new ReadOnlySpan<T>(before, first, length);
        ReadOnlySpan<byte> leftBytes = MemoryMarshal.AsBytes(left);
        ReadOnlySpan<byte> rightBytes = MemoryMarshal.AsBytes(right);
        return leftBytes.SequenceEqual(rightBytes);
    }

    private bool HasSameMaterials(MeshInstances meshes)
    {
        int count = meshes.Count;
        return count == _count
            && meshes.MaterialTotal == _materialTotal
            && IsSame(meshes.MaterialStart, _materialStart, 0, count)
            && IsSame(meshes.MaterialCount, _materialCount, 0, count)
            && IsSame(meshes.Materials, _materials, 0, _materialTotal);
    }

    private void KeepMaterials(MeshInstances meshes)
    {
        int count = meshes.Count;
        int total = meshes.MaterialTotal;
        if (_materials.Length < total)
        {
            _materials = new MaterialHandle[meshes.Materials.Length];
        }

        Array.Copy(meshes.MaterialStart, _materialStart, count);
        Array.Copy(meshes.MaterialCount, _materialCount, count);
        Array.Copy(meshes.Materials, _materials, total);
        _materialTotal = total;
    }

    /// <summary>One row's change since it was kept: whether it stands or moves now, and the balls it leaves and fills among the still ones.</summary>
    private void Follow(RenderContext context, int row)
    {
        MeshInstances meshes = context.Scene.Meshes;
        MeshHandle mesh = meshes.Mesh[row];
        sbyte level = context.RowLevel[row];
        MeshFlags flags = meshes.Flags[row];
        int id = meshes.Id[row];
        uint version = 0;
        if (level >= 0)
        {
            version = context.Meshes.GetPlace(mesh).Version;
        }

        byte before = Absent;
        bool known = false;
        if (row < _count)
        {
            before = _state[row];
            known = _ids[row] == id;
        }

        bool sameLook = known && mesh == _mesh[row] && version == _meshVersion[row] && level == _level[row] && flags == _flags[row] && HasSameMaterials(meshes, row);
        bool samePlace = known && IsSame(meshes.World, _world, row, 1);
        byte rest = 0;
        if (known && !samePlace)
        {
            rest = RestFrames;
        }
        else if (known && _rest[row] > 0)
        {
            rest = (byte)(_rest[row] - 1);
        }

        byte state = Still;
        if (level < 0 || (flags & MeshFlags.OutlineOnly) != 0)
        {
            state = Absent;
        }
        else if (rest > 0 || meshes.Pose[row] >= 0)
        {
            state = Moving;
        }

        Vector4 ball = new Vector4(meshes.BoundsX[row], meshes.BoundsY[row], meshes.BoundsZ[row], meshes.BoundsRadius[row]);
        bool changed = !sameLook || !samePlace || state != before;
        if (changed && before == Still)
        {
            AddBall(_changed, row, _ball[row]);
        }

        if (changed && state == Still)
        {
            AddBall(_changed, row, ball);
        }

        if (state == Moving)
        {
            AddBall(_moving, row, ball);
        }

        _state[row] = state;
        _rest[row] = rest;
        _ids[row] = id;
        _world[row] = meshes.World[row];
        _mesh[row] = mesh;
        _meshVersion[row] = version;
        _level[row] = level;
        _flags[row] = flags;
        _ball[row] = ball;
    }

    private bool HasSameMaterials(MeshInstances meshes, int row)
    {
        int count = meshes.MaterialCount[row];
        if (count != _materialCount[row])
        {
            return false;
        }

        ReadOnlySpan<MaterialHandle> now = new ReadOnlySpan<MaterialHandle>(meshes.Materials, meshes.MaterialStart[row], count);
        ReadOnlySpan<MaterialHandle> before = new ReadOnlySpan<MaterialHandle>(_materials, _materialStart[row], count);
        ReadOnlySpan<byte> nowBytes = MemoryMarshal.AsBytes(now);
        ReadOnlySpan<byte> beforeBytes = MemoryMarshal.AsBytes(before);
        return nowBytes.SequenceEqual(beforeBytes);
    }

    /// <summary>Batches stand still: their copies move only when their owner rewrites them, which moves their version on.</summary>
    private void FindBatches(RenderContext context)
    {
        ReadOnlySpan<BatchDraw> batches = context.Batches;
        if (_batchLook.Length < batches.Length)
        {
            Array.Resize(ref _batchLook, batches.Length * 2);
            Array.Resize(ref _batchBall, batches.Length * 2);
        }

        for (int index = 0; index < batches.Length; index++)
        {
            // A batch that casts none has no look and no ball, so nothing of it draws a shadow anew.
            ref readonly BatchDraw batch = ref batches[index];
            int look = 0;
            Vector4 ball = Vector4.Zero;
            if (context.Scene.InstanceBatches.CastsShadows[batch.Row])
            {
                look = LookOf(context, in batch);
                BoundingSphere sphere = BoundingSphere.FromBounds(in batch.Box);
                ball = new Vector4(sphere.Center, sphere.Radius);
            }

            if (index < _batchCount)
            {
                if (_batchLook[index] == look && _batchBall[index] == ball)
                {
                    continue;
                }

                AddBall(_changed, index, _batchBall[index]);
            }

            AddBall(_changed, index, ball);
            _batchLook[index] = look;
            _batchBall[index] = ball;
        }

        for (int index = batches.Length; index < _batchCount; index++)
        {
            AddBall(_changed, index, _batchBall[index]);
        }

        _batchCount = batches.Length;
    }

    private static int LookOf(RenderContext context, in BatchDraw batch)
    {
        InstanceBatches batches = context.Scene.InstanceBatches;
        int row = batch.Row;
        HashCode look = new HashCode();
        look.Add(batches.Id[row]);
        look.Add(batches.Version[row]);
        look.Add(batch.CopyCount);
        look.Add(batch.Scales);
        look.Add(batch.Mesh.Value);
        look.Add(context.Meshes.GetPlace(batch.Mesh).Version);
        look.Add(batches.ShadowMesh[row].Value);
        look.Add(context.Meshes.GetPlace(batches.ShadowMesh[row]).Version);
        int start = batches.MaterialStart[row];
        for (int index = start; index < start + batches.MaterialCount[row]; index++)
        {
            look.Add(batches.Materials[index].Value);
        }

        return look.ToHashCode();
    }

    private static void AddBall(CasterBalls balls, int row, Vector4 ball)
    {
        balls.Add(row, ball.X, ball.Y, ball.Z, ball.W);
    }

    private void EnsureRoom(int count)
    {
        if (count <= _state.Length)
        {
            return;
        }

        int capacity = (int)BitOperations.RoundUpToPowerOf2((uint)count);
        Array.Resize(ref _state, capacity);
        Array.Resize(ref _rest, capacity);
        Array.Resize(ref _ids, capacity);
        Array.Resize(ref _world, capacity);
        Array.Resize(ref _mesh, capacity);
        Array.Resize(ref _meshVersion, capacity);
        Array.Resize(ref _level, capacity);
        Array.Resize(ref _flags, capacity);
        Array.Resize(ref _materialStart, capacity);
        Array.Resize(ref _materialCount, capacity);
        Array.Resize(ref _ball, capacity);
    }
}
