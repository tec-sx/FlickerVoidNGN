using Straylight.Extensions.Presentation.Music.Playing;
using Straylight.Framework.Saves;

namespace Straylight.Extensions.Presentation.Music.Arrangement;

/// <summary>The music's share of a save: the music each bus plays with the bar it reached, what was held under it, and the tags scripts asked for.</summary>
public sealed class MusicSection : SaveSection
{
    private readonly MusicPlayer _player;

    public MusicSection(MusicPlayer player)
    {
        _player = player;
    }

    public override string Name
    {
        get
        {
            return "music";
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
        _player.Save(writer);
    }

    public override void Read(ref SaveReader reader, int version)
    {
        _player.Load(ref reader);
    }

    public override void Reset()
    {
        _player.Reset();
    }
}
