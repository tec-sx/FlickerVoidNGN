using System.Numerics;

using Straylight.Editor.Assets;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Setups.Files;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Framework.Gameplay.Animation.BlendSpaces;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Logic;
using Straylight.Framework.Gameplay.Animation.Poses;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Rules;

using SceneEntity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Setups.Live;

/// <summary>The editor's level as the setup editor's live characters: its animation system plays, reads and holds them.</summary>
public sealed class SceneLiveCharacters(EditorScene scene) : ILiveCharacters
{
    private readonly Dictionary<Entity, HashSet<string>> _mocked = [];

    private AnimatorTable Animators => scene.Game.Animation.Animators;

    private AnimationLibrary Library => scene.Game.Animation.Library;

    public IReadOnlyList<LiveCharacter> Find(string setup)
    {
        List<LiveCharacter> found = [];
        foreach (SceneEntity placed in scene.Entities)
        {
            if (!EntityId.TryParse(placed.Id, out EntityId id))
            {
                continue;
            }

            Entity entity = scene.Game.Names.Find(id);
            if (entity.IsNone || !ContentManager.PathComparer.Equals(Animators.GetSetupPath(entity), setup))
            {
                continue;
            }

            string name = scene.TryGetName(placed, out string named) ? named : $"Entity {placed.Id}";
            found.Add(new LiveCharacter(name, entity));
        }

        return found;
    }

    /// <summary>Nothing to do: the edited game poses the characters each frame it draws, and plays the one shown live by the real clock.</summary>
    public void Play(float seconds)
    {
    }

    public LiveFrame? Read(LiveCharacter character, float time) => Read(character, time, withPose: true);

    public LiveFrame? Read(LiveCharacter character, float time, bool withPose)
    {
        if (Animators.GetInstance(character.Entity) is not { } instance)
        {
            return null;
        }

        List<LiveMachine> machines = [];
        if (Animators.GetLogic(character.Entity) is { } logic)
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

        string[] tags = [.. instance.Tags.Select(static tag => SetupTags.Name(tag))];
        LivePose? pose = null;
        if (withPose)
        {
            pose = ReadPose(character.Entity);
        }

        LiveGraph graph = ReadGraph(instance);
        return new LiveFrame(time, machines, parameters, tags, pose, graph);
    }

    /// <summary>Plays the character by the real clock, so it moves while the game is still; the nodes' readings are always read.</summary>
    public void Inspect(LiveCharacter character, bool nodes, string? watched)
    {
        Animators.SetRealTime(character.Entity, true);
    }

    public void Mock(LiveCharacter character, string parameter, float value)
    {
        Animators.SetParameter(character.Entity, parameter, value);
        if (!_mocked.TryGetValue(character.Entity, out HashSet<string>? names))
        {
            names = new HashSet<string>(StringComparer.Ordinal);
            _mocked[character.Entity] = names;
        }

        names.Add(parameter);
    }

    public void Unmock(LiveCharacter character, string parameter)
    {
        Animators.ClearParameter(character.Entity, parameter);
        if (_mocked.TryGetValue(character.Entity, out HashSet<string>? names))
        {
            names.Remove(parameter);
        }
    }

    public void MockTags(LiveCharacter character, IReadOnlyList<string> tags)
    {
        Tag[] held = [.. tags.Select(static tag => SetupTags.Get(tag))];
        Animators.GetInstance(character.Entity)?.SetTags(held);
    }

    public void ClearMocks(LiveCharacter character)
    {
        if (_mocked.Remove(character.Entity, out HashSet<string>? names))
        {
            foreach (string name in names)
            {
                Animators.ClearParameter(character.Entity, name);
            }
        }

        Animators.GetInstance(character.Entity)?.SetTags([]);
    }

    public LivePose? Sample(string played, string skeleton, float time)
    {
        if (FindClip(Library, played) is not { } clip)
        {
            return null;
        }

        Skeleton? body = skeleton.Length > 0 ? Library.FindSkeleton(skeleton) : null;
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

    private static Clip? FindClip(AnimationLibrary library, string played)
    {
        if (played.EndsWith(BlendSpaceFile.Extension, StringComparison.OrdinalIgnoreCase))
        {
            BlendSpace? space = library.FindBlendSpace(played);
            return space is { Clips.Count: > 0 } ? space.Clips[0] : null;
        }

        return played.Length > 0 ? library.FindClip(played) : null;
    }

    /// <summary>Which nodes ran and the values the value nodes gave; costs, readings and the pinned pose are not read yet.</summary>
    private static LiveGraph ReadGraph(PoseGraphInstance instance)
    {
        PoseGraph graph = instance.Graph;
        Dictionary<string, LiveNode> nodes = new(StringComparer.Ordinal);
        foreach (string id in graph.NodeIds)
        {
            bool ran = instance.HasRun(id);
            float value = instance.GetNodeValue(id);
            int order = graph.GetOrder(id);
            nodes[id] = new LiveNode(ran, false, value, 0, 0, order, "", [], []);
        }

        return new LiveGraph(graph.RunCount, instance.Lod, nodes, null);
    }

    private LivePose? ReadPose(Entity entity)
    {
        ReadOnlySpan<JointTransform> pose = Animators.GetModelPose(entity);
        Skeleton? skeleton = Animators.GetSkeleton(entity);
        if (skeleton is null || pose.Length == 0)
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
