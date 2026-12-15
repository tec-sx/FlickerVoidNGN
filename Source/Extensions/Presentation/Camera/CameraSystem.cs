using System;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Physics;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Presentation.Camera;

/// <summary>
/// The camera's frame, after the frame's end and before the picture is presented: the cue areas entered and left switch cameras
/// (only while simulating, as physics tells them only then), then the director moves its transition on by real seconds. It runs
/// while paused, so a fade under a menu ends, and not while editing, where the editor chooses the view.
/// </summary>
internal sealed class CameraSystem : GameSystem
{
    private readonly Game _game;
    private readonly CameraDirector _director;
    private readonly CameraCueKind _cues;
    private readonly TriggerTable _triggers;
    private readonly Entity[] _inside = new Entity[1];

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
        if (_game.IsPlaying && !_game.Pauses.IsPaused && _cues.Count > 0)
        {
            HearAreas();
        }

        _director.Update(time.UnscaledSeconds);
    }

    private void HearAreas()
    {
        EntityNames names = _game.Names;
        ReadOnlySpan<TriggerEvent> entered = _triggers.Entered;
        for (int i = 0; i < entered.Length; i++)
        {
            TriggerEvent area = entered[i];
            int row = _cues.GetRow(area.Trigger);
            if (row >= 0)
            {
                RuleContext context = new RuleContext(area.Other, area.Trigger, _game.Facts, _game.EntityTags, _game.Entities);
                _cues.Enter(row, in context, names);
            }
        }

        ReadOnlySpan<TriggerEvent> left = _triggers.Left;
        for (int i = 0; i < left.Length; i++)
        {
            TriggerEvent area = left[i];
            int row = _cues.GetRow(area.Trigger);
            if (row < 0 || _triggers.GetInside(area.Trigger, _inside) > 0)
            {
                continue;
            }

            RuleContext context = new RuleContext(area.Other, area.Trigger, _game.Facts, _game.EntityTags, _game.Entities);
            _cues.Leave(row, in context, names);
        }
    }
}
