using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Straylight.Framework.Gameplay.Animation.BlendSpaces;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Graphs.Nodes;
using Straylight.Framework.Gameplay.Animation.Poses;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Gameplay.Animation.Tests.Clips;
using Straylight.Framework.Gameplay.Animation.Tests.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Tests.BlendSpaces;

/// <summary>
/// Builds a blend space file over clips of the small test body, as the content finds them by path: a still pose for any clip
/// not made otherwise, or a walk whose root travels at a velocity while an arm swings once a loop. Weighs points in the built
/// blend space, binds it to the body and plays it in pose graphs.
/// </summary>
internal sealed class BlendSpaceTestsBuilder : IAnimationAssets
{
    public const string SpacePath = "Test.slblend";

    private readonly BlendSpaceFile _file = new();
    private readonly Dictionary<string, Clip> _clips = new(StringComparer.Ordinal);
    private BlendSpace? _built;

    public BlendSpaceTestsBuilder()
    {
        Body = new Body(new SkeletonTestsBuilder().WithBody().Build());
    }

    public Body Body { get; }

    public BlendSpaceFile File => _file;

    /// <summary>The kinds the blend space is built with, such as the ways to find a clip's phases.</summary>
    public AnimationTypes Types { get; } = new();

    public BlendSpaceTestsBuilder WithAxis(string name, BlendSpaceMeasure measure = BlendSpaceMeasure.None, float? minimum = null, float? maximum = null)
    {
        _file.Axes.Add(new BlendSpaceAxis { Name = name, Measure = measure, Minimum = minimum, Maximum = maximum });
        return this;
    }

    public BlendSpaceTestsBuilder WithClip(string path, Clip clip)
    {
        _clips[path] = clip;
        return this;
    }

    public BlendSpaceTestsBuilder WithClip(string path, Func<ClipCompressorTestsBuilder, ClipCompressorTestsBuilder> shape)
    {
        ClipCompressorTestsBuilder builder = new();
        _clips[path] = shape(builder).Build();
        return this;
    }

    /// <summary>
    /// A looping clip <paramref name="frames"/> long at 30 a second whose root travels at the velocity, its root motion kept as the
    /// mode says, its left arm swinging once a loop, with the events.
    /// </summary>
    public BlendSpaceTestsBuilder WithWalk(string path, Vector3 velocity, int frames = 31, RootMotionMode mode = RootMotionMode.Mover, params ClipEvent[] events)
    {
        float loops = 30f / (frames - 1);
        ClipOptions options = new() { RootMotion = mode, Events = events };
        return WithClip(path, clip => clip.WithFrames(frames).WithRootTravel(velocity).WithSwing("arm_l", Vector3.UnitZ, 1, loops).WithOptions(options));
    }

    /// <summary>An example of the clip at the position, a value per axis and null where the axis measures it; a still clip unless made before.</summary>
    public BlendSpaceTestsBuilder WithExample(string clip, params float?[] position)
    {
        if (!_clips.ContainsKey(clip))
        {
            WithClip(clip, still => still.WithFrames(31));
        }

        _file.Examples.Add(new BlendSpaceExample { Clip = clip, Position = [.. position] });
        return this;
    }

    /// <summary>An example of the clip played at the rate, at the position as <see cref="WithExample"/> places it.</summary>
    public BlendSpaceTestsBuilder WithExampleAtRate(string clip, float rate, params float?[] position)
    {
        WithExample(clip, position);
        _file.Examples[^1].Rate = rate;
        return this;
    }

    /// <summary>A still example at each point, its clip named after its place in the list.</summary>
    public BlendSpaceTestsBuilder WithExamplesAt(params float[][] points)
    {
        foreach (float[] point in points)
        {
            float?[] position = [.. point.Select(static value => (float?)value)];
            WithExample($"Example{_file.Examples.Count}.slclip", position);
        }

        return this;
    }

    public BlendSpaceTestsBuilder WithFace(params int[] examples)
    {
        _file.Faces ??= [];
        _file.Faces.Add(examples);
        return this;
    }

    /// <summary>Makes the file faulty in the named way, for the build to refuse.</summary>
    public BlendSpaceTestsBuilder WithFault(string fault)
    {
        switch (fault)
        {
            case "NoAxes":
                return WithExample("Idle.slclip");
            case "FourAxes":
                return WithAxis("A").WithAxis("B").WithAxis("C").WithAxis("D").WithExamplesAt([0, 0, 0, 0], [1, 1, 1, 1]);
            case "SameAxis":
                return WithAxis("Speed").WithAxis("Speed").WithExamplesAt([0, 0], [1, 0], [0, 1]);
            case "NoExamples":
                return WithAxis("Speed");
            case "MissingClip":
                _file.Examples.Add(new BlendSpaceExample { Clip = "Missing.slclip", Position = [0] });
                return WithAxis("Speed").WithExamplesAt([1]);
            case "Unmeasured":
                return WithAxis("Lean").WithExample("Idle.slclip").WithExamplesAt([1]);
            case "TooManyPlaces":
                return WithAxis("Speed").WithExamplesAt([0, 1], [1]);
            case "SamePlace":
                return WithAxis("Speed").WithExamplesAt([0], [1], [1]);
            case "OneLine":
                return WithAxis("Speed").WithAxis("Direction").WithExamplesAt([0, 0], [1, 1], [2, 2]);
            case "OnePlace":
                return WithAxis("Speed").WithAxis("Direction").WithExamplesAt([0, 5], [1, 5]);
            case "FaceSize":
                return WithAxis("Speed").WithAxis("Direction").WithExamplesAt([0, 0], [1, 0], [0, 1]).WithFace(0, 1);
            default:
                return WithAxis("Speed").WithAxis("Direction").WithExamplesAt([0, 0], [1, 0], [0, 1]).WithFace(0, 1, 3);
        }
    }

    public BlendSpace Build()
    {
        _built = BlendSpace.Build(SpacePath, _file, this, Types);
        return _built;
    }

    public BlendSpaceBinding Bind()
    {
        BlendSpace space = _built ?? Build();
        return new BlendSpaceBinding(space, Body);
    }

    /// <summary>A graph of one scope to play blend spaces into.</summary>
    public PoseGraphInstance BuildScopeGraph()
    {
        PoseGraphFile file = new() { Skeleton = "Body.slskeleton", Scopes = ["FullBody"] };
        file.Nodes.Add(new ScopeNode { Id = "body", Scope = "FullBody" });
        file.Nodes.Add(new OutputNode { Id = "output" });
        file.Links.Add(new GraphLink { From = "body", To = "output", Input = "Pose" });
        PoseGraph graph = PoseGraph.Compile(file, Body, this);
        return new PoseGraphInstance(graph);
    }

    /// <summary>A graph playing the blend space in a node, each of its axes read from the parameter of the axis's name.</summary>
    public PoseGraphInstance BuildNodeGraph()
    {
        PoseGraphFile file = new() { Skeleton = "Body.slskeleton" };
        file.Nodes.Add(new BlendSpaceNode { Id = "space", BlendSpace = SpacePath });
        foreach (BlendSpaceAxis axis in _file.Axes)
        {
            file.Nodes.Add(new ParameterNode { Id = axis.Name, Name = axis.Name });
            file.Links.Add(new GraphLink { From = axis.Name, To = "space", Input = axis.Name });
        }

        file.Nodes.Add(new OutputNode { Id = "output" });
        file.Links.Add(new GraphLink { From = "space", To = "output", Input = "Pose" });
        PoseGraph graph = PoseGraph.Compile(file, Body, this);
        return new PoseGraphInstance(graph);
    }

    /// <summary>The clip's pose at the time, sampled straight from it.</summary>
    public PoseBuffer Sample(string clip, float time)
    {
        ClipBinding binding = new(_clips[clip], Body);
        PoseBuffer pose = Body.CreatePose();
        ClipSampler.Sample(binding, time, pose);
        return pose;
    }

    public static float[] Weigh(BlendSpace space, params float[] point)
    {
        float[] weights = new float[space.ExampleCount];
        space.Weigh(point, weights);
        return weights;
    }

    /// <summary>The examples' weights at the point summed by clip, the clips in the order the file first names them.</summary>
    public static float[] WeighClips(BlendSpace space, params float[] point)
    {
        float[] weights = Weigh(space, point);
        float[] clips = new float[space.Clips.Count];
        for (int example = 0; example < weights.Length; example++)
        {
            clips[space.GetClipIndex(example)] += weights[example];
        }

        return clips;
    }

    /// <summary>Where the examples place the point by weight: the sum of their positions times their weights, an axis at a time.</summary>
    public static float[] Place(BlendSpace space, float[] weights)
    {
        float[] place = new float[space.Axes.Count];
        for (int example = 0; example < weights.Length; example++)
        {
            for (int axis = 0; axis < place.Length; axis++)
            {
                place[axis] += weights[example] * space.GetPosition(example, axis);
            }
        }

        return place;
    }

    Clip? IAnimationAssets.FindClip(string path) => _clips.GetValueOrDefault(path);

    BlendSpace? IAnimationAssets.FindBlendSpace(string path) => path == SpacePath ? _built ?? Build() : null;
}
