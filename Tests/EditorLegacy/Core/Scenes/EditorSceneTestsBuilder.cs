using System.Numerics;
using System.Text.Json;

using Arch.Core;

using FlickerVoid.EditorLegacy.Core.Scenes;
using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Compression;
using FlickerVoid.EngineLegacy.Animation.Serialization;
using FlickerVoid.EngineLegacy.Animation.Skeletons;

using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Loop;
using FlickerVoid.EngineLegacy.Runtime.Scenes;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EditorLegacy.Core.Tests.Scenes;

/// <summary>Builds the edited scene over scene files in a temporary content folder.</summary>
internal sealed class EditorSceneTestsBuilder : IDisposable
{
    /// <summary>A model whose rig has a root and a bone a metre above it, which its Slide take moves a metre along X over a second.</summary>
    public const string Slider = "Slider.glb";

    /// <summary>A model whose rig reaches with one arm (<see cref="WithReacher"/>).</summary>
    public const string Reacher = "Reacher.glb";

    public const string ReacherCharacter = "Reacher.fvcharacter";

    public const string ReacherLimb = "Arm";

    private readonly string _contentFolder;

    public EditorSceneTestsBuilder()
        : this([])
    {
    }

    public EditorSceneTestsBuilder(IReadOnlyList<IGameModule> modules)
    {
        string folderName = Path.GetRandomFileName();
        _contentFolder = Path.Combine(Path.GetTempPath(), folderName);
        Directory.CreateDirectory(_contentFolder);
        Scene = new EditorScene(NullLoggerFactory.Instance, new ContentManager(_contentFolder), modules);
    }

    public EditorScene Scene { get; }

    public EditorSceneTestsBuilder WithScene(string path, string json)
    {
        return WithFile(path, json);
    }

    /// <summary>Writes a text file into the content folder, such as a file a module's meshes are made from.</summary>
    public EditorSceneTestsBuilder WithFile(string path, string text)
    {
        string fullPath = Path.Combine(_contentFolder, path);
        string folder = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(folder);
        File.WriteAllText(fullPath, text);
        return this;
    }

    /// <summary>Writes <see cref="Slider"/>'s rig, as the content build would.</summary>
    public EditorSceneTestsBuilder WithSlider()
    {
        string[] joints = ["root", "bone"];
        int[] parents = [-1, 0];
        JointTransform[] rest = [JointTransform.Identity, JointTransform.Identity with { Translation = Vector3.UnitY }];
        const int frameCount = 31;
        JointTransform[] frames = new JointTransform[frameCount * joints.Length];
        for (int frame = 0; frame < frameCount; frame++)
        {
            Vector3 moved = new(frame / 30f, 1, 0);
            frames[frame * joints.Length] = rest[0];
            frames[(frame * joints.Length) + 1] = rest[1] with { Translation = moved };
        }

        RawClip raw = new() { Name = "Slide", FrameRate = 30, FrameCount = frameCount, Joints = joints, Parents = parents, Rest = rest, Frames = frames };
        ClipOptions options = new() { RootMotion = RootMotionMode.None, Compression = CompressionSettings.Fine };
        Clip slide = ClipCompressor.Compress(raw, options);
        JointTransform[] inverseBinds = [JointTransform.Identity, rest[1].Inverse()];
        Rig rig = new() { Names = joints, Parents = parents, Rest = rest, InverseBinds = inverseBinds, Takes = [slide], Radii = [0, 0.5f] };
        string path = Path.Combine(_contentFolder, Rig.GetPath(Slider));
        using FileStream stream = File.Create(path);
        RigFile.Write(rig, stream);
        return this;
    }

    /// <summary>
    /// Writes <see cref="Reacher"/>'s rig, as the content build would, and its character file (<see cref="ReacherCharacter"/>): a root,
    /// a shoulder 1.2 m up and 0.2 m to its left, an elbow and a hand each 0.3 m below, the shoulder to the hand its limb
    /// <see cref="ReacherLimb"/>, 0.6 m long; no takes.
    /// </summary>
    public EditorSceneTestsBuilder WithReacher()
    {
        string[] joints = ["root", "shoulder", "elbow", "hand"];
        int[] parents = [-1, 0, 1, 2];
        JointTransform below = JointTransform.Identity with { Translation = new Vector3(0, -0.3f, 0) };
        JointTransform shoulder = JointTransform.Identity with { Translation = new Vector3(0.2f, 1.2f, 0) };
        JointTransform[] rest = [JointTransform.Identity, shoulder, below, below];
        JointTransform[] inverseBinds = new JointTransform[joints.Length];
        Vector3 at = Vector3.Zero;
        for (int joint = 0; joint < joints.Length; joint++)
        {
            at += rest[joint].Translation;
            inverseBinds[joint] = JointTransform.Identity with { Translation = -at };
        }

        Rig rig = new() { Names = joints, Parents = parents, Rest = rest, InverseBinds = inverseBinds, Radii = [0, 0.1f, 0.1f, 0.1f] };
        string path = Path.Combine(_contentFolder, Rig.GetPath(Reacher));
        using (FileStream stream = File.Create(path))
        {
            RigFile.Write(rig, stream);
        }

        CharacterFile character = new();
        character.Ik.Limbs[ReacherLimb] = new CharacterLimb { Root = "shoulder", End = "hand" };
        string json = JsonSerializer.Serialize(character, AnimationJsonContext.Default.CharacterFile);
        return WithFile(ReacherCharacter, json);
    }

    /// <summary>Opens the scene file and returns its first entity.</summary>
    public Entity Open(string path)
    {
        Scene.Open(path);
        Entity first = default;
        bool found = false;
        Scene.Game.World.Query(new QueryDescription(), (Entity entity) =>
        {
            if (!found)
            {
                first = entity;
                found = true;
            }
        });
        return first;
    }

    /// <summary>The component scene files add under the name.</summary>
    public SceneComponent FindComponent(string name)
    {
        return Scene.Game.Spawner.Components.Single(component => component.Name == name);
    }

    public string ReadScene(string path)
    {
        string fullPath = Path.Combine(_contentFolder, path);
        return File.ReadAllText(fullPath).ReplaceLineEndings("\n");
    }

    public void Dispose()
    {
        Scene.Dispose();
        Directory.Delete(_contentFolder, recursive: true);
    }
}
