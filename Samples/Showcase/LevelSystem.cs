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
/// The visitor's hand: PageDown and PageUp go to the next and the previous level through a dark picture and C to the level's next
/// camera. W, A, S and D move the camera over the ground, E and Q up and down, all four times as fast with Shift; the mouse turns it
/// while a button is held and the wheel zooms; one that was moved stands as the level has it again once another is shown. The full
/// stop and the comma turn the hour, by which each level's environment changes its light, and the wood its season. Escape ends the
/// game. <see cref="KeysWindow"/> lists them all.
/// </summary>
public sealed class LevelSystem : GameSystem
{
    private const float FadeSeconds = 0.4f;
    private const float BlendSeconds = 1.5f;
    private const float HoursPerSecond = 0.6f;

    /// <summary>The share of what the picture shows that the camera moves over in a second.</summary>
    private const float PicturesPerSecond = 0.25f;
    private const float LeastMetresPerSecond = 3;
    private const float FasterTimes = 4;

    /// <summary>How far down and up a camera looks, in radians: a little short of straight.</summary>
    private const float LowestPitch = -85 * MathF.PI / 180;
    private const float HighestPitch = 85 * MathF.PI / 180;

    /// <summary>For one on an arm, looking down on the level: any flatter, it would stand in the ground before it and cut through it.</summary>
    private const float HighestOrthographicPitch = -30 * MathF.PI / 180;

    private const float ZoomPerNotch = 1.15f;
    private const float LeastZoom = 0.5f;
    private const float MostZoom = 10;

    private readonly Game _game;
    private readonly ActionManager _input;
    private readonly CameraTable _cameras;
    private readonly CameraDirector _director;
    private readonly Tag _next;
    private readonly Tag _previous;
    private readonly Tag _camera;
    private readonly Tag _move;
    private readonly Tag _rise;
    private readonly Tag _faster;
    private readonly Tag _turn;
    private readonly Tag _look;
    private readonly Tag _zoom;
    private readonly Tag _hour;
    private readonly Tag _quit;
    private int _fade;
    private string? _wanted;
    private Scene? _left;
    private Entity _moved;
    private Transform _place;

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
        _rise = game.Tags.Declare("Input.Rise");
        _faster = game.Tags.Declare("Input.Faster");
        _turn = game.Tags.Declare("Input.Turn");
        _look = game.Tags.Declare("Input.Look");
        _zoom = game.Tags.Declare("Input.Zoom");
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
        Entity camera = _director.Live;
        PutBack(camera);
        if (_cameras.Has(camera))
        {
            MoveCamera(camera, time.UnscaledSeconds);
            TurnCamera(camera);
            ZoomCamera(camera);
        }
    }

    private void Ask(int step)
    {
        Scene? scene = _game.Scenes.Main;
        if (scene is null)
        {
            return;
        }

        ReadOnlySpan<string> levels = ShowcaseGame.Levels;
        int at = 0;
        for (int i = 0; i < levels.Length; i++)
        {
            if (ShowcaseGame.GetPath(levels[i]) == scene.Path)
            {
                at = i;
            }
        }

        int to = (at + step + levels.Length) % levels.Length;
        _wanted = ShowcaseGame.GetPath(levels[to]);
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

    // Over the ground whichever way the camera looks, and straight up and down.
    private void MoveCamera(Entity camera, float seconds)
    {
        Vector2 move = _input.GetVector(_move);
        float rise = _input.GetValue(_rise);
        if (move == Vector2.Zero && rise == 0)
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

        if (_input.IsDown(_faster))
        {
            speed *= FasterTimes;
        }

        Keep(camera);
        Transform place = _game.Transforms.GetLocal(camera);
        place.Position += ((right * move.X) + (ahead * move.Y) + (Vector3.UnitY * rise)) * speed * seconds;
        _game.Transforms.SetLocal(camera, in place);
    }

    // A camera with an arm turns about the place it looks at, the others where they stand.
    private void TurnCamera(Entity camera)
    {
        Vector2 look = _input.GetMovement(_look) * (MathF.PI / 180);
        if (look == Vector2.Zero || !_input.IsDown(_turn))
        {
            return;
        }

        float highest = HighestPitch;
        if (_cameras.GetProjection(camera).Kind == ProjectionKind.Orthographic)
        {
            highest = HighestOrthographicPitch;
        }

        Keep(camera);
        Transform place = _game.Transforms.GetLocal(camera);
        Vector3 ahead = Vector3.Transform(-Vector3.UnitZ, place.Rotation);
        float pitch = MathF.Asin(Math.Clamp(ahead.Y, -1, 1));
        float wanted = Math.Clamp(pitch - look.Y, LowestPitch, highest);
        Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -look.X);
        Quaternion tilt = Quaternion.CreateFromAxisAngle(Vector3.UnitX, wanted - pitch);
        place.Rotation = Quaternion.Normalize(turn * place.Rotation * tilt);
        _game.Transforms.SetLocal(camera, in place);
    }

    private void ZoomCamera(Entity camera)
    {
        float notches = _input.GetMovement(_zoom).X;
        if (notches == 0)
        {
            return;
        }

        Keep(camera);
        float zoom = _cameras.GetZoom(camera) * MathF.Pow(ZoomPerNotch, notches);
        _cameras.SetZoom(camera, Math.Clamp(zoom, LeastZoom, MostZoom));
    }

    // Keeps where the level has the camera, before it is first moved.
    private void Keep(Entity camera)
    {
        if (_moved == camera)
        {
            return;
        }

        _moved = camera;
        _place = _game.Transforms.GetLocal(camera);
    }

    // Once another is live, so the old picture melts away as it was seen.
    private void PutBack(Entity live)
    {
        if (_moved == Entity.None || _moved == live)
        {
            return;
        }

        if (_cameras.Has(_moved))
        {
            _game.Transforms.SetLocal(_moved, in _place);
            _cameras.SetZoom(_moved, 1);
        }

        _moved = Entity.None;
    }
}
