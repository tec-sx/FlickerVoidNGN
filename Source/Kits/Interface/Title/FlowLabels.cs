namespace Straylight.Kits.Interface.Title;

/// <summary>The small capitals of the GAME page's card.</summary>
public sealed class FlowLabels
{
    public FlowLabels(string now, string time, string tracked, string played)
    {
        Now = now;
        Time = time;
        Tracked = tracked;
        Played = played;
    }

    public string Now { get; }

    public string Time { get; }

    public string Tracked { get; }

    public string Played { get; }
}
