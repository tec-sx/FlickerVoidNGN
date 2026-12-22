using System.Text.Json;
using Straylight.Extensions.Presentation.Music.Playing;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Presentation.Music.Effects;

/// <summary>
/// The effect "playMusicShot": <c>{ "type": "playMusicShot", "shot": "Music.Shot.KeyFound" }</c> fires the shots under a tag of the
/// music heard (else of the ambience), each on its next block. A game without sound reads it and does nothing.
/// </summary>
public sealed class PlayMusicShotEffect : Effect
{
    public const string Name = "playMusicShot";

    private readonly MusicPlayer? _player;

    public Tag Shot;

    public PlayMusicShotEffect(MusicPlayer? player)
    {
        _player = player;
    }

    public override void Apply(in RuleContext context)
    {
        if (_player is not null)
        {
            _player.Trigger(Shot);
        }
    }

    internal static PlayMusicShotEffect Read(MusicPlayer? player, TagRegistry tags, JsonElement data)
    {
        PlayMusicShotEffect effect = new PlayMusicShotEffect(player);
        FieldReader fields = FieldReader.ForRule(data);
        effect.Shot = fields.Tag("shot"u8, tags);
        if (effect.Shot.IsNone)
        {
            fields.Tell("shot"u8, "is left out.");
        }

        return effect;
    }
}
