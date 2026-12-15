using System;
using System.Text.Json;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Gameplay.Navigation;

/// <summary>Stops each agent where it stands as it enters, and succeeds: <c>{ "type": "stop" }</c>.</summary>
public sealed class StopTask : BehaviourTask
{
    private readonly NavigationManager _navigation;

    public StopTask(NavigationManager navigation)
    {
        _navigation = navigation;
    }

    public override void Enter(ReadOnlySpan<Entity> agents, in BehaviourContext context)
    {
        MoverTable movers = _navigation.Movers;
        for (int i = 0; i < agents.Length; i++)
        {
            if (movers.Has(agents[i]))
            {
                movers.Stop(agents[i]);
            }
        }
    }

    public override void Update(ReadOnlySpan<Entity> agents, Span<TaskStatusType> status, in BehaviourContext context)
    {
        status.Fill(TaskStatusType.Succeeded);
    }

    internal static Func<JsonElement, BehaviourTask> Reader(NavigationManager navigation)
    {
        return data => new StopTask(navigation);
    }
}
