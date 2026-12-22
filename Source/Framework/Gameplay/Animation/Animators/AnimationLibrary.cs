using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Gameplay.Animation.BlendSpaces;
using Straylight.Framework.Gameplay.Animation.Actors;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Graphs.Nodes;
using Straylight.Framework.Gameplay.Animation.Logic;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Gameplay.Animation.Timelines;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Animators;

/// <summary>
/// Every animation file read so far, by path, through the Engine's Resource Manager: rigs, skeletons, built clips and models' takes,
/// blend spaces, setups, motion maps and actor files, and the setups compiled for each body. What can't be found or read is
/// logged once and kept as nothing; a changed file makes the library forget what was read from files of its kind, and moves
/// <see cref="Version"/> on, so the actors playing them are made again.
/// </summary>
public sealed class AnimationLibrary : IAnimationAssets, IDisposable
{
    /// <summary>A clip's source file; the content build makes <c>Name.slclip.bin</c> beside it, which is what is played.</summary>
    public const string ClipExtension = ".slclip";

    /// <summary>What the content build adds to a clip's path for the clip it builds from it.</summary>
    public const string BuiltClipSuffix = ".bin";

    private const char TakeSeparator = '#';

    private readonly ResourceManager _resources;
    private readonly TagRegistry _tags;
    private readonly RuleTypes _rules;
    private readonly AnimationTypes _types;
    private readonly LogCategory _log;
    private readonly ActorFiles _actorFiles;
    private readonly HashSet<string> _warned = new HashSet<string>(StringComparer.Ordinal);
    private readonly Dictionary<string, Rig?> _rigs = new Dictionary<string, Rig?>(ResourcePath.Comparer);
    private readonly Dictionary<string, RigPlayback?> _playbacks = new Dictionary<string, RigPlayback?>(ResourcePath.Comparer);
    private readonly Dictionary<string, Skeleton?> _skeletons = new Dictionary<string, Skeleton?>(ResourcePath.Comparer);
    private readonly Dictionary<string, Clip?> _clips = new Dictionary<string, Clip?>(StringComparer.Ordinal);
    private readonly Dictionary<string, BlendSpace?> _blendSpaces = new Dictionary<string, BlendSpace?>(ResourcePath.Comparer);
    private readonly Dictionary<string, PoseGraphFile?> _setupFiles = new Dictionary<string, PoseGraphFile?>(ResourcePath.Comparer);
    private readonly Dictionary<SetupKey, ActorSetup?> _setups = new Dictionary<SetupKey, ActorSetup?>();
    private readonly Dictionary<string, ActorFile?> _actors = new Dictionary<string, ActorFile?>(ResourcePath.Comparer);
    private readonly Dictionary<string, MotionMapFile?> _motionMaps = new Dictionary<string, MotionMapFile?>(ResourcePath.Comparer);
    private int _version;
    private int _filesRead;

    public AnimationLibrary(ResourceManager resources, TagRegistry tags, RuleTypes rules, AnimationTypes types, LogCategory log)
    {
        _resources = resources;
        _tags = tags;
        _rules = rules;
        _types = types;
        _log = log;
        _actorFiles = new ActorFiles(resources);
        _resources.Changed += HandleChanged;
    }

    /// <summary>Counts the changed files that made the library forget what it had read.</summary>
    public int Version
    {
        get
        {
            return _version;
        }
    }

    /// <summary>How many files it has read.</summary>
    internal int FilesRead
    {
        get
        {
            return _filesRead;
        }
    }

    public void Dispose()
    {
        _resources.Changed -= HandleChanged;
    }

    /// <summary>Reads the file when it is one of the library's, for a check of all the content; false for any other.</summary>
    public bool Check(string path)
    {
        switch (Path.GetExtension(path))
        {
            case ActorFile.Extension:
                FindActor(path);
                return true;
            case PoseGraphFile.Extension:
                FindSetupFile(path);
                return true;
            case MotionMapFile.Extension:
                FindMotions(path);
                return true;
            case BlendSpaceFile.Extension:
                FindBlendSpace(path);
                return true;
            case SkeletonFile.Extension:
                FindSkeleton(path);
                return true;
            case ClipExtension:
                FindClip(path);
                return true;
            default:
                return false;
        }
    }

    /// <summary>The model's rig (<c>Model.slrig</c> beside it), or null for a model without one.</summary>
    public Rig? FindRig(string model)
    {
        Rig? rig;
        if (_rigs.TryGetValue(model, out rig))
        {
            return rig;
        }

        string path = Rig.GetPath(model);
        if (Exists(path))
        {
            rig = ReadRig(path);
        }

        _rigs[model] = rig;
        return rig;
    }

    public Skeleton? FindSkeleton(string path)
    {
        Skeleton? skeleton;
        if (!_skeletons.TryGetValue(path, out skeleton))
        {
            skeleton = ReadSkeleton(path);
            _skeletons[path] = skeleton;
        }

        return skeleton;
    }

    /// <summary>A built clip (<c>Walk.slclip</c>), a model's take (<c>Fox.glb#Walk</c>) or a model's first take (<c>Fox.glb</c>).</summary>
    public Clip? FindClip(string path)
    {
        Clip? clip;
        if (!_clips.TryGetValue(path, out clip))
        {
            clip = ReadClip(path);
            _clips[path] = clip;
        }

        return clip;
    }

    public BlendSpace? FindBlendSpace(string path)
    {
        BlendSpace? space;
        if (!_blendSpaces.TryGetValue(path, out space))
        {
            space = ReadBlendSpace(path);
            _blendSpaces[path] = space;
        }

        return space;
    }

    /// <summary>The actor file with everything it extends beneath it, or null, logged once, when it can't be found or read.</summary>
    public ActorFile? FindActor(string path)
    {
        ActorFile? file;
        if (!_actors.TryGetValue(path, out file))
        {
            file = ReadActor(path);
            _actors[path] = file;
        }

        return file;
    }

    /// <summary>The motion map, or null, logged once, when it can't be found or read.</summary>
    public MotionMapFile? FindMotions(string path)
    {
        MotionMapFile? map;
        if (!_motionMaps.TryGetValue(path, out map))
        {
            map = ReadMotions(path);
            _motionMaps[path] = map;
        }

        return map;
    }

    /// <summary>The setup file, or null, logged once, when it can't be found or read.</summary>
    public PoseGraphFile? FindSetupFile(string path)
    {
        PoseGraphFile? file;
        if (!_setupFiles.TryGetValue(path, out file))
        {
            file = ReadSetupFile(path);
            _setupFiles[path] = file;
        }

        return file;
    }

    /// <summary>The procedural set-up of the actor file on the setup's body; what the file names that the body lacks is logged the first time.</summary>
    internal ActorRig FindRig(string path, ActorFile file, ActorSetup setup)
    {
        bool made;
        ActorRig rig = setup.FindRig(path, file, _types.Traits, out made);
        if (made)
        {
            for (int i = 0; i < rig.Problems.Count; i++)
            {
                Warn(path + ": " + rig.Problems[i]);
            }
        }

        return rig;
    }

    /// <summary>
    /// What every actor of the setup on the model shares, posed on <paramref name="skeleton"/>, else the setup's skeleton,
    /// else the skeleton the model's rig names, else the model's own rig, with a channel for each of the model's morphs; null for a
    /// model without a rig, or a setup or skeleton that can't be read.
    /// </summary>
    internal ActorSetup? FindSetup(string setup, string skeleton, string model)
    {
        SetupKey key = new SetupKey(setup, skeleton, model);
        ActorSetup? found;
        if (!_setups.TryGetValue(key, out found))
        {
            found = TryMakeSetup(setup, skeleton, model);
            _setups[key] = found;
        }

        return found;
    }

    /// <summary>A reader of the file at the path, with the game's tags and rules and the animation's kinds.</summary>
    public AnimationReader CreateReader(string path)
    {
        return new AnimationReader(path, _tags, _rules, _types);
    }

    private ActorSetup? TryMakeSetup(string setupPath, string skeletonPath, string model)
    {
        try
        {
            return MakeSetup(setupPath, skeletonPath, model);
        }
        catch (Exception exception) when (IsReadFailure(exception))
        {
            string named = setupPath;
            if (named.Length == 0)
            {
                named = model;
            }

            Warn(named + " can't be played: " + exception.Message);
            return null;
        }
    }

    /// <summary>A setup of one scope, the whole body, straight to the output, for actors without one.</summary>
    private static PoseGraphFile MakeDefaultSetup()
    {
        PoseGraphFile file = new PoseGraphFile();
        file.Scopes.Add(AnimatorDescription.FullBody);
        ScopeNode body = new ScopeNode();
        body.Id = "body";
        body.Scope = AnimatorDescription.FullBody;
        OutputNode output = new OutputNode();
        output.Id = "output";
        file.Nodes.Add(body);
        file.Nodes.Add(output);
        GraphLink link = new GraphLink();
        link.From = "body";
        link.To = "output";
        link.Input = "Pose";
        file.Links.Add(link);
        return file;
    }

    private ActorSetup? MakeSetup(string setupPath, string skeletonPath, string model)
    {
        Rig? rig = FindRig(model);
        if (rig is null)
        {
            Warn(model + " has no rig, so nothing plays on it.");
            return null;
        }

        PoseGraphFile? file;
        if (setupPath.Length == 0)
        {
            file = MakeDefaultSetup();
        }
        else
        {
            file = FindSetupFile(setupPath);
        }

        if (file is null)
        {
            return null;
        }

        string bodySkeleton = skeletonPath;
        if (bodySkeleton.Length == 0)
        {
            bodySkeleton = file.Skeleton;
        }

        if (bodySkeleton.Length == 0)
        {
            bodySkeleton = rig.Skeleton;
        }

        Body body;
        RigBinding binding;
        if (bodySkeleton.Length == 0)
        {
            RigPlayback playback = FindPlayback(model, rig);
            body = playback.Body;
            binding = playback.Binding;
        }
        else
        {
            Skeleton? skeleton = FindSkeleton(bodySkeleton);
            if (skeleton is null)
            {
                return null;
            }

            binding = new RigBinding(rig, skeleton);
            JointTransform[] rest = binding.FitRest();
            body = new Body(skeleton, rest, rig.Morphs);
        }

        PoseGraph graph = PoseGraph.Compile(file, body, this);
        foreach (KeyValuePair<string, Timeline> pair in graph.Timelines)
        {
            IReadOnlyList<TimelineProblem> problems = pair.Value.Problems;
            for (int i = 0; i < problems.Count; i++)
            {
                Warn(setupPath + ": " + PoseGraphFile.Describe(pair.Key, problems[i]));
            }
        }

        return new ActorSetup(graph, binding, this);
    }

    private RigPlayback FindPlayback(string model, Rig rig)
    {
        RigPlayback? playback;
        if (!_playbacks.TryGetValue(model, out playback) || playback is null)
        {
            playback = new RigPlayback(rig);
            _playbacks[model] = playback;
        }

        return playback;
    }

    private PoseGraphFile? ReadSetupFile(string path)
    {
        if (!Exists(path))
        {
            return null;
        }

        AnimationReader reader = CreateReader(path);
        PoseGraphFile? file = null;
        try
        {
            using (Stream stream = Open(path))
            {
                file = PoseGraphFile.Read(stream, reader);
            }
        }
        catch (Exception exception) when (IsReadFailure(exception))
        {
            WarnUnread(path, exception);
            return null;
        }

        WarnProblems(reader);
        List<string> problems = new List<string>();
        file.Check(problems);
        for (int i = 0; i < problems.Count; i++)
        {
            Warn(path + ": " + problems[i]);
        }

        return file;
    }

    private MotionMapFile? ReadMotions(string path)
    {
        if (!Exists(path))
        {
            return null;
        }

        AnimationReader reader = CreateReader(path);
        try
        {
            MotionMapFile map;
            using (Stream stream = Open(path))
            {
                map = reader.ReadFile<MotionMapFile>(stream);
            }

            WarnProblems(reader);
            return map;
        }
        catch (Exception exception) when (IsReadFailure(exception))
        {
            WarnUnread(path, exception);
            return null;
        }
    }

    private ActorFile? ReadActor(string path)
    {
        if (!Exists(path))
        {
            return null;
        }

        AnimationReader reader = CreateReader(path);
        try
        {
            _filesRead++;
            ActorFile file = _actorFiles.Read(path, reader);
            WarnProblems(reader);
            return file;
        }
        catch (Exception exception) when (IsReadFailure(exception))
        {
            WarnUnread(path, exception);
            return null;
        }
    }

    private Rig? ReadRig(string path)
    {
        try
        {
            using (Stream stream = Open(path))
            {
                return RigFile.Read(stream);
            }
        }
        catch (Exception exception) when (IsReadFailure(exception))
        {
            WarnUnread(path, exception);
            return null;
        }
    }

    private Skeleton? ReadSkeleton(string path)
    {
        if (!Exists(path))
        {
            return null;
        }

        try
        {
            using (Stream stream = Open(path))
            {
                SkeletonFile file = SkeletonFile.Read(stream, path);
                for (int i = 0; i < file.Problems.Count; i++)
                {
                    Warn(file.Problems[i]);
                }

                return Skeleton.FromFile(file);
            }
        }
        catch (Exception exception) when (IsReadFailure(exception))
        {
            WarnUnread(path, exception);
            return null;
        }
    }

    private Clip? ReadClip(string path)
    {
        int separator = path.IndexOf(TakeSeparator, StringComparison.Ordinal);
        if (separator >= 0)
        {
            string model = path.Substring(0, separator);
            string name = path.Substring(separator + 1);
            return FindTake(path, model, name);
        }

        if (!path.EndsWith(ClipExtension, StringComparison.OrdinalIgnoreCase))
        {
            return FindTake(path, path, null);
        }

        string built = path + BuiltClipSuffix;
        if (!Exists(built))
        {
            return null;
        }

        try
        {
            using (Stream stream = Open(built))
            {
                return ClipBinary.Read(stream);
            }
        }
        catch (Exception exception) when (IsReadFailure(exception))
        {
            WarnUnread(path, exception);
            return null;
        }
    }

    private Clip? FindTake(string path, string model, string? name)
    {
        Rig? rig = FindRig(model);
        Clip? take = null;
        if (rig is not null)
        {
            take = rig.FindTake(name);
        }

        if (take is null)
        {
            Warn(path + " can't be found, so nothing plays from it.");
        }

        return take;
    }

    private BlendSpace? ReadBlendSpace(string path)
    {
        if (!Exists(path))
        {
            return null;
        }

        AnimationReader reader = CreateReader(path);
        try
        {
            BlendSpaceFile file;
            using (Stream stream = Open(path))
            {
                file = BlendSpaceFile.Read(stream, reader);
            }

            WarnProblems(reader);
            return BlendSpace.Build(path, file, this, _types);
        }
        catch (Exception exception) when (IsReadFailure(exception))
        {
            WarnUnread(path, exception);
            return null;
        }
    }

    private Stream Open(string path)
    {
        _filesRead++;
        return _resources.Open(path);
    }

    // Every kind of file is refused for the same failures, so a damaged one is nothing that plays, never a frame that ends.
    private static bool IsReadFailure(Exception exception)
    {
        return exception is InvalidDataException || exception is IOException || exception is JsonException || exception is ArgumentException || exception is InvalidOperationException || exception is FormatException || exception is KeyNotFoundException || exception is IndexOutOfRangeException;
    }

    private void WarnUnread(string path, Exception exception)
    {
        Warn(path + " can't be read, so nothing plays from it: " + exception.Message);
    }

    /// <summary>Whether the file is there; one that isn't is logged once.</summary>
    private bool Exists(string path)
    {
        if (_resources.Exists(path))
        {
            return true;
        }

        Warn(path + " can't be found, so nothing plays from it.");
        return false;
    }

    private void WarnProblems(AnimationReader reader)
    {
        for (int i = 0; i < reader.Problems.Count; i++)
        {
            Warn(reader.Problems[i]);
        }
    }

    /// <summary>Logs the text once for as long as the library keeps what it read.</summary>
    private void Warn(string text)
    {
        if (_warned.Add(text))
        {
            _log.Write(LogLevel.Warning, text);
        }
    }

    private void HandleChanged(string path)
    {
        bool clip = path.EndsWith(ClipExtension, StringComparison.OrdinalIgnoreCase) || path.EndsWith(ClipExtension + BuiltClipSuffix, StringComparison.OrdinalIgnoreCase);
        bool body = path.EndsWith(Rig.Extension, StringComparison.OrdinalIgnoreCase) || path.EndsWith(SkeletonFile.Extension, StringComparison.OrdinalIgnoreCase);
        bool blendSpace = path.EndsWith(BlendSpaceFile.Extension, StringComparison.OrdinalIgnoreCase);
        bool setup = path.EndsWith(PoseGraphFile.Extension, StringComparison.OrdinalIgnoreCase);
        bool actor = _types.IsActorFile(path);
        bool motions = path.EndsWith(MotionMapFile.Extension, StringComparison.OrdinalIgnoreCase);
        if (!clip && !body && !blendSpace && !setup && !actor && !motions)
        {
            return;
        }

        if (motions)
        {
            _motionMaps.Clear();
        }

        // What was read from a file of another kind stays: an edited blend space reads none of its clips again.
        if (body)
        {
            _rigs.Clear();
            _playbacks.Clear();
            _skeletons.Clear();
        }

        if (body || clip)
        {
            _clips.Clear();
        }

        if (setup)
        {
            _setupFiles.Clear();
        }

        // An actor file may be extended by others, so every one is read again.
        if (actor)
        {
            _actors.Clear();
        }

        _blendSpaces.Clear();
        _setups.Clear();
        _warned.Clear();
        _version++;
    }

    /// <summary>A setup on a model, posed on a skeleton, as an animator names them.</summary>
    private readonly struct SetupKey : IEquatable<SetupKey>
    {
        public readonly string Setup;
        public readonly string Skeleton;
        public readonly string Model;

        public SetupKey(string setup, string skeleton, string model)
        {
            Setup = setup;
            Skeleton = skeleton;
            Model = model;
        }

        public bool Equals(SetupKey other)
        {
            return ResourcePath.Comparer.Equals(Setup, other.Setup) && ResourcePath.Comparer.Equals(Skeleton, other.Skeleton) && ResourcePath.Comparer.Equals(Model, other.Model);
        }

        public override bool Equals(object? obj)
        {
            return obj is SetupKey && Equals((SetupKey)obj);
        }

        public override int GetHashCode()
        {
            int setup = ResourcePath.Comparer.GetHashCode(Setup);
            int skeleton = ResourcePath.Comparer.GetHashCode(Skeleton);
            int model = ResourcePath.Comparer.GetHashCode(Model);
            return HashCode.Combine(setup, skeleton, model);
        }
    }
}
