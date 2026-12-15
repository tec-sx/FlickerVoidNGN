namespace Straylight.Framework.Gameplay.Animation;

/// <summary>
/// What the last update did and what it cost: the animators, the characters animated and those whose pose changed, the events
/// passed, the timelines playing, and the time spent gathering on the main thread, posing on the workers and finishing.
/// </summary>
public struct AnimationStatistics
{
    public int Animators;
    public int Animated;
    public int Posed;
    public int Events;
    public int Timelines;
    public double GatherMilliseconds;
    public double PoseMilliseconds;
    public double FinishMilliseconds;
    public double UpdateMilliseconds;
}
