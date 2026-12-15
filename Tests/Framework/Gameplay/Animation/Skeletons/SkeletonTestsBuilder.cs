using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Tests.Skeletons;

/// <summary>Writes a skeleton file joint by joint and reads it, as a game loads one.</summary>
public sealed class SkeletonTestsBuilder
{
    private readonly SkeletonFile _file = new SkeletonFile();

    /// <summary>A small body: a root, a pelvis 1 m up, a spine, arms out to each side with hands, and legs down.</summary>
    public SkeletonTestsBuilder WithBody()
    {
        return WithJoint("root", null, Vector3.Zero)
            .WithJoint("pelvis", "root", new Vector3(0, 1, 0))
            .WithJoint("spine", "pelvis", new Vector3(0, 0.3f, 0))
            .WithJoint("arm_l", "spine", new Vector3(0.2f, 0.2f, 0))
            .WithJoint("hand_l", "arm_l", new Vector3(0.5f, 0, 0))
            .WithJoint("arm_r", "spine", new Vector3(-0.2f, 0.2f, 0))
            .WithJoint("hand_r", "arm_r", new Vector3(-0.5f, 0, 0))
            .WithJoint("leg_l", "pelvis", new Vector3(0.1f, 0, 0))
            .WithJoint("leg_r", "pelvis", new Vector3(-0.1f, 0, 0));
    }

    public SkeletonTestsBuilder WithJoint(string name, string? parent, Vector3 translation, Quaternion? rotation = null)
    {
        SkeletonFileJoint joint = new SkeletonFileJoint() { Name = name, Parent = parent, Translation = translation, Rotation = rotation ?? Quaternion.Identity };
        _file.Joints.Add(joint);
        return this;
    }

    public SkeletonTestsBuilder WithBranch(string mask, string joint, float weight)
    {
        SkeletonFileMask entry = GetMask(mask);
        entry.Branches[joint] = weight;
        return this;
    }

    public SkeletonTestsBuilder WithMaskJoint(string mask, string joint, float weight)
    {
        SkeletonFileMask entry = GetMask(mask);
        entry.Joints[joint] = weight;
        return this;
    }

    public SkeletonTestsBuilder WithMirrorPair(string left, string right)
    {
        _file.Mirror.Pairs[left] = right;
        return this;
    }

    public SkeletonTestsBuilder WithTranslated(params string[] patterns)
    {
        _file.Translated = new List<string>(patterns);
        return this;
    }

    public Skeleton Build()
    {
        return Skeleton.FromFile(_file);
    }

    /// <summary>The engine's default humanoid, as the content build copies it beside the tests.</summary>
    public static Skeleton LoadHumanoid()
    {
        return Load("Humanoid.fvskeleton");
    }

    /// <summary>The engine's Mixamo skeleton, as the content build copies it beside the tests.</summary>
    public static Skeleton LoadMixamo()
    {
        return Load("Mixamo.fvskeleton");
    }

    private static Skeleton Load(string name)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Content", "Engine", "Animation", name);
        using FileStream stream = File.OpenRead(path);
        SkeletonFile file = SkeletonFile.Read(stream, path);
        return Skeleton.FromFile(file);
    }

    private SkeletonFileMask GetMask(string mask)
    {
        if (!_file.Masks.TryGetValue(mask, out SkeletonFileMask? entry))
        {
            entry = new SkeletonFileMask();
            _file.Masks.Add(mask, entry);
        }

        return entry;
    }
}
