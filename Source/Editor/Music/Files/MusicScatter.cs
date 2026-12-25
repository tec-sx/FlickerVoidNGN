using System.Collections.Generic;

namespace Straylight.Editor.Music.Files;

/// <summary>A layer's scatter as its file holds it: the sounds thrown about the ears, their order, how often and how far.</summary>
public sealed class MusicScatter
{
    public List<string> Sounds { get; set; } = new List<string>();

    public MusicScatterOrder Order { get; set; }

    public int Seed { get; set; }

    public float EveryMin { get; set; } = 10;

    public float EveryMax { get; set; } = 30;

    public float Near { get; set; } = 5;

    public float Far { get; set; } = 15;
}
