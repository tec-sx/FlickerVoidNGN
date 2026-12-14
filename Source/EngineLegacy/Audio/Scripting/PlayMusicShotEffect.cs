using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Gameplay.Conditions;

namespace FlickerVoid.EngineLegacy.Audio.Scripting;

/// <summary>Triggers a shot layer of the music heard by its name, queuing its next block in the cue heard, such as a chord when a key is found.</summary>
public sealed class PlayMusicShotEffect : Effect
{
    public string Shot { get; set; } = string.Empty;

    public override void Apply(ConditionContext context)
    {
        IMusicPlayer? music = context.GetService<IMusicPlayer>();
        music?.PlayShot(Shot);
    }

    public override string Describe() => $"Play the music shot {Shot}";
}
