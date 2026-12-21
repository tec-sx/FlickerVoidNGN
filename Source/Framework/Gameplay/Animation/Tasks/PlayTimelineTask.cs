using System;
using System.IO;
using System.Text.Json;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Timelines;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Tasks;

/// <summary>
/// Plays a timeline of each agent's setup on it, toward the entity one of its values names, and succeeds once it played to its
/// end: <c>{ "type": "playTimeline", "timeline": "Use.Door", "toward": "Keeper.Door" }</c>. It fails when the agent has no animator,
/// when the timeline won't play (its setup has none of the name, or it plays one that can't be cut) and when it is cut short;
/// leaving the state cuts it where it can be cut. With <c>"wait": false</c> it succeeds at once and leaves the timeline playing.
/// </summary>
public sealed class PlayTimelineTask : BehaviourTask
{
    public const string Name = "playTimeline";

    private readonly AnimationManager _animation;

    public string Timeline = "";

    /// <summary>The value naming what it is played toward; <see cref="Tag.None"/> plays it toward nothing.</summary>
    public Tag Toward;

    public bool Wait = true;

    public PlayTimelineTask(AnimationManager animation)
    {
        _animation = animation;
    }

    public override void Enter(ReadOnlySpan<Entity> agents, in BehaviourContext context)
    {
        for (int i = 0; i < agents.Length; i++)
        {
            Entity agent = agents[i];
            if (!_animation.Animators.Has(agent))
            {
                continue;
            }

            Entity target = Entity.None;
            if (!Toward.IsNone)
            {
                BehaviourValue value = context.Behaviour.GetValue(agent, Toward);
                if (value.Kind == BehaviourValueKindType.Entity)
                {
                    target = value.AsEntity;
                }
            }

            _animation.Timelines.Play(agent, Timeline, target);
        }
    }

    public override void Update(ReadOnlySpan<Entity> agents, Span<TaskStatusType> status, in BehaviourContext context)
    {
        TimelinePlayer timelines = _animation.Timelines;
        for (int i = 0; i < agents.Length; i++)
        {
            if (status[i] != TaskStatusType.Running)
            {
                continue;
            }

            Entity agent = agents[i];
            if (!_animation.Animators.Has(agent))
            {
                status[i] = TaskStatusType.Failed;
                continue;
            }

            if (!Wait)
            {
                status[i] = TaskStatusType.Succeeded;
                continue;
            }

            TimelineStatusType played = timelines.GetStatus(agent, Timeline);
            if (played == TimelineStatusType.Ended)
            {
                status[i] = TaskStatusType.Succeeded;
            }
            else if (played != TimelineStatusType.Waiting && played != TimelineStatusType.Playing)
            {
                status[i] = TaskStatusType.Failed;
            }
        }
    }

    public override void Leave(ReadOnlySpan<Entity> agents, in BehaviourContext context)
    {
        if (!Wait)
        {
            return;
        }

        TimelinePlayer timelines = _animation.Timelines;
        for (int i = 0; i < agents.Length; i++)
        {
            Entity agent = agents[i];
            TimelineStatusType played = timelines.GetStatus(agent, Timeline);
            if (played == TimelineStatusType.Playing)
            {
                timelines.Cut(agent);
            }
            else if (played == TimelineStatusType.Waiting)
            {
                timelines.Withdraw(agent, Timeline);
            }
        }
    }

    internal static PlayTimelineTask Read(AnimationManager animation, TagRegistry tags, JsonElement data)
    {
        PlayTimelineTask task = new PlayTimelineTask(animation);
        FieldReader fields = FieldReader.Silent(data);
        task.Timeline = fields.Text("timeline"u8, "");
        if (task.Timeline.Length == 0)
        {
            throw new InvalidDataException("A playTimeline task names its timeline.");
        }

        string toward = fields.Text("toward"u8, "");
        if (toward.Length > 0)
        {
            task.Toward = tags.Declare(toward);
        }

        task.Wait = fields.Switch("wait"u8, true);
        return task;
    }
}
