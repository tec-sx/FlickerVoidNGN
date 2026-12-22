using Hexa.NET.ImGui;
using Straylight.Framework.Gameplay.Animation;

namespace Straylight.Extensions.Interface.Debug;

/// <summary>The animation's last frame: animators, how many were animated and posed, events and timelines, and the time of each phase.</summary>
public sealed class AnimationWindow : DebugWindow
{
    private readonly AnimationManager _animation;

    public AnimationWindow(AnimationManager animation)
        : base("Animation", "Framework")
    {
        _animation = animation;
    }

    public override void Draw()
    {
        AnimationStatistics statistics = _animation.Statistics;
        DebugText line = DebugText.Line;
        line.Add("Animators ").Add(statistics.Animators).Add(", animated ").Add(statistics.Animated).Add(", posed ").Add(statistics.Posed).Draw();
        line.Add("Events ").Add(statistics.Events).Add(", timelines ").Add(statistics.Timelines).Draw();
        line.Add("Actors made ").Add(statistics.ActorsMade).Add(", files read ").Add(statistics.FilesRead).Draw();
        ImGui.Separator();
        line.AddTime("Gather", statistics.GatherMilliseconds).Draw();
        line.AddTime("Pose", statistics.PoseMilliseconds).Draw();
        line.AddTime("Finish", statistics.FinishMilliseconds).Draw();
        line.AddTime("Update", statistics.UpdateMilliseconds).Draw();
    }
}
