namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>
/// Something in a timeline that can't work as it stands, which compiling it tells without refusing it: the sentence, and the lane
/// and clip (in the file's order) it is about, -1 for the timeline as a whole.
/// </summary>
public sealed class TimelineProblem
{
    public readonly string Text;

    public readonly int Lane;

    public readonly int Clip;

    public TimelineProblem(string text, int lane = -1, int clip = -1)
    {
        Text = text;
        Lane = lane;
        Clip = clip;
    }
}
