using System.Numerics;
using System.Text.Json;

using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.BlendSpaces;
using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Compression;
using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;
using FlickerVoid.EngineLegacy.Animation.Serialization;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Runtime.Data;

namespace FlickerVoid.EngineLegacy.Benchmarks.Animation;

/// <summary>
/// The engine's default humanoid with clips made for measuring, compressed as the content build compresses them: a walk at
/// 1.5 m/s and a run at 4 m/s that turn every joint, a wave of the arms and a breath of the spine; a blend space by speed between
/// the walk and the run; a mesh's rig bound to the skeleton where it rests; and the setup a humanoid plays them through, the
/// upper body's scope laid over the full body's with breathing added to the spine.
/// </summary>
internal sealed class HumanoidAssets : IAnimationAssets
{
    public const string SkeletonPath = "Humanoid" + SkeletonFile.Extension;

    public const string Mesh = "Human.glb";

    public const string Walk = "Walk" + ClipFile.Extension;

    public const string Run = "Run" + ClipFile.Extension;

    public const string Wave = "Wave" + ClipFile.Extension;

    public const string Breathe = "Breathe" + ClipFile.Extension;

    public const string Move = "Move" + BlendSpaceFile.Extension;

    public const string Setup = "Humanoid" + PoseGraphFile.Extension;

    public const string UpperBody = "UpperBody";

    private const float FrameRate = 30;

    private readonly Dictionary<string, Clip> _clips = new(StringComparer.Ordinal);
    private readonly string _skeletonSource;

    public HumanoidAssets()
    {
        _skeletonSource = Path.Combine(AppContext.BaseDirectory, "Content", "Engine", "Animation", SkeletonPath);
        using (FileStream stream = File.OpenRead(_skeletonSource))
        {
            SkeletonFile file = JsonSerializer.Deserialize(stream, AnimationJsonContext.Default.SkeletonFile)!;
            Skeleton = Skeleton.FromFile(file);
        }

        Body = new Body(Skeleton);
        AddClip(Walk, frameCount: 31, speed: 1.5f, static _ => true, amplitude: 0.4f);
        AddClip(Run, frameCount: 19, speed: 4, static _ => true, amplitude: 0.7f);
        AddClip(Wave, frameCount: 61, speed: 0, IsArm, amplitude: 0.5f);
        AddClip(Breathe, frameCount: 91, speed: 0, IsChest, amplitude: 0.05f);
        MoveFile = new BlendSpaceFile
        {
            Axes = [new BlendSpaceAxis { Name = "Speed", Measure = BlendSpaceMeasure.Speed }],
            Examples = [new BlendSpaceExample { Clip = Walk }, new BlendSpaceExample { Clip = Run }],
        };
        MoveSpace = BlendSpace.Build(Move, MoveFile, this);
        SetupFile = MakeSetup();
        Rig = MakeRig();
    }

    public Skeleton Skeleton { get; }

    public Body Body { get; }

    public BlendSpaceFile MoveFile { get; }

    public BlendSpace MoveSpace { get; }

    public PoseGraphFile SetupFile { get; }

    /// <summary>A mesh's rig of every joint of the skeleton, bound where it rests, each joint's skin reaching a tenth of a metre.</summary>
    public Rig Rig { get; }

    public Clip GetClip(string path) => _clips[path];

    public Clip? FindClip(string path) => _clips.GetValueOrDefault(path);

    public BlendSpace? FindBlendSpace(string path) => path == Move ? MoveSpace : null;

    /// <summary>Writes every asset into the folder as the content build lays them out, with the mesh's rig beside <see cref="Mesh"/>.</summary>
    public void Write(string folder, DataTypes types)
    {
        string rigPath = Rig.GetPath(Mesh);
        WriteFile(folder, rigPath, stream => RigFile.Write(Rig, stream));
        string skeletonCopy = Path.Combine(folder, SkeletonPath);
        File.Copy(_skeletonSource, skeletonCopy);
        foreach ((string path, Clip clip) in _clips)
        {
            WriteFile(folder, path + ClipBinary.BuiltSuffix, stream => ClipBinary.Write(clip, stream));
        }

        WriteFile(folder, Move, stream => JsonSerializer.Serialize(stream, MoveFile, AnimationJsonContext.Default.BlendSpaceFile));
        byte[] setup = PoseGraphFile.Write(SetupFile, types);
        string setupPath = Path.Combine(folder, Setup);
        File.WriteAllBytes(setupPath, setup);
    }

    private static void WriteFile(string folder, string path, Action<Stream> write)
    {
        string fullPath = Path.Combine(folder, path);
        using FileStream stream = File.Create(fullPath);
        write(stream);
    }

    private static PoseGraphFile MakeSetup()
    {
        PoseGraphFile file = new() { Skeleton = SkeletonPath, Scopes = [Animator.FullBody, UpperBody] };
        file.Nodes.Add(new ScopeNode { Id = "full", Scope = Animator.FullBody });
        file.Nodes.Add(new ScopeNode { Id = "upper", Scope = UpperBody });
        file.Nodes.Add(new BlendByMaskNode { Id = "layer", Mask = UpperBody });
        file.Nodes.Add(new ClipNode { Id = "breath", Clip = Breathe });
        file.Nodes.Add(new AdditiveNode { Id = "breathing", Mask = "Spine" });
        file.Nodes.Add(new OutputNode { Id = "output" });
        file.Links.Add(new GraphLink { From = "full", To = "layer", Input = "Base" });
        file.Links.Add(new GraphLink { From = "upper", To = "layer", Input = "Layer" });
        file.Links.Add(new GraphLink { From = "layer", To = "breathing", Input = "Base" });
        file.Links.Add(new GraphLink { From = "breath", To = "breathing", Input = "Add" });
        file.Links.Add(new GraphLink { From = "breathing", To = "output", Input = "Pose" });
        return file;
    }

    // A different axis for each joint, so no two turn alike.
    private static Vector3 Axis(int joint)
    {
        Vector3 axis = new(1 + (joint % 3), (joint % 5) - 2, (joint % 7) - 3);
        return Vector3.Normalize(axis);
    }

    private Rig MakeRig()
    {
        int joints = Skeleton.JointCount;
        JointTransform[] inverseBinds = new JointTransform[joints];
        for (int joint = 0; joint < joints; joint++)
        {
            inverseBinds[joint] = Skeleton.ModelRestPose[joint].Inverse();
        }

        float[] radii = new float[joints];
        Array.Fill(radii, 0.1f);
        return new Rig
        {
            Names = [.. Skeleton.Names],
            Parents = Skeleton.Parents.ToArray(),
            Rest = Skeleton.RestPose.ToArray(),
            InverseBinds = inverseBinds,
            Radii = radii,
        };
    }

    private bool IsArm(int joint)
    {
        string name = Skeleton.Names[joint];
        return name.StartsWith("clavicle", StringComparison.Ordinal) || name.Contains("arm", StringComparison.Ordinal) || name.StartsWith("hand", StringComparison.Ordinal);
    }

    private bool IsChest(int joint)
    {
        string name = Skeleton.Names[joint];
        return name.StartsWith("spine", StringComparison.Ordinal) || name.StartsWith("neck", StringComparison.Ordinal) || name.StartsWith("clavicle", StringComparison.Ordinal);
    }

    // A looping clip turning each joint the filter picks back and forth once, the root travelling forward at the speed.
    private void AddClip(string path, int frameCount, float speed, Func<int, bool> moves, float amplitude)
    {
        int joints = Skeleton.JointCount;
        JointTransform[] rest = Skeleton.RestPose.ToArray();
        JointTransform[] frames = new JointTransform[frameCount * joints];
        float duration = (frameCount - 1) / FrameRate;
        for (int frame = 0; frame < frameCount; frame++)
        {
            float time = frame / FrameRate;
            float cycle = MathF.Tau * time / duration;
            for (int joint = 0; joint < joints; joint++)
            {
                JointTransform value = rest[joint];
                if (joint == 0)
                {
                    value = value with { Translation = new Vector3(0, 0, speed * time) };
                }
                else if (moves(joint))
                {
                    float angle = amplitude * MathF.Sin(cycle + joint);
                    Vector3 axis = Axis(joint);
                    Quaternion turn = Quaternion.CreateFromAxisAngle(axis, angle);
                    value = value with { Rotation = value.Rotation * turn };
                }

                frames[(frame * joints) + joint] = value;
            }
        }

        RawClip raw = new()
        {
            Name = Path.GetFileNameWithoutExtension(path),
            FrameRate = FrameRate,
            FrameCount = frameCount,
            Joints = [.. Skeleton.Names],
            Parents = Skeleton.Parents.ToArray(),
            Rest = rest,
            Frames = frames,
        };
        RootMotionMode rootMotion = speed > 0 ? RootMotionMode.Mover : RootMotionMode.None;
        ClipOptions options = new() { RootMotion = rootMotion };
        _clips[path] = ClipCompressor.Compress(raw, options);
    }
}
