using System.Text.Json;
using System.Text.Json.Nodes;

using FlickerVoid.EngineLegacy.Animation.BlendSpaces;
using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;
using FlickerVoid.EngineLegacy.Animation.Logic;
using FlickerVoid.EngineLegacy.Animation.Procedural;
using FlickerVoid.EngineLegacy.Animation.Serialization;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Animation.Timelines;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Data;

using Microsoft.Extensions.Logging;

namespace FlickerVoid.EngineLegacy.Animation.Animators;

/// <summary>
/// Finds what characters play in the content by path, reading each the first time it is asked for: skeletons, the rigs baked
/// beside skinned models, clips (a built <c>.fvclip</c>, or a model's take: <c>Fox.glb#Walk</c>, or <c>Fox.glb</c> for its first),
/// blend spaces, setups, character files, and what the characters of a setup on a mesh share. A change on disk to a file of any
/// of these kinds forgets them all and counts a new <see cref="Version"/>, so characters are made again from the files as they
/// are now. What can't be read is logged once and found as nothing.
/// </summary>
public sealed partial class AnimationLibrary : IAnimationAssets, IDisposable
{
    /// <summary>What the content build adds to a <c>.fvclip</c>'s path for the clip it builds from it.</summary>
    public const string BuiltClipSuffix = ".bin";

    private const char TakeSeparator = '#';

    private static readonly JsonDocumentOptions ReadOptions = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private readonly IContentManager _content;
    private readonly DataTypes? _types;
    private readonly ILogger _logger;
    private readonly HashSet<(string Setup, string Scope)> _unknownScopes = [];
    private readonly Dictionary<string, Rig?> _rigs = new(ContentManager.PathComparer);
    private readonly Dictionary<string, RigPlayback?> _playbacks = new(ContentManager.PathComparer);
    private readonly Dictionary<string, Skeleton?> _skeletons = new(ContentManager.PathComparer);
    private readonly Dictionary<string, Clip?> _clips = new(StringComparer.Ordinal);
    private readonly Dictionary<string, BlendSpace?> _blendSpaces = new(ContentManager.PathComparer);
    private readonly Dictionary<string, PoseGraphFile?> _setupFiles = new(ContentManager.PathComparer);
    private readonly Dictionary<string, PoseGraphFile> _usedSetups = new(ContentManager.PathComparer);
    private readonly Dictionary<SetupKey, CharacterSetup?> _setups = [];
    private readonly Dictionary<string, CharacterFile?> _characters = new(ContentManager.PathComparer);
    private readonly Dictionary<string, CharacterFile> _usedCharacters = new(ContentManager.PathComparer);
    private readonly Dictionary<string, MotionMapFile?> _motionMaps = new(ContentManager.PathComparer);
    private readonly CharacterFiles _characterFiles;

    /// <summary>A library over the content, reading setups with <paramref name="types"/>; without them, only animators without a setup play.</summary>
    public AnimationLibrary(IContentManager content, DataTypes? types, ILogger logger)
    {
        _content = content;
        _types = types;
        _logger = logger;
        _characterFiles = new CharacterFiles(content);
        _content.Changed += HandleChanged;
    }

    /// <summary>Counts the changes on disk that made the library forget what it had read.</summary>
    public int Version { get; private set; }

    /// <summary>The model's rig, or null for a model without one: a rigid model, or one the content build has not baked.</summary>
    public Rig? FindRig(string model)
    {
        if (_rigs.TryGetValue(model, out Rig? rig))
        {
            return rig;
        }

        string path = Rig.GetPath(model);
        string fullPath = _content.GetFullPath(path);
        if (File.Exists(fullPath))
        {
            rig = Read(path, fullPath, static stream => RigFile.Read(stream));
        }

        _rigs[model] = rig;
        return rig;
    }

    public Skeleton? FindSkeleton(string path)
    {
        if (!_skeletons.TryGetValue(path, out Skeleton? skeleton))
        {
            skeleton = ReadSkeleton(path);
            _skeletons[path] = skeleton;
        }

        return skeleton;
    }

    public Clip? FindClip(string path)
    {
        if (!_clips.TryGetValue(path, out Clip? clip))
        {
            clip = ReadClip(path);
            _clips[path] = clip;
        }

        return clip;
    }

    public BlendSpace? FindBlendSpace(string path)
    {
        if (!_blendSpaces.TryGetValue(path, out BlendSpace? space))
        {
            space = ReadBlendSpace(path);
            _blendSpaces[path] = space;
        }

        return space;
    }

    public void Dispose()
    {
        _content.Changed -= HandleChanged;
    }

    /// <summary>The character file with everything it extends beneath it, or null, logged once, when it can't be found or read.</summary>
    public CharacterFile? FindCharacter(string path)
    {
        if (_usedCharacters.TryGetValue(path, out CharacterFile? used))
        {
            return used;
        }

        if (!_characters.TryGetValue(path, out CharacterFile? file))
        {
            file = ReadCharacter(path);
            _characters[path] = file;
        }

        return file;
    }

    /// <summary>The procedural set-up of the character file on the setup's body; what the file names that the body lacks is logged the first time.</summary>
    internal CharacterRig FindRig(string path, CharacterFile file, CharacterSetup setup)
    {
        CharacterRig rig = setup.FindRig(path, file, out bool made);
        if (made)
        {
            foreach (string problem in rig.Problems)
            {
                LogRigProblem(path, problem);
            }
        }

        return rig;
    }

    /// <summary>The motion map, or null, logged once, when it can't be found or read.</summary>
    public MotionMapFile? FindMotions(string path)
    {
        if (!_motionMaps.TryGetValue(path, out MotionMapFile? map))
        {
            map = ReadMotions(path);
            _motionMaps[path] = map;
        }

        return map;
    }

    /// <summary>What every mesh of the model playing its rig's own takes shares; null for a model without a rig.</summary>
    internal RigPlayback? FindPlayback(string model)
    {
        if (_playbacks.TryGetValue(model, out RigPlayback? playback))
        {
            return playback;
        }

        Rig? rig = FindRig(model);
        if (rig is not null)
        {
            playback = new RigPlayback(rig);
        }

        _playbacks[model] = playback;
        return playback;
    }

    /// <summary>
    /// What every character of the setup on the mesh shares, posed on <paramref name="skeleton"/>, else the setup's skeleton,
    /// else the skeleton the mesh's rig names, else the mesh's own rig, with a channel for each of the mesh's morphs; null for a mesh without a rig, or a setup or
    /// skeleton that can't be read.
    /// </summary>
    internal CharacterSetup? FindSetup(string setup, string skeleton, string mesh)
    {
        SetupKey key = new(setup, skeleton, mesh);
        if (!_setups.TryGetValue(key, out CharacterSetup? found))
        {
            found = TryMakeSetup(setup, skeleton, mesh);
            _setups[key] = found;
        }

        return found;
    }

    /// <summary>The setup made, or null, logged once and kept, when its file, skeleton or rig don't fit together.</summary>
    private CharacterSetup? TryMakeSetup(string setupPath, string skeletonPath, string mesh)
    {
        try
        {
            return MakeSetup(setupPath, skeletonPath, mesh);
        }
        catch (Exception exception) when (exception is InvalidDataException or ArgumentException or InvalidOperationException or KeyNotFoundException or IndexOutOfRangeException)
        {
            string named = setupPath.Length == 0 ? mesh : setupPath;
            LogUnreadable(named, exception.Message);
            return null;
        }
    }

    /// <summary>A setup of one scope, FullBody, straight to the output, for animators without one.</summary>
    private static PoseGraphFile MakeDefaultSetup()
    {
        PoseGraphFile file = new() { Scopes = [Animator.FullBody] };
        file.Nodes.Add(new ScopeNode { Id = "body", Scope = Animator.FullBody });
        file.Nodes.Add(new OutputNode { Id = "output" });
        file.Links.Add(new GraphLink { From = "body", To = "output", Input = "Pose" });
        return file;
    }

    private CharacterSetup? MakeSetup(string setupPath, string skeletonPath, string mesh)
    {
        Rig? rig = FindRig(mesh);
        if (rig is null)
        {
            return null;
        }

        PoseGraphFile? file = setupPath.Length == 0 ? MakeDefaultSetup() : FindSetupFile(setupPath);
        if (file is null)
        {
            return null;
        }

        string bodySkeleton = skeletonPath.Length > 0 ? skeletonPath : file.Skeleton;
        if (bodySkeleton.Length == 0)
        {
            bodySkeleton = rig.Skeleton;
        }

        Body body;
        RigBinding binding;
        if (bodySkeleton.Length == 0)
        {
            RigPlayback playback = FindPlayback(mesh)!;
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
        foreach ((string name, Timeline timeline) in graph.Timelines)
        {
            foreach (TimelineProblem problem in timeline.Problems)
            {
                string described = PoseGraphFile.Describe(name, problem);
                LogTimelineProblem(setupPath, described);
            }
        }

        return new CharacterSetup(graph, binding, this);
    }

    /// <summary>
    /// Plays <paramref name="file"/> under the setup's path in place of the content's, as the setup editor previews edits not saved;
    /// the characters playing it are made again on their next frame, and so they are each time it is given again.
    /// </summary>
    public void UseSetup(string path, PoseGraphFile file)
    {
        _usedSetups[path] = file;
        _setups.Clear();
        Version++;
    }

    /// <summary>
    /// Plays <paramref name="file"/> (read with what it extends) under the character file's path in place of the content's, as the
    /// Character Tool previews edits not saved, or the content's again for null; the characters playing it are made again on their
    /// next frame, and so they are each time it is given again.
    /// </summary>
    public void UseCharacter(string path, CharacterFile? file)
    {
        if (file is null)
        {
            _usedCharacters.Remove(path);
        }
        else
        {
            _usedCharacters[path] = file;
        }

        _characters.Clear();
        _setups.Clear();
        Version++;
    }

    private PoseGraphFile? FindSetupFile(string path)
    {
        if (_usedSetups.TryGetValue(path, out PoseGraphFile? used))
        {
            return used;
        }

        if (!_setupFiles.TryGetValue(path, out PoseGraphFile? file))
        {
            file = ReadSetupFile(path);
            _setupFiles[path] = file;
        }

        return file;
    }

    private PoseGraphFile? ReadSetupFile(string path)
    {
        if (_types is not { } types)
        {
            LogUnreadable(path, "the setup's node types aren't known here.");
            return null;
        }

        string? fullPath = FindFile(path);
        if (fullPath is null)
        {
            return null;
        }

        return Read(path, fullPath, stream =>
        {
            JsonNode? node = JsonNode.Parse(stream, documentOptions: ReadOptions);
            JsonObject json = node as JsonObject ?? throw new InvalidDataException($"{path} holds no pose graph.");
            return PoseGraphFile.Read(path, json, types);
        });
    }

    private MotionMapFile? ReadMotions(string path)
    {
        string? fullPath = FindFile(path);
        if (fullPath is null)
        {
            return null;
        }

        return Read(path, fullPath, stream =>
        {
            MotionMapFile? map = JsonSerializer.Deserialize(stream, AnimationJsonContext.Default.MotionMapFile);
            return map ?? throw new InvalidDataException($"{path} holds no motion map.");
        });
    }

    private CharacterFile? ReadCharacter(string path)
    {
        if (FindFile(path) is null)
        {
            return null;
        }

        try
        {
            return _characterFiles.Read(path);
        }
        catch (Exception exception) when (exception is InvalidDataException or JsonException or IOException)
        {
            LogUnreadable(path, exception.Message);
            return null;
        }
    }

    private Skeleton? ReadSkeleton(string path)
    {
        string? fullPath = FindFile(path);
        if (fullPath is null)
        {
            return null;
        }

        return Read(path, fullPath, static stream =>
        {
            SkeletonFile file = JsonSerializer.Deserialize(stream, AnimationJsonContext.Default.SkeletonFile) ?? throw new InvalidDataException("It holds no skeleton.");
            return Skeleton.FromFile(file);
        });
    }

    private Clip? ReadClip(string path)
    {
        int separator = path.IndexOf(TakeSeparator, StringComparison.Ordinal);
        if (separator >= 0)
        {
            string model = path[..separator];
            string name = path[(separator + 1)..];
            return FindTake(path, model, name);
        }

        if (!path.EndsWith(ClipFile.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return FindTake(path, path, null);
        }

        string built = path + BuiltClipSuffix;
        string? fullPath = FindFile(built);
        if (fullPath is null)
        {
            return null;
        }

        return Read(path, fullPath, static stream => ClipBinary.Read(stream));
    }

    private Clip? FindTake(string path, string model, string? name)
    {
        Rig? rig = FindRig(model);
        Clip? take = rig?.FindTake(name);
        if (take is null)
        {
            LogMissing(path);
        }

        return take;
    }

    private BlendSpace? ReadBlendSpace(string path)
    {
        string? fullPath = FindFile(path);
        if (fullPath is null)
        {
            return null;
        }

        return Read(path, fullPath, stream =>
        {
            BlendSpaceFile file = BlendSpaceFile.Read(path, stream);
            return BlendSpace.Build(path, file, this);
        });
    }

    /// <summary>The full path of the content file, or null, logged, when there is none.</summary>
    private string? FindFile(string path)
    {
        string fullPath = _content.GetFullPath(path);
        if (File.Exists(fullPath))
        {
            return fullPath;
        }

        LogMissing(path);
        return null;
    }

    /// <summary>What <paramref name="read"/> makes of the file, or null, logged, when it can't be read.</summary>
    private T? Read<T>(string path, string fullPath, Func<Stream, T> read)
        where T : class
    {
        try
        {
            using FileStream stream = File.OpenRead(fullPath);
            return read(stream);
        }
        catch (Exception exception) when (exception is InvalidDataException or JsonException or IOException or EndOfStreamException)
        {
            LogUnreadable(path, exception.Message);
            return null;
        }
    }

    private void HandleChanged(string fullPath)
    {
        bool clip = fullPath.EndsWith(ClipFile.Extension, StringComparison.OrdinalIgnoreCase)
            || fullPath.EndsWith(ClipFile.Extension + BuiltClipSuffix, StringComparison.OrdinalIgnoreCase);
        bool body = fullPath.EndsWith(Rig.Extension, StringComparison.OrdinalIgnoreCase)
            || fullPath.EndsWith(SkeletonFile.Extension, StringComparison.OrdinalIgnoreCase);
        bool blendSpace = fullPath.EndsWith(BlendSpaceFile.Extension, StringComparison.OrdinalIgnoreCase);
        bool setup = fullPath.EndsWith(PoseGraphFile.Extension, StringComparison.OrdinalIgnoreCase);
        bool character = fullPath.EndsWith(CharacterFile.Extension, StringComparison.OrdinalIgnoreCase);
        bool motions = fullPath.EndsWith(MotionMapFile.Extension, StringComparison.OrdinalIgnoreCase);
        if (!clip && !body && !blendSpace && !setup && !character && !motions)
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

        // A character file may be extended by others, so every one is read again.
        if (character)
        {
            _characters.Clear();
        }

        _blendSpaces.Clear();
        _setups.Clear();
        Version++;
    }

    /// <summary>Logs, once for each setup and name, that an animator plays into a scope the setup doesn't have.</summary>
    internal void WarnUnknownScope(string setup, string scope)
    {
        if (_unknownScopes.Add((setup, scope)))
        {
            LogUnknownScope(setup, scope);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Setup} has no scope {Scope}, so nothing plays there.")]
    private partial void LogUnknownScope(string setup, string scope);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Character}: {Problem}")]
    private partial void LogRigProblem(string character, string problem);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Setup}: {Problem}")]
    private partial void LogTimelineProblem(string setup, string problem);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Path} can't be found, so nothing plays from it.")]
    private partial void LogMissing(string path);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Path} can't be read, so nothing plays from it: {Reason}")]
    private partial void LogUnreadable(string path, string reason);

    /// <summary>A setup on a mesh, posed on a skeleton, as an animator names them.</summary>
    private readonly record struct SetupKey(string Setup, string Skeleton, string Mesh);
}
