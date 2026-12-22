using System.Text.Json;
using Straylight.Extensions.Presentation.Music.Arrangement;
using Straylight.Extensions.Presentation.Music.Playing;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Presentation.Music.Effects;

/// <summary>
/// The effect "playMusic": <c>{ "type": "playMusic", "music": "Music/Cellar.slmusic" }</c> plays an arrangement in place of its bus's
/// music, on that one's next bar. A game without sound reads it and does nothing.
/// </summary>
public sealed class PlayMusicEffect : Effect
{
    public const string Name = "playMusic";

    private readonly MusicPlayer? _player;
    private readonly MusicLibrary? _library;

    public string Music = "";

    public PlayMusicEffect(MusicPlayer? player, MusicLibrary? library)
    {
        _player = player;
        _library = library;
    }

    public override void Apply(in RuleContext context)
    {
        if (_player is null || _library is null)
        {
            return;
        }

        MusicArrangement? arrangement = _library.Find(Music);
        if (arrangement is not null)
        {
            _player.Play(arrangement);
        }
    }

    internal static PlayMusicEffect Read(MusicPlayer? player, MusicLibrary? library, JsonElement data)
    {
        PlayMusicEffect effect = new PlayMusicEffect(player, library);
        FieldReader fields = FieldReader.ForRule(data);
        effect.Music = fields.Text("music"u8, "");
        if (effect.Music.Length == 0)
        {
            fields.Tell("music"u8, "is left out.");
        }

        return effect;
    }
}
