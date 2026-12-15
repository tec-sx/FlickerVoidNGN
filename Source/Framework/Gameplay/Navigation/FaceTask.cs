using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Navigation;

/// <summary>
/// Turns each agent in place to face what one of its values names, a point or an entity, and succeeds once it does:
/// <c>{ "type": "face", "to": "Keeper.Gather" }</c>. It fails when the value names nothing, when the agent is not a mover, and when
/// something else takes the mover over; leaving the state stops a turn.
/// </summary>
public sealed class FaceTask : BehaviourTask
{
    private readonly NavigationManager _navigation;

    public Tag Key;

    public FaceTask(NavigationManager navigation)
    {
        _navigation = navigation;
    }

    public override void Enter(ReadOnlySpan<Entity> agents, in BehaviourContext context)
    {
        MoverTable movers = _navigation.Movers;
        for (int i = 0; i < agents.Length; i++)
        {
            Entity agent = agents[i];
            if (!movers.Has(agent))
            {
                continue;
            }

            Vector3 point;
            if (!NavigationTasks.TryGetPoint(_navigation.Transforms, context.Behaviour.GetValue(agent, Key), out point))
            {
                movers.Block(agent, Vector3.Zero);
                continue;
            }

            movers.Face(agent, point);
        }
    }

    public override void Update(ReadOnlySpan<Entity> agents, Span<TaskStatusType> status, in BehaviourContext context)
    {
        MoverTable movers = _navigation.Movers;
        for (int i = 0; i < agents.Length; i++)
        {
            if (status[i] != TaskStatusType.Running)
            {
                continue;
            }

            Entity agent = agents[i];
            if (!movers.Has(agent))
            {
                status[i] = TaskStatusType.Failed;
                continue;
            }

            MoverStateType state = movers.GetState(agent);
            if (state == MoverStateType.Idle)
            {
                status[i] = TaskStatusType.Succeeded;
            }
            else if (state != MoverStateType.Turning)
            {
                status[i] = TaskStatusType.Failed;
            }
        }
    }

    public override void Leave(ReadOnlySpan<Entity> agents, in BehaviourContext context)
    {
        MoverTable movers = _navigation.Movers;
        for (int i = 0; i < agents.Length; i++)
        {
            Entity agent = agents[i];
            if (movers.Has(agent) && movers.GetState(agent) == MoverStateType.Turning)
            {
                movers.Stop(agent);
            }
        }
    }

    internal static Func<JsonElement, BehaviourTask> Reader(NavigationManager navigation, TagRegistry tags)
    {
        return data => Read(navigation, tags, data);
    }

    private static FaceTask Read(NavigationManager navigation, TagRegistry tags, JsonElement data)
    {
        FaceTask task = new FaceTask(navigation);
        task.Key = NavigationTasks.ReadKey(tags, data, "face");
        return task;
    }
}
