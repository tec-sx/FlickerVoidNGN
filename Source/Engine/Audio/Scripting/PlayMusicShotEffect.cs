using FlickerVoid.Engine.Audio.Music;
using FlickerVoid.Engine.Gameplay.Conditions;

namespace FlickerVoid.Engine.Audio.Scripting;

/// <summary>Fires a shot of the music heard by its name, on its next line of the grid, such as a chord when a key is found.</summary>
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
