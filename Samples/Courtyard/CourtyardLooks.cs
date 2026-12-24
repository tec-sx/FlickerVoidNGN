using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Services.Mathematics;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Animation.Skeletons;

namespace Straylight.Samples.Courtyard;

/// <summary>
/// The courtyard's models, made of blocks as the program starts and kept in memory where the content build would bake them, as a
/// sample has no content build: the ground, the cart, the crate, the bell on its post, the stress yard's lantern post and wall, and the keepers' body, a block on each bone
/// skinned wholly to its joint, in three colours (tunic, skin, legs), and how far each joint's blocks reach, which the rig keeps.
/// </summary>
public static class CourtyardLooks
{
    private static readonly Vector4 Stone = new Vector4(0.42f, 0.39f, 0.35f, 1);
    private static readonly Vector4 Wood = new Vector4(0.46f, 0.3f, 0.17f, 1);
    private static readonly Vector4 Iron = new Vector4(0.2f, 0.19f, 0.18f, 1);
    private static readonly Vector4 Bronze = new Vector4(0.62f, 0.45f, 0.2f, 1);
    private static readonly Vector4 Red = new Vector4(0.62f, 0.08f, 0.06f, 1);
    private static readonly Vector4 Tunic = new Vector4(0.24f, 0.33f, 0.5f, 1);
    private static readonly Vector4 Skin = new Vector4(0.78f, 0.58f, 0.45f, 1);
    private static readonly Vector4 Legs = new Vector4(0.25f, 0.2f, 0.17f, 1);

    /// <summary>Adds the models and gives, for each of the keeper's joints, the farthest corner of its blocks from it.</summary>
    public static float[] Add(Skeleton keeper, MemoryFileSource files)
    {
        BlockModel ground = new BlockModel();
        ground.Begin(Stone);
        ground.Box(Vector3.Zero, new Vector3(24, 1, 24), -1);
        Write(files, "Models/Ground.glb", ground);

        // The cart's body is its bed and four wheels, inside its box of 2.4 by 1.2 by 1 m about its place.
        BlockModel cart = new BlockModel();
        cart.Begin(Wood);
        cart.Box(new Vector3(0, 0.2f, 0), new Vector3(2.4f, 0.5f, 0.9f), -1);
        cart.Box(new Vector3(-1.15f, 0.65f, 0), new Vector3(0.1f, 0.4f, 0.9f), -1);
        cart.Box(new Vector3(1.15f, 0.65f, 0), new Vector3(0.1f, 0.4f, 0.9f), -1);
        cart.Begin(Iron);
        cart.Box(new Vector3(-0.7f, -0.25f, 0.45f), new Vector3(0.7f, 0.7f, 0.1f), -1);
        cart.Box(new Vector3(0.7f, -0.25f, 0.45f), new Vector3(0.7f, 0.7f, 0.1f), -1);
        cart.Box(new Vector3(-0.7f, -0.25f, -0.45f), new Vector3(0.7f, 0.7f, 0.1f), -1);
        cart.Box(new Vector3(0.7f, -0.25f, -0.45f), new Vector3(0.7f, 0.7f, 0.1f), -1);
        Write(files, "Models/Cart.glb", cart);

        BlockModel crate = new BlockModel();
        crate.Begin(Wood);
        crate.Box(Vector3.Zero, new Vector3(0.8f), -1);
        Write(files, "Models/Crate.glb", crate);

        // An apple as it lies in a hand, its place its middle.
        BlockModel apple = new BlockModel();
        apple.Begin(Red);
        apple.Box(Vector3.Zero, new Vector3(0.08f, 0.06f, 0.08f), -1);
        apple.Box(Vector3.Zero, new Vector3(0.06f, 0.08f, 0.06f), -1);
        apple.Begin(Wood);
        apple.Box(new Vector3(0, 0.05f, 0), new Vector3(0.012f, 0.03f, 0.012f), -1);
        Write(files, "Models/Apple.glb", apple);

        // The bell's place is the middle of its yard, 1 m up: a post from the ground, an arm and the bell under it.
        BlockModel bell = new BlockModel();
        bell.Begin(Wood);
        bell.Box(new Vector3(0, 0.3f, 0), new Vector3(0.18f, 2.6f, 0.18f), -1);
        bell.Box(new Vector3(0.35f, 1.5f, 0), new Vector3(0.9f, 0.12f, 0.12f), -1);
        bell.Begin(Bronze);
        bell.Box(new Vector3(0.6f, 1.22f, 0), new Vector3(0.34f, 0.4f, 0.34f), -1);
        Write(files, "Models/Bell.glb", bell);

        // The stress yard's lantern post, 2.6 m high about its middle, its lamp 1 m above it; and a stretch of wall 4 m long, 3 m high.
        BlockModel post = new BlockModel();
        post.Begin(Iron);
        post.Box(Vector3.Zero, new Vector3(0.12f, 2.6f, 0.12f), -1);
        post.Box(new Vector3(0, 1f, 0), new Vector3(0.3f, 0.3f, 0.3f), -1);
        Write(files, "Models/Post.glb", post);

        BlockModel wall = new BlockModel();
        wall.Begin(Stone);
        wall.Box(Vector3.Zero, new Vector3(4, 3, 0.4f), -1);
        wall.Begin(Wood);
        wall.Box(new Vector3(0, 1.6f, 0), new Vector3(4.2f, 0.2f, 0.6f), -1);
        Write(files, "Models/Wall.glb", wall);

        float[] reach = new float[keeper.JointCount];
        BlockModel body = MakeKeeper(keeper, reach);
        Write(files, KeeperBody.Model, body);
        return reach;
    }

    // A block on each bone, from its joint toward the next: where the skeleton rests, in the model's space.
    private static BlockModel MakeKeeper(Skeleton skeleton, float[] reach)
    {
        ReadOnlySpan<JointTransform> rest = skeleton.ModelRestPose;
        BlockModel body = new BlockModel();
        body.Begin(Tunic);
        Bone(body, skeleton, rest, reach, "pelvis", new Vector3(0, 0.1f, 0), new Vector3(0.34f, 0.24f, 0.2f));
        Bone(body, skeleton, rest, reach, "spine", new Vector3(0, 0.12f, 0), new Vector3(0.36f, 0.26f, 0.22f));
        Bone(body, skeleton, rest, reach, "chest", new Vector3(0, 0.15f, 0), new Vector3(0.44f, 0.32f, 0.25f));
        Bone(body, skeleton, rest, reach, "upperarm_l", new Vector3(0.02f, -0.15f, 0), new Vector3(0.12f, 0.32f, 0.12f));
        Bone(body, skeleton, rest, reach, "upperarm_r", new Vector3(-0.02f, -0.15f, 0), new Vector3(0.12f, 0.32f, 0.12f));
        Bone(body, skeleton, rest, reach, "lowerarm_l", new Vector3(0, -0.13f, 0), new Vector3(0.1f, 0.28f, 0.1f));
        Bone(body, skeleton, rest, reach, "lowerarm_r", new Vector3(0, -0.13f, 0), new Vector3(0.1f, 0.28f, 0.1f));
        body.Begin(Skin);
        Bone(body, skeleton, rest, reach, "head", new Vector3(0, 0.14f, 0.01f), new Vector3(0.22f, 0.26f, 0.24f));
        Bone(body, skeleton, rest, reach, "head", new Vector3(0, 0.12f, 0.15f), new Vector3(0.04f, 0.07f, 0.05f));
        Bone(body, skeleton, rest, reach, "hand_l", new Vector3(0, -0.06f, 0), new Vector3(0.08f, 0.12f, 0.09f));
        Bone(body, skeleton, rest, reach, "hand_r", new Vector3(0, -0.06f, 0), new Vector3(0.08f, 0.12f, 0.09f));
        body.Begin(Legs);
        Bone(body, skeleton, rest, reach, "thigh_l", new Vector3(0, -0.21f, 0), new Vector3(0.15f, 0.44f, 0.15f));
        Bone(body, skeleton, rest, reach, "thigh_r", new Vector3(0, -0.21f, 0), new Vector3(0.15f, 0.44f, 0.15f));
        Bone(body, skeleton, rest, reach, "calf_l", new Vector3(0, -0.2f, 0), new Vector3(0.12f, 0.4f, 0.12f));
        Bone(body, skeleton, rest, reach, "calf_r", new Vector3(0, -0.2f, 0), new Vector3(0.12f, 0.4f, 0.12f));
        Bone(body, skeleton, rest, reach, "foot_l", new Vector3(0, -0.04f, 0.06f), new Vector3(0.11f, 0.08f, 0.24f));
        Bone(body, skeleton, rest, reach, "foot_r", new Vector3(0, -0.04f, 0.06f), new Vector3(0.11f, 0.08f, 0.24f));
        return body;
    }

    private static void Bone(BlockModel body, Skeleton skeleton, ReadOnlySpan<JointTransform> rest, float[] reach, string name, Vector3 offset, Vector3 size)
    {
        int joint = skeleton.Find(name);
        Vector3 center = rest[joint].Translation + offset;
        body.Box(center, size, joint);
        Vector3 corner = Vector3.Abs(offset) + (size / 2);
        reach[joint] = MathF.Max(reach[joint], corner.Length());
    }

    private static void Write(MemoryFileSource files, string model, BlockModel blocks)
    {
        ModelFileWriter writer = blocks.ToWriter();
        string path = MeshTable.GetBuiltPath(model);
        files.Add(path, writer.Write());
    }

    /// <summary>Blocks gathered into parts, one a colour; a block weighed wholly to one joint, or to none when the joint is -1.</summary>
    private sealed class BlockModel
    {
        // A face's normal, then two axes along it whose cross product is the normal.
        private static readonly Vector3[] Faces = new Vector3[]
        {
            Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ,
            -Vector3.UnitX, Vector3.UnitZ, Vector3.UnitY,
            Vector3.UnitY, Vector3.UnitZ, Vector3.UnitX,
            -Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ,
            Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY,
            -Vector3.UnitZ, Vector3.UnitY, Vector3.UnitX,
        };

        private readonly List<Block> _parts = new List<Block>();
        private Block? _part;

        public void Begin(Vector4 color)
        {
            _part = new Block();
            _part.Color = color;
            _parts.Add(_part);
        }

        public void Box(Vector3 center, Vector3 size, int joint)
        {
            Block part = _part!;
            Vector3 half = size / 2;
            for (int face = 0; face < 6; face++)
            {
                Vector3 normal = Faces[face * 3];
                Vector3 u = Faces[(face * 3) + 1];
                Vector3 v = Faces[(face * 3) + 2];
                Vector3 middle = center + (normal * half);
                Vector3 alongU = u * half;
                Vector3 alongV = v * half;
                uint first = (uint)part.Positions.Count;
                part.Positions.Add(middle - alongU - alongV);
                part.Positions.Add(middle + alongU - alongV);
                part.Positions.Add(middle + alongU + alongV);
                part.Positions.Add(middle - alongU + alongV);
                for (int corner = 0; corner < 4; corner++)
                {
                    part.Normals.Add(normal);
                    part.Joints.Add(joint);
                }

                part.Indices.Add(first);
                part.Indices.Add(first + 2);
                part.Indices.Add(first + 1);
                part.Indices.Add(first);
                part.Indices.Add(first + 3);
                part.Indices.Add(first + 2);
            }

            if (joint >= 0)
            {
                part.Skinned = true;
            }
        }

        public ModelFileWriter ToWriter()
        {
            ModelFileWriter writer = new ModelFileWriter();
            for (int index = 0; index < _parts.Count; index++)
            {
                Block block = _parts[index];
                Vector3[] positions = block.Positions.ToArray();
                uint[] indices = block.Indices.ToArray();
                ModelFileWriter.Part part = writer.Add(positions, indices);
                part.Normals = block.Normals.ToArray();
                part.Color = block.Color;
                if (block.Skinned)
                {
                    part.Skin = MakeSkin(block.Joints);
                }
            }

            return writer;
        }

        // Four joint numbers of 16 bits a vertex, then four weights of a byte: all of it on the first.
        private static byte[] MakeSkin(List<int> joints)
        {
            byte[] skin = new byte[joints.Count * 12];
            for (int vertex = 0; vertex < joints.Count; vertex++)
            {
                int at = vertex * 12;
                int joint = joints[vertex];
                skin[at] = (byte)(joint & 0xFF);
                skin[at + 1] = (byte)(joint >> 8);
                skin[at + 8] = 255;
            }

            return skin;
        }
    }

    private sealed class Block
    {
        public readonly List<Vector3> Positions = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        public readonly List<uint> Indices = new List<uint>();
        public readonly List<int> Joints = new List<int>();
        public Vector4 Color = Vector4.One;
        public bool Skinned;
    }
}
