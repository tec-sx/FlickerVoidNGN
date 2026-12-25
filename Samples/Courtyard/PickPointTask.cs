using System;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;

namespace Straylight.Samples.Courtyard;

/// <summary>
/// Picks a point within the walker's radius of home for each agent as it enters, keeps it in the agent's <c>Keeper.Goal</c>, and
/// succeeds: <c>{ "type": "pickPoint" }</c>. The Navigation part's <c>moveTo</c> walks there.
/// </summary>
public sealed class PickPointTask : BehaviourTask
{
    private readonly CourtyardGame _yard;

    public PickPointTask(CourtyardGame yard)
    {
        _yard = yard;
    }

    public override void Enter(ReadOnlySpan<Entity> agents, in BehaviourContext context)
    {
        ref SeededRandom random = ref _yard.Game.Random.Get(_yard.RandomStream);
        for (int i = 0; i < agents.Length; i++)
        {
            Walker walker = _yard.Walkers.Get(agents[i]);
            float angle = random.NextSingle() * MathF.Tau;
            float distance = random.NextSingle() * walker.Radius;
            Vector3 goal = walker.Home + new Vector3(MathF.Cos(angle) * distance, 0, MathF.Sin(angle) * distance);
            context.Behaviour.SetValue(agents[i], _yard.GoalKey, BehaviourValue.From(goal));
        }
    }

    public override void Update(ReadOnlySpan<Entity> agents, Span<TaskStatusType> status, in BehaviourContext context)
    {
        status.Fill(TaskStatusType.Succeeded);
    }
}
