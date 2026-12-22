using Straylight.Extensions.Presentation.Music.Arrangement;

namespace Straylight.Extensions.Presentation.Music.Playing;

/// <summary>An arrangement on a bus's stack: whether it is held under another, the bar it plays or was held at (counted from 1), and how many layers sounded.</summary>
public readonly struct MusicStackEntry
{
    public readonly MusicArrangement Arrangement;
    public readonly bool IsHeld;
    public readonly double Bar;
    public readonly int Layers;

    public MusicStackEntry(MusicArrangement arrangement, bool isHeld, double bar, int layers)
    {
        Arrangement = arrangement;
        IsHeld = isHeld;
        Bar = bar;
        Layers = layers;
    }
}
