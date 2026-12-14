namespace FlickerVoid.EditorLegacy.Core.Music;

/// <summary>A music area's name chip over the viewport: its name, the tags it asks for, and the pixel it hangs at.</summary>
public sealed record MusicAreaLabel(string Name, IReadOnlyList<AreaAsk> Asks, double X, double Y)
{
    /// <summary>Whether another label shows the same: names, tags and colours, at the same pixel.</summary>
    public bool Shows(MusicAreaLabel? other)
    {
        return other is not null && other.Name == Name && other.X == X && other.Y == Y && other.Asks.SequenceEqual(Asks);
    }
}
