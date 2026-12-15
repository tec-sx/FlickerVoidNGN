using Straylight.Framework.Saves;

namespace Straylight.Framework.Presentation.Audio;

/// <summary>Audio's share of a save: the music each bus plays with the bar it reached, what was held under it, and the tags scripts asked for.</summary>
public sealed class AudioSection : SaveSection
{
    private readonly AudioManager _audio;

    public AudioSection(AudioManager audio)
    {
        _audio = audio;
    }

    public override string Name
    {
        get
        {
            return "audio";
        }
    }

    public override int Version
    {
        get
        {
            return 1;
        }
    }

    public override void Write(SaveWriter writer)
    {
        _audio.Music.Save(writer);
    }

    public override void Read(ref SaveReader reader, int version)
    {
        _audio.Music.Load(ref reader);
    }

    public override void Reset()
    {
        _audio.Music.Reset();
    }
}
