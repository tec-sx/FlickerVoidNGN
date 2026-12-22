using System.Globalization;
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
        ImGui.TextUnformatted("Animators " + statistics.Animators + ", animated " + statistics.Animated + ", posed " + statistics.Posed);
        ImGui.TextUnformatted("Events " + statistics.Events + ", timelines " + statistics.Timelines);
        ImGui.TextUnformatted("Actors made " + statistics.ActorsMade + ", files read " + statistics.FilesRead);
        ImGui.Separator();
        Row("Gather", statistics.GatherMilliseconds);
        Row("Pose", statistics.PoseMilliseconds);
        Row("Finish", statistics.FinishMilliseconds);
        Row("Update", statistics.UpdateMilliseconds);
    }

    private static void Row(string name, double milliseconds)
    {
        string time = (milliseconds * 1000).ToString("0.0", CultureInfo.InvariantCulture);
        ImGui.TextUnformatted(name.PadRight(8) + time.PadLeft(9) + " µs");
    }
}
