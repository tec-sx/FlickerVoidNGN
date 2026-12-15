using System.IO;
using System.Text.Json;
using Straylight.Framework.Presentation.Audio.Music;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Presentation.Audio;

/// <summary>
/// The effect "playMusic": <c>{ "type": "playMusic", "music": "Music/Cellar.slmusic" }</c> plays an arrangement in place of its bus's
/// music, on that one's next bar. A game without sound reads it and does nothing.
/// </summary>
public sealed class PlayMusicEffect : Effect
{
    public const string Name = "playMusic";

    private readonly AudioManager? _audio;

    public string Music = "";

    public PlayMusicEffect(AudioManager? audio)
    {
        _audio = audio;
    }

    public override void Apply(in RuleContext context)
    {
        if (_audio is null)
        {
            return;
        }

        MusicArrangement? arrangement = _audio.Library.FindMusic(Music);
        if (arrangement is not null)
        {
            _audio.Music.Play(arrangement);
        }
    }

    internal static PlayMusicEffect Read(AudioManager? audio, JsonElement data)
    {
        PlayMusicEffect effect = new PlayMusicEffect(audio);
        effect.Music = AudioReading.ReadText(data, "music"u8, "");
        if (effect.Music.Length == 0)
        {
            throw new InvalidDataException("A playMusic effect names its music.");
        }

        return effect;
    }
}
