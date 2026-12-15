using System;
using System.IO;
using System.Numerics;
using System.Text;
using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Presentation.Graphics.Tests;

/// <summary>
/// The arm the skinned tests draw, written as the content build would write it: a skeleton of a root and an arm a metre above
/// it, the rig beside its model, the model (a 0.4 m box on each joint, each skinned whole to its joint) and two clips of a
/// second, <c>Arm/Still</c> holding the arm at rest and <c>Arm/Swing</c> turning it a quarter turn about Z and back.
/// </summary>
public static class ArmFiles
{
    public const string Still = "Arm/Still.slclip";
    public const string Swing = "Arm/Swing.slclip";

    // The farthest corner of a joint's 0.4 m box from the joint.
    private const float BoxReach = 0.3465f;

    private const string SkeletonJson = """
        {
          "joints": [
            { "name": "root" },
            { "name": "arm", "parent": "root", "translation": [0, 1, 0] }
          ]
        }
        """;

    public static void Add(MemoryFileSource files)
    {
        files.Add(RenderManagerTestsBuilder.ArmSkeleton, SkeletonJson);
        Skeleton skeleton = ReadSkeleton();
        files.Add(Rig.GetPath(RenderManagerTestsBuilder.ArmModel), RigBytes(skeleton));
        files.Add(MeshTable.GetBuiltPath(RenderManagerTestsBuilder.ArmModel), ModelBytes());
        files.Add(Still + AnimationLibrary.BuiltClipSuffix, ClipBytes(skeleton, 0));
        files.Add(Swing + AnimationLibrary.BuiltClipSuffix, ClipBytes(skeleton, MathF.PI / 2));
    }

    public static AnimatorDescription Playing(string clip)
    {
        AnimatorDescription description = new AnimatorDescription();
        description.Model = RenderManagerTestsBuilder.ArmModel;
        description.Skeleton = RenderManagerTestsBuilder.ArmSkeleton;
        description.Plays[AnimatorDescription.FullBody] = clip;
        description.MeasureMotion = false;
        return description;
    }

    private static Skeleton ReadSkeleton()
    {
        using MemoryStream stream = new MemoryStream(Encoding.UTF8.GetBytes(SkeletonJson));
        SkeletonFile file = SkeletonFile.Read(stream, RenderManagerTestsBuilder.ArmSkeleton);
        return Skeleton.FromFile(file);
    }

    private static byte[] RigBytes(Skeleton skeleton)
    {
        int joints = skeleton.JointCount;
        Rig rig = new Rig();
        rig.Names = new string[joints];
        rig.Parents = skeleton.Parents.ToArray();
        rig.Rest = skeleton.RestPose.ToArray();
        rig.InverseBinds = new JointTransform[joints];
        rig.Radii = new float[joints];
        rig.Skeleton = RenderManagerTestsBuilder.ArmSkeleton;
        ReadOnlySpan<JointTransform> model = skeleton.ModelRestPose;
        for (int joint = 0; joint < joints; joint++)
        {
            rig.Names[joint] = skeleton.Names[joint];
            rig.InverseBinds[joint] = model[joint].Inverse();
            rig.Radii[joint] = BoxReach;
        }

        using MemoryStream stream = new MemoryStream();
        RigFile.Write(rig, stream);
        return stream.ToArray();
    }

    // A box on each joint, every corner of it weighed wholly to its joint: four joint numbers of 16 bits, then four weights of a byte.
    private static byte[] ModelBytes()
    {
        ModelFileWriter model = new ModelFileWriter();
        for (int joint = 0; joint < 2; joint++)
        {
            Vector3[] positions = new Vector3[Boxes.VertexCount];
            Vector3[] normals = new Vector3[Boxes.VertexCount];
            uint[] indices = new uint[Boxes.IndexCount];
            Vector3 center = new Vector3(0, joint, 0);
            Boxes.Write(center, new Vector3(0.4f), positions, normals, indices, 0);
            ModelFileWriter.Part part = model.Add(positions, indices);
            part.Normals = normals;
            byte[] skin = new byte[Boxes.VertexCount * 12];
            for (int vertex = 0; vertex < Boxes.VertexCount; vertex++)
            {
                int at = vertex * 12;
                skin[at] = (byte)joint;
                skin[at + 8] = 255;
            }

            part.Skin = skin;
        }

        return model.Write();
    }

    private static byte[] ClipBytes(Skeleton skeleton, float turn)
    {
        const float frameRate = 30;
        int joints = skeleton.JointCount;
        int frames = 31;
        RawClip clip = new RawClip();
        clip.Name = "Arm";
        clip.FrameRate = frameRate;
        clip.FrameCount = frames;
        clip.Joints = new string[joints];
        clip.Parents = skeleton.Parents.ToArray();
        clip.Rest = skeleton.RestPose.ToArray();
        clip.Frames = new JointTransform[joints * frames];
        for (int joint = 0; joint < joints; joint++)
        {
            clip.Joints[joint] = skeleton.Names[joint];
        }

        for (int frame = 0; frame < frames; frame++)
        {
            Span<JointTransform> pose = clip.Frames.AsSpan(frame * joints, joints);
            clip.Rest.AsSpan().CopyTo(pose);
            float angle = turn * MathF.Sin(frame / (float)(frames - 1) * MathF.PI);
            JointTransform rest = pose[1];
            Quaternion rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, angle);
            pose[1] = new JointTransform(rotation, rest.Translation, rest.Scale);
        }

        ClipOptions options = new ClipOptions();
        options.RootMotion = RootMotionMode.None;
        Clip compressed = ClipCompressor.Compress(clip, options);
        using MemoryStream stream = new MemoryStream();
        ClipBinary.Write(compressed, stream);
        return stream.ToArray();
    }
}
