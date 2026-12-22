using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using Straylight.Engine.Managers.Graphics.Rendering.Skinning;

namespace Straylight.Engine.Managers.Graphics.Rendering.Geometry;

/// <summary>
/// Where each mesh stood, the level of detail it drew at and where its pose's joints lay in the frame before, by the id its row
/// carries, so its motion and its level's margin carry over; a mesh not drawn in a frame is forgotten. Two open-addressed tables
/// of ids, swapped each frame.
/// </summary>
internal sealed class MeshHistory
{
    private Table _before = new Table(256);
    private Table _now = new Table(256);

    /// <summary>Starts a frame for about this many meshes: what the last frame kept becomes the frame before's.</summary>
    public void Begin(int meshes)
    {
        Table swapped = _before;
        _before = _now;
        _now = swapped;
        _now.Clear(meshes);
    }

    /// <summary>Where the mesh stood and the level it drew at the frame before; false for a mesh that was not drawn then.</summary>
    public bool TryGetBefore(int id, out Matrix4x4 world, out int level)
    {
        int slot = _before.Find(id);
        if (slot < 0)
        {
            world = Matrix4x4.Identity;
            level = -1;
            return false;
        }

        world = _before.World[slot];
        level = _before.Level[slot];
        return true;
    }

    /// <summary>Keeps where the mesh stands and the level it draws at this frame, for the next.</summary>
    public void Keep(int id, in Matrix4x4 world, int level)
    {
        int slot = _now.Insert(id);
        _now.World[slot] = world;
        _now.Level[slot] = (sbyte)level;
        _now.PoseFrame[slot] = -1;
    }

    /// <summary>Keeps, after <see cref="Keep"/>, where the mesh's pose lies in the joints uploaded for the palette's frame given, in bytes.</summary>
    public void KeepPose(int id, int frame, uint joints, uint scales, uint morphs)
    {
        int slot = _now.Find(id);
        _now.PoseFrame[slot] = frame;
        _now.Joints[slot] = joints;
        _now.Scales[slot] = scales;
        _now.Morphs[slot] = morphs;
    }

    /// <summary>Where the mesh's pose lay in the joints of the palette's frame just before the one given; false when it was not posed then.</summary>
    public bool TryGetPoseBefore(int id, int frame, out uint joints, out uint scales, out uint morphs)
    {
        joints = JointBuffers.None;
        scales = JointBuffers.None;
        morphs = JointBuffers.None;
        int slot = _before.Find(id);
        if (slot < 0 || _before.PoseFrame[slot] != frame - 1)
        {
            return false;
        }

        joints = _before.Joints[slot];
        scales = _before.Scales[slot];
        morphs = _before.Morphs[slot];
        return true;
    }

    private sealed class Table
    {
        public int[] Ids;
        public bool[] Used;
        public Matrix4x4[] World;
        public sbyte[] Level;
        public int[] PoseFrame;
        public uint[] Joints;
        public uint[] Scales;
        public uint[] Morphs;
        private int _mask;
        private int _count;

        public Table(int capacity)
        {
            Ids = new int[capacity];
            Used = new bool[capacity];
            World = new Matrix4x4[capacity];
            Level = new sbyte[capacity];
            PoseFrame = new int[capacity];
            Joints = new uint[capacity];
            Scales = new uint[capacity];
            Morphs = new uint[capacity];
            _mask = capacity - 1;
        }

        // Keeps the table at most half full for the meshes to come, so a probe ends after a step or two.
        public void Clear(int meshes)
        {
            int room = Math.Max(meshes * 2, 16);
            int wanted = (int)BitOperations.RoundUpToPowerOf2((uint)room);
            if (wanted > Ids.Length)
            {
                Ids = new int[wanted];
                Used = new bool[wanted];
                World = new Matrix4x4[wanted];
                Level = new sbyte[wanted];
                PoseFrame = new int[wanted];
                Joints = new uint[wanted];
                Scales = new uint[wanted];
                Morphs = new uint[wanted];
                _mask = wanted - 1;
            }
            else
            {
                Array.Clear(Used);
            }

            _count = 0;
        }

        public int Find(int id)
        {
            int slot = Hash(id) & _mask;
            while (Used[slot])
            {
                if (Ids[slot] == id)
                {
                    return slot;
                }

                slot = (slot + 1) & _mask;
            }

            return -1;
        }

        public int Insert(int id)
        {
            if ((_count + 1) * 2 > Ids.Length)
            {
                Grow();
            }

            int slot = Hash(id) & _mask;
            while (Used[slot])
            {
                if (Ids[slot] == id)
                {
                    return slot;
                }

                slot = (slot + 1) & _mask;
            }

            Used[slot] = true;
            Ids[slot] = id;
            _count++;
            return slot;
        }

        private void Grow()
        {
            int[] ids = Ids;
            bool[] used = Used;
            Matrix4x4[] world = World;
            sbyte[] level = Level;
            int[] poseFrame = PoseFrame;
            uint[] joints = Joints;
            uint[] scales = Scales;
            uint[] morphs = Morphs;
            int size = Ids.Length * 2;
            Ids = new int[size];
            Used = new bool[size];
            World = new Matrix4x4[size];
            Level = new sbyte[size];
            PoseFrame = new int[size];
            Joints = new uint[size];
            Scales = new uint[size];
            Morphs = new uint[size];
            _mask = size - 1;
            _count = 0;
            for (int old = 0; old < ids.Length; old++)
            {
                if (!used[old])
                {
                    continue;
                }

                int slot = Insert(ids[old]);
                World[slot] = world[old];
                Level[slot] = level[old];
                PoseFrame[slot] = poseFrame[old];
                Joints[slot] = joints[old];
                Scales[slot] = scales[old];
                Morphs[slot] = morphs[old];
            }
        }

        // Fibonacci hashing spreads ids that count up one by one across the table.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int Hash(int id)
        {
            uint mixed = (uint)id * 2654435769u;
            return (int)(mixed >> 7);
        }
    }
}
