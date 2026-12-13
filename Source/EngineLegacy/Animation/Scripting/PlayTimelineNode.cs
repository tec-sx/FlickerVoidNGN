using Arch.Core;

using FlickerVoid.EngineLegacy.Animation.Frames;
using FlickerVoid.EngineLegacy.Animation.Timelines;
using FlickerVoid.EngineLegacy.Flow.Graphs;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Animation.Scripting;

/// <summary>
/// Plays a timeline of a character's setup on it, as <see cref="PlayTimelineEffect"/> does, then passes the signal on once it ends
/// (or won't play) unless told not to wait; resumed from a save, it waits for the timeline the save plays on.
/// </summary>
public sealed class PlayTimelineNode : FlowNode<FlowOutput>
{
    /// <summary>The timeline's name in the player's setup, such as <c>Use.Door</c>.</summary>
    public string Timeline { get; set; } = string.Empty;

    /// <summary>The name of the character that plays it; empty takes the run's instigator.</summary>
    [EntityReference]
    public string Player { get; set; } = string.Empty;

    /// <summary>The name of what it is played toward; empty takes the run's target.</summary>
    [EntityReference]
    public string Target { get; set; } = string.Empty;

    public bool Wait { get; set; } = true;

    public override string Describe() => $"Play {Timeline}";

    protected override void Execute(FlowContext<FlowOutput> context)
    {
        AnimationSystem? animation = context.Conditions.GetService<AnimationSystem>();
        if (animation is null)
        {
            context.Trigger(FlowOutput.Out);
            return;
        }

        Entity player = TimelineStarts.Find(animation, Player, context.Conditions.Instigator);
        Entity target = TimelineStarts.Find(animation, Target, context.Conditions.Target);
        if (!Wait)
        {
            animation.PlayTimeline(player, Timeline, target);
            context.Trigger(FlowOutput.Out);
            return;
        }

        context.StayActive();
        TimelineWait wait = CreateWait(context);
        animation.PlayTimeline(player, Timeline, target, wait: wait);
    }

    protected override void Resume(FlowContext<FlowOutput> context)
    {
        AnimationSystem? animation = context.Conditions.GetService<AnimationSystem>();
        if (animation is null || !Wait)
        {
            context.Trigger(FlowOutput.Out);
            return;
        }

        context.StayActive();
        Entity player = TimelineStarts.Find(animation, Player, context.Conditions.Instigator);
        TimelineWait wait = CreateWait(context);
        animation.WhenTimelineEnds(player, Timeline, wait);
    }

    protected override void Cleanup(FlowContext<FlowOutput> context)
    {
        AnimationSystem? animation = context.Conditions.GetService<AnimationSystem>();
        FlowWaiter owner = new(context.Run, this);
        animation?.CancelTimelineWaits(owner);
    }

    private TimelineWait CreateWait(FlowContext<FlowOutput> context)
    {
        FlowWaiter owner = new(context.Run, this);
        return new TimelineWait(owner, () => context.Trigger(FlowOutput.Out));
    }
}
