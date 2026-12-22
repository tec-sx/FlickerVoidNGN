namespace Straylight.Extensions.Presentation.Music.Arrangement;

/// <summary>
/// How many mixer frames each sound of an arrangement lasts as the player loaded it (stretched to the arrangement's tempo): its
/// layers' clips and fills, by layer and by index, and its shots; 0 for a sound that can't be played.
/// </summary>
public sealed class MusicLengths
{
    public readonly long[][] Clips;
    public readonly long[][] Fills;
    public readonly long[] Shots;

    /// <summary>Every length 0, sized to the arrangement's layers and shots as they are now.</summary>
    public MusicLengths(MusicArrangement arrangement)
    {
        int layers = arrangement.Layers.Count;
        Clips = new long[layers][];
        Fills = new long[layers][];
        for (int i = 0; i < layers; i++)
        {
            MusicLayer layer = arrangement.Layers[i];
            Clips[i] = new long[layer.Clips.Count];
            Fills[i] = new long[layer.Fills.Count];
        }

        Shots = new long[arrangement.Shots.Count];
    }
}
