using Straylight.Framework;

namespace Straylight.Extensions.Presentation.Environment;

/// <summary>The environment's frame, after the frame's end and before the mood is built: the hour's light laid. It runs while paused and while editing, so the editor shows the hour's light.</summary>
internal sealed class EnvironmentSystem : GameSystem
{
    private readonly DayLight _light;

    public EnvironmentSystem(DayLight light)
        : base("Environment")
    {
        _light = light;
        RunsWhilePaused = true;
        RunsWhileEditing = true;
    }

    public override void Update(in FrameTime time)
    {
        _light.Update();
    }
}
