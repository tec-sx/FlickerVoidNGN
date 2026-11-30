using FlickerVoid.Engine.Audio.Music;
using FlickerVoid.Engine.Gameplay.Conditions;
using FlickerVoid.Engine.Runtime.Components;

namespace FlickerVoid.Engine.Audio.Scripting;

/// <summary>Plays an arrangement as its bus's music or ambience, taking the place of the one there on its next bar.</summary>
public sealed class PlayMusicEffect : Effect
{
    /// <summary>The <c>music</c> data asset.</summary>
    [ContentFile(".fvmusic", ".fvdata", DataType = "music")]
    public string Music { get; set; } = string.Empty;

    public override void Apply(ConditionContext context)
    {
        IMusicPlayer? music = context.GetService<IMusicPlayer>();
        music?.Play(Music);
    }

    public override string Describe() => $"Play the music {Music}";
}
