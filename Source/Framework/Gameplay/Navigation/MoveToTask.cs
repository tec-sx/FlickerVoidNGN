using System;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Navigation;

/// <summary>
/// Walks each agent to what one of its values names, a point or an entity, and succeeds on arriving:
/// <c>{ "type": "moveTo", "to": "Keeper.Goal", "near": 1, "run": false }</c>, arriving once the way left is no longer than
/// <c>near</c> (left out, 0). An entity that walks off is followed. It fails when there is no way, when the value names nothing,
/// when the agent is not a mover, and when something else takes the mover over; leaving the state stops a walk.
/// </summary>
public sealed class MoveToTask : BehaviourTask
{
    private const float FollowDistance = 0.5f;

    private readonly NavigationManager _navigation;

    public Tag Key;
    public float Near;
    public bool Run;

    public MoveToTask(NavigationManager navigation)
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
            if (!TryGetPoint(agent, in context, out point))
            {
                movers.Block(agent, Vector3.Zero);
                continue;
            }

            movers.MoveTo(agent, point, Run, Near);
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
            else if (state != MoverStateType.Walking)
            {
                status[i] = TaskStatusType.Failed;
            }
            else
            {
                FollowTarget(agent, in context);
            }
        }
    }

    public override void Leave(ReadOnlySpan<Entity> agents, in BehaviourContext context)
    {
        MoverTable movers = _navigation.Movers;
        for (int i = 0; i < agents.Length; i++)
        {
            Entity agent = agents[i];
            if (movers.Has(agent) && movers.GetState(agent) == MoverStateType.Walking)
            {
                movers.Stop(agent);
            }
        }
    }

    internal static Func<JsonElement, BehaviourTask> Reader(NavigationManager navigation, TagRegistry tags)
    {
        return data => Read(navigation, tags, data);
    }

    private static MoveToTask Read(NavigationManager navigation, TagRegistry tags, JsonElement data)
    {
        MoveToTask task = new MoveToTask(navigation);
        task.Key = NavigationTasks.ReadKey(tags, data, "moveTo");
        task.Near = NavigationScenes.ReadNumber(data, "near"u8, 0);
        task.Run = NavigationScenes.ReadSwitch(data, "run"u8, false);
        if (task.Near < 0)
        {
            throw new InvalidDataException("A moveTo task's near is not below 0.");
        }

        return task;
    }

    // An entity named by the value walks off: the way is found again to where it is now.
    private void FollowTarget(Entity agent, in BehaviourContext context)
    {
        BehaviourValue value = context.Behaviour.GetValue(agent, Key);
        if (value.Kind != BehaviourValueKindType.Entity)
        {
            return;
        }

        Entity target = value.AsEntity;
        TransformManager transforms = _navigation.Transforms;
        if (!transforms.Has(target))
        {
            return;
        }

        MoverTable movers = _navigation.Movers;
        Vector3 now = transforms.GetWorldPosition(target);
        Vector3 going = movers.GetDestination(agent);
        float limit = MathF.Max(Near, FollowDistance);
        if (Vector3.DistanceSquared(now, going) > limit * limit)
        {
            movers.MoveTo(agent, now, Run, Near);
        }
    }

    private bool TryGetPoint(Entity agent, in BehaviourContext context, out Vector3 point)
    {
        return NavigationTasks.TryGetPoint(_navigation.Transforms, context.Behaviour.GetValue(agent, Key), out point);
    }
}
