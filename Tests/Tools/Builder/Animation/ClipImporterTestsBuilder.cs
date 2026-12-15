using System.Numerics;

using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using FlickerVoid.Tools.Builder.Formats;
using FlickerVoid.Tools.Builder.Animation;
using FlickerVoid.Tools.Builder.Tests.Models;

using SharpGLTF.Schema2;

using Straylight.Framework.Gameplay.Animation.Poses;

namespace FlickerVoid.Tools.Builder.Tests.Animation;

/// <summary>
/// Builds an asset builder with the clip importer under test, over new temporary source and output folders that are deleted
/// when disposed, with models made by <see cref="GltfImporterTestsBuilder"/>, their import settings, and clip files in the source
/// folder.
/// </summary>
internal sealed class ClipImporterTestsBuilder : IDisposable
{
    private readonly AssetBuilderTestsBuilder _files = new();

    /// <summary>Writes a binary .glb.</summary>
    public ClipImporterTestsBuilder WithModel(string path, Action<GltfImporterTestsBuilder> build)
    {
        GltfImporterTestsBuilder model = new();
        build(model);
        ModelRoot root = model.BuildModel();
        string fullPath = Path.Combine(_files.SourceDirectory, path);
        root.SaveGLB(fullPath);
        return this;
    }

    /// <summary>Writes the model's import settings (<c>Name.glb.slimport</c>).</summary>
    public ClipImporterTestsBuilder WithModelSettings(string modelPath, string json)
    {
        string path = modelPath + ContentFiles.ModelSettings;
        _files.WriteSource(path, json);
        return this;
    }

    public ClipImporterTestsBuilder WithClip(string path, string json)
    {
        _files.WriteSource(path, json);
        return this;
    }

    public AssetBuilder Build() => new([new ClipImporter()]);

    public BuildReport BuildAll(AssetBuilder builder) => _files.BuildAll(builder);

    /// <summary>Reads the clip built from the clip file at <paramref name="path"/>.</summary>
    public Clip ReadClip(string path)
    {
        string builtPath = path + ContentFiles.BuiltClipSuffix;
        string fullPath = Path.Combine(_files.OutputDirectory, builtPath);
        using FileStream stream = File.OpenRead(fullPath);
        return ClipBinary.Read(stream);
    }

    /// <summary>The clip file as the build left it in the output, which the editor reads; null when it isn't there.</summary>
    public string? ReadOutputText(string path)
    {
        string fullPath = Path.Combine(_files.OutputDirectory, path);
        return File.Exists(fullPath) ? File.ReadAllText(fullPath) : null;
    }

    /// <summary>Where the clip built from the clip file puts the joint at the time, in its parent's space, on a body of the clip's own joints.</summary>
    public Vector3 SampleJoint(string path, string joint, float time)
    {
        Clip clip = ReadClip(path);
        Skeleton skeleton = Skeleton.FromRig(clip.Joints, clip.Parents, clip.SourceRest);
        Body body = new(skeleton, clip.SourceRest);
        ClipBinding binding = new(clip, body);
        PoseBuffer pose = new(skeleton.JointCount);
        ClipSampler.Sample(binding, time, pose);
        int index = skeleton.Find(joint);
        return new Vector3(pose.TranslationX[index], pose.TranslationY[index], pose.TranslationZ[index]);
    }

    public void Dispose()
    {
        _files.Dispose();
    }
}
