using System;
using System.Numerics;
using Straylight.Engine.Services.SLMath;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Physics;

namespace Straylight.Samples.Courtyard;

/// <summary>
/// Walks each agent to a point and succeeds there: <c>{ "type": "walkTo", "to": "around" }</c> picks a point within the walker's
/// radius of home, <c>"target"</c> a step short of whom the tree's target names. The point is kept in the agent's <c>Keeper.Goal</c>.
/// A walker with a kinematic body is moved through the physics, so it pushes what it walks into and areas notice it.
/// </summary>
public sealed class WalkToTask : BehaviourTask
{
    private const float StandOff = 1;

    private readonly CourtyardKit _kit;
    private readonly bool _toTarget;

    public WalkToTask(CourtyardKit kit, bool toTarget)
    {
        _kit = kit;
        _toTarget = toTarget;
    }

    public override void Enter(ReadOnlySpan<Entity> agents, in BehaviourContext context)
    {
        TransformManager transforms = _kit.Game.Transforms;
        ref SeededRandom random = ref _kit.Game.Random.Get(_kit.RandomStream);
        for (int i = 0; i < agents.Length; i++)
        {
            Walker walker = _kit.Walkers.Get(agents[i]);
            Vector3 goal;
            if (_toTarget)
            {
                Vector3 here = transforms.GetWorldPosition(agents[i]);
                Vector3 target = transforms.GetWorldPosition(context.Behaviour.GetTarget(agents[i]));
                Vector3 away = here - target;
                away.Y = 0;
                away = Vector3.Normalize(away);
                goal = target + away * StandOff;
                goal.Y = here.Y;
            }
            else
            {
                float angle = random.NextSingle() * MathF.Tau;
                float distance = random.NextSingle() * walker.Radius;
                goal = walker.Home + new Vector3(MathF.Cos(angle) * distance, 0, MathF.Sin(angle) * distance);
            }

            context.Behaviour.SetValue(agents[i], _kit.GoalKey, BehaviourValue.From(goal));
        }
    }

    public override void Update(ReadOnlySpan<Entity> agents, Span<TaskStatusType> status, in BehaviourContext context)
    {
        TransformManager transforms = _kit.Game.Transforms;
        PhysicsManager physics = _kit.Game.Physics;
        for (int i = 0; i < agents.Length; i++)
        {
            if (status[i] != TaskStatusType.Running)
            {
                continue;
            }

            Entity agent = agents[i];
            float step = _kit.Walkers.Get(agent).Speed * context.Seconds;
            Vector3 goal = context.Behaviour.GetValue(agent, _kit.GoalKey).AsPoint;
            Transform place = transforms.GetLocal(agent);
            Vector3 left = goal - place.Position;
            float distance = left.Length();
            if (distance <= step)
            {
                place.Position = goal;
                status[i] = TaskStatusType.Succeeded;
            }
            else
            {
                place.Position += left * (step / distance);
            }

            if (physics.HasBody(agent))
            {
                physics.MoveKinematic(agent, place.Position, place.Rotation);
            }
            else
            {
                transforms.SetLocal(agent, place);
            }
        }
    }
}
