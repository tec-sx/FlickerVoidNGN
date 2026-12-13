using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Audio.Scripting;

/// <summary>Lets go of a tag an <see cref="AskMusicEffect"/> asked the music for.</summary>
public sealed class ReleaseMusicEffect : Effect
{
    public Tag Tag { get; set; }

    public override void Apply(ConditionContext context)
    {
        IMusicPlayer? music = context.GetService<IMusicPlayer>();
        music?.Release(Tag);
    }

    public override string Describe() => $"Release the music's {Tag.Name}";
}
