using System.Numerics;

using Arch.Core;

using FlickerVoid.Editor.Core.Scenes;
using FlickerVoid.Engine.Animation.Clips;
using FlickerVoid.Engine.Animation.Compression;
using FlickerVoid.Engine.Animation.Skeletons;

using FlickerVoid.Engine.Runtime.Content;
using FlickerVoid.Engine.Runtime.Loop;
using FlickerVoid.Engine.Runtime.Scenes;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.Editor.Core.Tests.Scenes;

/// <summary>Builds the edited scene over scene files in a temporary content folder.</summary>
internal sealed class EditorSceneTestsBuilder : IDisposable
{
    /// <summary>A model whose rig has a root and a bone a metre above it, which its Slide take moves a metre along X over a second.</summary>
    public const string Slider = "Slider.glb";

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
