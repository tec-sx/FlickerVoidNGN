using System.Numerics;

using Arch.Core;

using FlickerVoid.EditorLegacy.Core.Scenes;
using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.BlendSpaces;
using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Frames;
using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Logic;
using FlickerVoid.EngineLegacy.Animation.Poses;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Content;

namespace FlickerVoid.EditorLegacy.Core.Setups.Live;

/// <summary>The editor's level as the setup editor's live characters: its animation system plays, reads and holds them.</summary>
public sealed class SceneLiveCharacters(EditorScene scene) : ILiveCharacters
{
    private readonly Dictionary<Entity, (bool Nodes, string? Watched)> _inspected = [];
    private AnimationSystem? Animation => scene.Game.Services.GetService<AnimationSystem>();

    private World World => scene.Game.World;

    public IReadOnlyList<LiveCharacter> Find(string setup)
    {
        if (Animation is not { } animation)
        {
            return [];
        }

        List<LiveCharacter> found = [];
        foreach (Entity entity in scene.Entities)
        {
            if (!World.IsAlive(entity) || animation.FindSetupPath(entity) is not { } played || !ContentManager.PathComparer.Equals(played, setup))
            {
                continue;
            }

            string name = World.TryGet(entity, out EntityName named) ? named.Value : $"Entity {entity.Id}";
            found.Add(new LiveCharacter(name, entity));
        }

        return found;
    }

    public void Play(float seconds) => scene.Animate(seconds);

    public LiveFrame? Read(LiveCharacter character, float time) => Read(character, time, withPose: true);

    /// <summary>The character's frame; without its pose when nothing shows it, as beside the Character Tool's character, which shows its own.</summary>
    public LiveFrame? Read(LiveCharacter character, float time, bool withPose)
    {
        if (Animation is not { } animation || animation.FindInstance(character.Entity) is not { } instance)
        {
            return null;
        }

        List<LiveMachine> machines = [];
        if (animation.FindLogic(character.Entity) is { } logic)
        {
            LogicSnapshot snapshot = logic.Snapshot();
            foreach ((string name, MachineSnapshot machine) in snapshot.Machines)
            {
                string playing = logic.GetPlaying(name);
                string scope = logic.GetScope(name);
                float phase = 0;
                if (instance.Graph.Scopes.Contains(scope))
                {
                    phase = instance.GetPhase(scope);
                }

                machines.Add(new LiveMachine(name, machine.State, playing, machine.Time, machine.InTransition) { Phase = phase });
            }
        }

        Dictionary<string, float> parameters = new(StringComparer.Ordinal);
        foreach (string name in instance.Graph.SetupParameters.Keys)
        {
            parameters[name] = instance.GetParameter(name);
        }

        string[] tags = [.. instance.Tags.Select(static tag => tag.ToString())];
        LivePose? pose = null;
        if (withPose)
        {
            pose = ReadPose(animation, character.Entity);
        }
        LiveGraph? graph = ReadGraph(character.Entity, instance);
        return new LiveFrame(time, machines, parameters, tags, pose, graph);
    }

    public void Inspect(LiveCharacter character, bool nodes, string? watched)
    {
        _inspected[character.Entity] = (nodes, watched);
        if (Animation?.FindInstance(character.Entity) is { } instance)
        {
            Apply(instance, nodes, watched);
        }
    }

    public void Mock(LiveCharacter character, string parameter, float value) => Animation?.Mock(character.Entity, parameter, value);

    public void Unmock(LiveCharacter character, string parameter) => Animation?.Unmock(character.Entity, parameter);

    public void MockTags(LiveCharacter character, IReadOnlyList<string> tags)
    {
        Tag[] held = [.. tags.Select(static tag => new Tag(tag))];
        Animation?.MockTags(character.Entity, held);
    }

    public void ClearMocks(LiveCharacter character) => Animation?.ClearMocks(character.Entity);

    public LivePose? Sample(string played, string skeleton, float time)
    {
        if (Animation?.Library is not { } library || FindClip(library, played) is not { } clip)
        {
            return null;
        }

        Skeleton? body = skeleton.Length > 0 ? library.FindSkeleton(skeleton) : null;
        body ??= Skeleton.FromRig(clip.Joints, clip.Parents, clip.SourceRest);
        Body bound = new(body);
        ClipBinding binding = new(clip, bound);
        PoseBuffer local = bound.CreatePose();
        float wrapped = clip.Duration > 0 ? time % clip.Duration : 0;
        ClipSampler.Sample(binding, wrapped, true, local);
        JointTransform[] model = new JointTransform[local.JointCount];
        PoseMath.ToModel(local, body.Parents, model);
        Vector3[] joints = [.. model.Select(static joint => joint.Translation)];
        int[] parents = body.Parents.ToArray();
        return new LivePose(joints, parents);
    }

    /// <summary>The clip a played file plays: a clip or model take itself, or a blend space's first clip.</summary>
    private static Clip? FindClip(AnimationLibrary library, string played)
    {
        if (played.EndsWith(BlendSpaceFile.Extension, StringComparison.OrdinalIgnoreCase))
        {
            BlendSpace? space = library.FindBlendSpace(played);
            return space is { Clips.Count: > 0 } ? space.Clips[0] : null;
        }

        return played.Length > 0 ? library.FindClip(played) : null;
    }

    /// <summary>Each node's report and the watched pose, while the character is inspected; the instance is told again, as a reload makes it anew.</summary>
    private LiveGraph? ReadGraph(Entity entity, PoseGraphInstance instance)
    {
        if (!_inspected.TryGetValue(entity, out (bool Nodes, string? Watched) inspected) || !inspected.Nodes)
        {
            if (instance.MeasuresCost)
            {
                Apply(instance, false, null);
            }

            return null;
        }

        Apply(instance, true, inspected.Watched);
        PoseGraph graph = instance.Graph;
        Dictionary<string, LiveNode> nodes = new(StringComparer.Ordinal);
        NodeReport report = new();
        foreach (string id in graph.NodeIds)
        {
            instance.Report(id, report);
            int order = graph.GetOrder(id);
            nodes[id] = new LiveNode(report.Ran, report.Idle, report.Value, report.Writes, report.Seconds, order, report.Summary, [.. report.Reads], [.. report.Readings]);
        }

        LivePose? watched = ReadWatched(instance);
        return new LiveGraph(graph.RunCount, instance.Lod, nodes, watched);
    }

    private static void Apply(PoseGraphInstance instance, bool nodes, string? watched)
    {
        instance.MeasuresCost = nodes;
        string? node = nodes ? watched : null;
        if (instance.WatchedNode != node)
        {
            instance.WatchedNode = node;
        }
    }

    /// <summary>The watched node's pose in the model's space, joints it was not worked out at left at the rest pose's places.</summary>
    private static LivePose? ReadWatched(PoseGraphInstance instance)
    {
        if (instance.WatchedPose is not { } local)
        {
            return null;
        }

        Skeleton skeleton = instance.Graph.Body.Skeleton;
        JointTransform[] model = new JointTransform[local.JointCount];
        PoseMath.ToModel(local, skeleton.Parents, model);
        Vector3[] joints = [.. model.Select(static joint => joint.Translation)];
        int[] parents = skeleton.Parents.ToArray();
        return new LivePose(joints, parents);
    }

    private static LivePose? ReadPose(AnimationSystem animation, Entity entity)
    {
        if (!animation.TryGetPose(entity, out Skeleton? skeleton, out ReadOnlySpan<JointTransform> pose) || pose.Length == 0)
        {
            return null;
        }

        Vector3[] joints = new Vector3[pose.Length];
        for (int index = 0; index < pose.Length; index++)
        {
            joints[index] = pose[index].Translation;
        }

        int[] parents = skeleton.Parents.ToArray();
        return new LivePose(joints, parents);
    }
}
