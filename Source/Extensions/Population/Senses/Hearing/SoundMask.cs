namespace Straylight.Extensions.Senses.Hearing;

/// <summary>What drowns the sounds about it, such as a band: how much, how far, and whether only while its emitter plays.</summary>
internal struct SoundMask
{
    public float Loudness;
    public float Range;
    public bool WhilePlaying;
}
