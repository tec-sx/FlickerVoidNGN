using System.IO;
using System.Text.Json;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Presentation.Audio;

/// <summary>
/// The effects "askMusic" and "releaseMusic": <c>{ "type": "askMusic", "tag": "Music.Street.Inn" }</c> asks the music for the cues,
/// layers and shots under a tag, and the release takes one ask back. A game without sound reads them and does nothing.
/// </summary>
public sealed class AskMusicEffect : Effect
{
    public const string AskName = "askMusic";
    public const string ReleaseName = "releaseMusic";

    private readonly AudioManager? _audio;

    public Tag Tag;

    /// <summary>Whether it takes an ask back.</summary>
    public bool Releases;

    public AskMusicEffect(AudioManager? audio)
    {
        _audio = audio;
    }

    public override void Apply(in RuleContext context)
    {
        if (_audio is null)
        {
            return;
        }

        if (Releases)
        {
            _audio.Music.Release(Tag);
        }
        else
        {
            _audio.Music.Ask(Tag);
        }
    }

    internal static AskMusicEffect Read(AudioManager? audio, TagRegistry tags, JsonElement data, bool releases)
    {
        AskMusicEffect effect = new AskMusicEffect(audio);
        effect.Releases = releases;
        effect.Tag = AudioReading.ReadTag(data, "tag"u8, tags);
        if (effect.Tag.IsNone)
        {
            throw new InvalidDataException("An askMusic or releaseMusic effect names its tag.");
        }

        return effect;
    }
}
