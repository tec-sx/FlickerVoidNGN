using System.IO;
using System.Text.Json;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Presentation.Audio;

/// <summary>
/// The effect "playMusicShot": <c>{ "type": "playMusicShot", "shot": "Music.Shot.KeyFound" }</c> fires the shots under a tag of the
/// music heard (else of the ambience), each on its next block. A game without sound reads it and does nothing.
/// </summary>
public sealed class PlayMusicShotEffect : Effect
{
    public const string Name = "playMusicShot";

    private readonly AudioManager? _audio;

    public Tag Shot;

    public PlayMusicShotEffect(AudioManager? audio)
    {
        _audio = audio;
    }

    public override void Apply(in RuleContext context)
    {
        if (_audio is not null)
        {
            _audio.Music.Trigger(Shot);
        }
    }

    internal static PlayMusicShotEffect Read(AudioManager? audio, TagRegistry tags, JsonElement data)
    {
        PlayMusicShotEffect effect = new PlayMusicShotEffect(audio);
        effect.Shot = AudioReading.ReadTag(data, "shot"u8, tags);
        if (effect.Shot.IsNone)
        {
            throw new InvalidDataException("A playMusicShot effect names its shot.");
        }

        return effect;
    }
}
