using System;
using System.IO;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Presentation.Audio;

/// <summary>
/// The effect "playSound": <c>{ "type": "playSound", "sound": "Sounds/Knock.slsound" }</c> plays on the target, following it, or on
/// the instigator with <c>"on": "instigator"</c>; with neither, or for a flat sound, it is heard as it is. A game without sound reads it and does nothing.
/// </summary>
public sealed class PlaySoundEffect : Effect
{
    public const string Name = "playSound";

    private readonly AudioManager? _audio;

    public string Sound = "";

    /// <summary>Who it plays on.</summary>
    public RuleSubjectType On = RuleSubjectType.Target;

    public PlaySoundEffect(AudioManager? audio)
    {
        _audio = audio;
    }

    public override void Apply(in RuleContext context)
    {
        if (_audio is null)
        {
            return;
        }

        SoundDefinition? sound = _audio.Library.FindSound(Sound);
        if (sound is null)
        {
            return;
        }

        Entity on = context.Get(On);
        if (on.IsNone)
        {
            _audio.PlayFlat(sound);
            return;
        }

        _audio.Play(sound, on);
    }

    internal static PlaySoundEffect Read(AudioManager? audio, JsonElement data)
    {
        PlaySoundEffect effect = new PlaySoundEffect(audio);
        FieldReader fields = FieldReader.Silent(data);
        effect.Sound = fields.Text("sound"u8, "");
        if (effect.Sound.Length == 0)
        {
            throw new InvalidDataException("A playSound effect names its sound.");
        }

        string on = fields.Text("on"u8, "target");
        if (string.Equals(on, "instigator", StringComparison.OrdinalIgnoreCase))
        {
            effect.On = RuleSubjectType.Instigator;
        }

        return effect;
    }
}
