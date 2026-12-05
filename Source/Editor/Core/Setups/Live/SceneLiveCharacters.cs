using System.Numerics;

using Arch.Core;

using FlickerVoid.Editor.Core.Scenes;
using FlickerVoid.Engine.Animation.Frames;
using FlickerVoid.Engine.Animation.Graphs;
using FlickerVoid.Engine.Animation.Logic;
using FlickerVoid.Engine.Animation.Skeletons;
using FlickerVoid.Engine.Gameplay.Tags;
using FlickerVoid.Engine.Runtime.Components;
using FlickerVoid.Engine.Runtime.Content;

namespace FlickerVoid.Editor.Core.Setups.Live;

/// <summary>The editor's level as the setup editor's live characters: its animation system plays, reads and holds them.</summary>
public sealed class SceneLiveCharacters(EditorScene scene) : ILiveCharacters
{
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

    public LiveFrame? Read(LiveCharacter character, float time)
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
                machines.Add(new LiveMachine(name, machine.State, playing, machine.Time, machine.InTransition));
            }
        }

        Dictionary<string, float> parameters = new(StringComparer.Ordinal);
        foreach (string name in instance.Graph.SetupParameters.Keys)
        {
            parameters[name] = instance.GetParameter(name);
        }

        string[] tags = [.. instance.Tags.Select(static tag => tag.ToString())];
        LivePose? pose = ReadPose(animation, character.Entity);
        return new LiveFrame(time, machines, parameters, tags, pose);
    }

    public void Mock(LiveCharacter character, string parameter, float value) => Animation?.Mock(character.Entity, parameter, value);

    public void Unmock(LiveCharacter character, string parameter) => Animation?.Unmock(character.Entity, parameter);

    public void MockTags(LiveCharacter character, IReadOnlyList<string> tags)
    {
        Tag[] held = [.. tags.Select(static tag => new Tag(tag))];
        Animation?.MockTags(character.Entity, held);
    }

    public void ClearMocks(LiveCharacter character) => Animation?.ClearMocks(character.Entity);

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
