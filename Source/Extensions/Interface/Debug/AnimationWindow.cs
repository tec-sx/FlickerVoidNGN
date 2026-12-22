using Straylight.Framework.Gameplay.Animation;
using Straylight.Framework.Texts;

namespace Straylight.Extensions.Interface.Debug;

/// <summary>The animation's last frame: animators, how many were animated and posed, events and timelines, and the time of each phase.</summary>
public sealed class AnimationWindow : TextWindow
{
    private readonly AnimationManager _animation;

    public AnimationWindow(AnimationManager animation)
        : base("Animation", "Framework")
    {
        _animation = animation;
    }

    protected override void Write(DebugText line)
    {
        AnimationStatistics statistics = _animation.Statistics;
        line.Add("Animators ").Add(statistics.Animators).Add(", animated ").Add(statistics.Animated).Add(", posed ").Add(statistics.Posed).End();
        line.Add("Events ").Add(statistics.Events).Add(", timelines ").Add(statistics.Timelines).End();
        line.Add("Actors made ").Add(statistics.ActorsMade).Add(", files read ").Add(statistics.FilesRead).End();
        line.End();
        line.AddTime("Gather", statistics.GatherMilliseconds).End();
        line.AddTime("Pose", statistics.PoseMilliseconds).End();
        line.AddTime("Finish", statistics.FinishMilliseconds).End();
        line.AddTime("Update", statistics.UpdateMilliseconds).End();
    }
}
