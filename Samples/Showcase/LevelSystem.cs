using System;
using System.Numerics;
using Straylight.Engine.Graphics.Cameras;
using Straylight.Extensions.Camera;
using Straylight.Extensions.Camera.Transitions;
using Straylight.Framework;
using Straylight.Framework.Direction.Cameras;
using Straylight.Framework.Entities;
using Straylight.Framework.Input;
using Straylight.Framework.Rules;
using Straylight.Framework.Scenes;

namespace Straylight.Samples.Showcase;

/// <summary>
/// The visitor's hand: PageDown and PageUp go to the next and the previous level through a dark picture, C to the level's next camera,
/// W, A, S and D move it slowly over the ground, and the full stop and the comma turn the hour, by which each level's environment
/// changes its light, and the wood its season. Escape ends the game.
/// </summary>
public sealed class LevelSystem : GameSystem
{
    private const float FadeSeconds = 0.4f;
    private const float BlendSeconds = 1.5f;
    private const float HoursPerSecond = 0.6f;

    /// <summary>The share of what the picture shows that the camera moves over in a second.</summary>
    private const float PicturesPerSecond = 0.25f;
    private const float LeastMetresPerSecond = 1.5f;

    private readonly Game _game;
    private readonly ActionManager _input;
    private readonly CameraTable _cameras;
    private readonly CameraDirector _director;
    private readonly Tag _next;
    private readonly Tag _previous;
    private readonly Tag _camera;
    private readonly Tag _move;
    private readonly Tag _hour;
    private readonly Tag _quit;
    private int _fade;
    private string? _wanted;
    private Scene? _left;

    public LevelSystem(Game game, ActionManager input, CameraTable cameras, CameraDirector director)
        : base("levels")
    {
        _game = game;
        _input = input;
        _cameras = cameras;
        _director = director;
        _next = game.Tags.Declare("Input.NextLevel");
        _previous = game.Tags.Declare("Input.PreviousLevel");
        _camera = game.Tags.Declare("Input.NextCamera");
        _move = game.Tags.Declare("Input.Move");
        _hour = game.Tags.Declare("Input.Hour");
        _quit = game.Tags.Declare("Input.Quit");
    }

    public override void Update(in FrameTime time)
    {
        if (_input.WasPressed(_quit))
        {
            _game.RequestExit();
        }

        if (_left is not null)
        {
            Arrive();
            return;
        }

        if (_wanted is not null)
        {
            Leave();
            return;
        }

        if (_input.WasPressed(_next))
        {
            Ask(1);
        }
        else if (_input.WasPressed(_previous))
        {
            Ask(-1);
        }

        if (_input.WasPressed(_camera))
        {
            ShowNextCamera();
        }

        TurnHour(time.UnscaledSeconds);
        MoveCamera(time.UnscaledSeconds);
    }

    private void Ask(int step)
    {
        Scene? scene = _game.Scenes.Main;
        if (scene is null)
        {
            return;
        }

        ReadOnlySpan<string> levels = LevelsModule.Levels;
        int at = 0;
        for (int i = 0; i < levels.Length; i++)
        {
            if (LevelsModule.GetPath(levels[i]) == scene.Path)
            {
                at = i;
            }
        }

        int to = (at + step + levels.Length) % levels.Length;
        _wanted = LevelsModule.GetPath(levels[to]);
        _fade = _director.FadeScreen(Vector3.Zero, 1, FadeSeconds);
    }

    // The clock is put back to its first midnight, from which a level's environment starts it at the level's own hour.
    private void Leave()
    {
        if (_wanted is null || !_director.HasEnded(_fade))
        {
            return;
        }

        _left = _game.Scenes.Main;
        _game.Clock.Set(0, 0);
        _game.Scenes.Travel(_wanted, Tag.None);
        _wanted = null;
    }

    // A level that can't be read leaves the game where it was, so the picture comes back either way.
    private void Arrive()
    {
        if (_game.Scenes.Main == _left && _game.Scenes.IsTravelling)
        {
            return;
        }

        _left = null;
        _director.FadeScreen(Vector3.Zero, 0, FadeSeconds);
    }

    private void ShowNextCamera()
    {
        ReadOnlySpan<Entity> cameras = _cameras.Entities;
        int at = cameras.IndexOf(_director.Live);
        if (at < 0 || cameras.Length < 2)
        {
            return;
        }

        Entity next = cameras[(at + 1) % cameras.Length];
        CameraTransition blend = CameraTransition.Dissolve(BlendSeconds);
        _director.Switch(next, in blend);
    }

    private void TurnHour(float seconds)
    {
        float turn = _input.GetValue(_hour) * HoursPerSecond * seconds;
        if (turn == 0)
        {
            return;
        }

        float hour = _game.Clock.Hour + turn;
        if (hour < 0)
        {
            hour += 24;
        }

        _game.Clock.Set(_game.Clock.Day, hour % 24);
    }

    private void MoveCamera(float seconds)
    {
        Vector2 move = _input.GetVector(_move);
        Entity camera = _director.Live;
        if (move == Vector2.Zero || !_cameras.Has(camera))
        {
            return;
        }

        Quaternion rotation = _cameras.GetShownRotation(camera);
        Vector3 right = Vector3.Transform(Vector3.UnitX, rotation);
        right.Y = 0;
        right = Vector3.Normalize(right);
        Vector3 ahead = Vector3.Cross(Vector3.UnitY, right);
        CameraProjection projection = _cameras.GetShownProjection(camera);
        float speed = LeastMetresPerSecond;
        if (projection.Kind == ProjectionKind.Orthographic)
        {
            speed = Math.Max(projection.OrthographicHeight * PicturesPerSecond, LeastMetresPerSecond);
        }

        Transform place = _game.Transforms.GetLocal(camera);
        place.Position += ((right * move.X) + (ahead * move.Y)) * speed * seconds;
        _game.Transforms.SetLocal(camera, in place);
    }
}
