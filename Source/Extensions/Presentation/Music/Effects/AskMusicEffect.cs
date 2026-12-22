using System.Text.Json;
using Straylight.Extensions.Presentation.Music.Playing;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Presentation.Music.Effects;

/// <summary>
/// The effects "askMusic" and "releaseMusic": <c>{ "type": "askMusic", "tag": "Music.Street.Inn" }</c> asks the music for the cues,
/// layers and shots under a tag, and the release takes one ask back. A game without sound reads them and does nothing.
/// </summary>
public sealed class AskMusicEffect : Effect
{
    public const string AskName = "askMusic";
    public const string ReleaseName = "releaseMusic";

    private readonly MusicPlayer? _player;

    public Tag Tag;

    /// <summary>Whether it takes an ask back.</summary>
    public bool Releases;

    public AskMusicEffect(MusicPlayer? player)
    {
        _player = player;
    }

    public override void Apply(in RuleContext context)
    {
        if (_player is null)
        {
            return;
        }

        if (Releases)
        {
            _player.Release(Tag);
        }
        else
        {
            _player.Ask(Tag);
        }
    }

    internal static AskMusicEffect Read(MusicPlayer? player, TagRegistry tags, JsonElement data, bool releases)
    {
        AskMusicEffect effect = new AskMusicEffect(player);
        FieldReader fields = FieldReader.ForRule(data);
        effect.Releases = releases;
        effect.Tag = fields.Tag("tag"u8, tags);
        if (effect.Tag.IsNone)
        {
            fields.Tell("tag"u8, "is left out.");
        }

        return effect;
    }
}
