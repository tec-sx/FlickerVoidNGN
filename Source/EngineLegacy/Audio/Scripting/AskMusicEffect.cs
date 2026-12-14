using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Audio.Scripting;

/// <summary>Asks the music for a tag, bringing in the cues and layers that carry it, until a <see cref="ReleaseMusicEffect"/> lets it go.</summary>
public sealed class AskMusicEffect : Effect
{
    public Tag Tag { get; set; }

    public override void Apply(ConditionContext context)
    {
        IMusicPlayer? music = context.GetService<IMusicPlayer>();
        music?.Ask(Tag);
    }

    public override string Describe() => $"Ask the music for {Tag.Name}";
}
