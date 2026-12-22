using Straylight.Extensions.Presentation.Camera.Cues;
using Straylight.Framework;
using Straylight.Framework.Gameplay.Physics.Triggers;

namespace Straylight.Extensions.Presentation.Camera;

/// <summary>
/// The camera's frame, after the frame's end and before the picture is presented: the cues look who is inside their areas when that
/// changed, then the director moves its transition on by real seconds. It runs while paused, so a fade under a menu ends, and not
/// while editing, where the editor chooses the view.
/// </summary>
internal sealed class CameraSystem : GameSystem
{
    private readonly Game _game;
    private readonly CameraDirector _director;
    private readonly CameraCueKind _cues;
    private readonly TriggerTable _triggers;
    private long _seen;

    public CameraSystem(Game game, CameraDirector director, CameraCueKind cues)
        : base("Camera")
    {
        _game = game;
        _director = director;
        _cues = cues;
        _triggers = game.Physics.Triggers;
        RunsWhilePaused = true;
    }

    public override void Update(in FrameTime time)
    {
        if (_cues.Count > 0 && _triggers.IsKnown && _triggers.Changes != _seen)
        {
            _seen = _triggers.Changes;
            _cues.Look(_triggers, _game);
        }

        _director.Update(time.UnscaledSeconds);
    }
}
