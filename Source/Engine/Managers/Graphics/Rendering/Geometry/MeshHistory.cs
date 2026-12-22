using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Engine.Managers.Graphics.Rendering.Skinning;

namespace Straylight.Engine.Managers.Graphics.Rendering.Geometry;

/// <summary>
/// Where each mesh stood, the level of detail it drew at and where its pose's joints lay in the frame before, so its motion and its
/// level's margin carry over; a mesh not drawn in a frame is forgotten. What is kept lies at the mesh's row, as rows seldom move from
/// a frame to the next; one that moved is found by the id it carries.
/// </summary>
internal sealed class MeshHistory
{
    private readonly Dictionary<int, int> _rowOfId = new Dictionary<int, int>();
    private Rows _before = new Rows();
    private Rows _now = new Rows();
    private bool _mapped;

    /// <summary>Starts a frame of that many rows: what the last frame kept becomes the frame before's.</summary>
    public void Begin(int rows)
    {
        Rows swapped = _before;
        _before = _now;
        _now = swapped;
        _now.Clear(rows);
        _mapped = false;
    }

    /// <summary>Where the mesh stood and the level it drew at the frame before; false for a mesh that was not drawn then.</summary>
    public bool TryGetBefore(int row, int id, out Matrix4x4 world, out int level)
    {
        int before = Find(row, id);
        if (before < 0)
        {
            world = Matrix4x4.Identity;
            level = -1;
            return false;
        }

        world = _before.World[before];
        level = _before.Level[before];
        return true;
    }

    /// <summary>Keeps where the mesh stands and the level it draws at this frame, for the next.</summary>
    public void Keep(int row, int id, in Matrix4x4 world, int level)
    {
        _now.Kept[row] = true;
        _now.Ids[row] = id;
        _now.World[row] = world;
        _now.Level[row] = (sbyte)level;
        _now.PoseFrame[row] = -1;
    }

    /// <summary>Keeps, after <see cref="Keep"/>, where the mesh's pose lies in the joints uploaded for the palette's frame given, in bytes.</summary>
    public void KeepPose(int row, int frame, uint joints, uint scales, uint morphs)
    {
        _now.PoseFrame[row] = frame;
        _now.Joints[row] = joints;
        _now.Scales[row] = scales;
        _now.Morphs[row] = morphs;
    }

    /// <summary>Where the mesh's pose lay in the joints of the palette's frame just before the one given; false when it was not posed then.</summary>
    public bool TryGetPoseBefore(int row, int id, int frame, out uint joints, out uint scales, out uint morphs)
    {
        joints = JointBuffers.None;
        scales = JointBuffers.None;
        morphs = JointBuffers.None;
        int before = Find(row, id);
        if (before < 0 || _before.PoseFrame[before] != frame - 1)
        {
            return false;
        }

        joints = _before.Joints[before];
        scales = _before.Scales[before];
        morphs = _before.Morphs[before];
        return true;
    }

    /// <summary>The row the mesh had in the frame before, -1 when it was not drawn then.</summary>
    private int Find(int row, int id)
    {
        if (row < _before.Count && _before.Kept[row] && _before.Ids[row] == id)
        {
            return row;
        }

        if (!_mapped)
        {
            Map();
        }

        int found;
        if (_rowOfId.TryGetValue(id, out found))
        {
            return found;
        }

        return -1;
    }

    private void Map()
    {
        _rowOfId.Clear();
        for (int row = 0; row < _before.Count; row++)
        {
            if (_before.Kept[row])
            {
                _rowOfId[_before.Ids[row]] = row;
            }
        }

        _mapped = true;
    }

    /// <summary>What a frame kept, by row.</summary>
    private sealed class Rows
    {
        public int Count;
        public bool[] Kept = Array.Empty<bool>();
        public int[] Ids = Array.Empty<int>();
        public Matrix4x4[] World = Array.Empty<Matrix4x4>();
        public sbyte[] Level = Array.Empty<sbyte>();
        public int[] PoseFrame = Array.Empty<int>();
        public uint[] Joints = Array.Empty<uint>();
        public uint[] Scales = Array.Empty<uint>();
        public uint[] Morphs = Array.Empty<uint>();

        public void Clear(int count)
        {
            Count = count;
            if (count > Kept.Length)
            {
                int capacity = (int)BitOperations.RoundUpToPowerOf2((uint)count);
                Kept = new bool[capacity];
                Ids = new int[capacity];
                World = new Matrix4x4[capacity];
                Level = new sbyte[capacity];
                PoseFrame = new int[capacity];
                Joints = new uint[capacity];
                Scales = new uint[capacity];
                Morphs = new uint[capacity];
                return;
            }

            Array.Clear(Kept, 0, count);
        }
    }
}
