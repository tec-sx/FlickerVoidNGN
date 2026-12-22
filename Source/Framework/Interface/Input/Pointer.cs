using System;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Cameras;
using Straylight.Engine.Managers.Input;
using Straylight.Engine.Services.SLMath;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Physics;
using Straylight.Framework.Presentation.Direction;
using Straylight.Framework.Presentation.Direction.Cameras;

namespace Straylight.Framework.Interface.Input;

/// <summary>
/// The mouse's pointer and what is under it: a ray from the camera shown through the pointer's pixel (straight on for an orthographic
/// camera, spreading by its field for a perspective one), worked out from the pose the camera was last shown with, so it goes through
/// what the player saw when they clicked. What it hovers is cast once a frame, and only when asked.
/// </summary>
public sealed class Pointer
{
    private const int MouseButtons = 8;

    private readonly InputManager _input;
    private readonly PhysicsManager? _physics;
    private readonly DirectionManager? _direction;
    private int _width;
    private int _height;
    private int _frame;
    private int _hoverFrame;
    private RayHit _hover;
    private int _casts;
    private int _overs;
    private int _interfaceButtons;

    /// <summary>The bodies and areas <see cref="Hovered"/> finds.</summary>
    public LayerMask HoverLayers;

    internal Pointer(InputManager input, PhysicsManager? physics, DirectionManager? direction)
    {
        _input = input;
        _physics = physics;
        _direction = direction;
        _width = 1280;
        _height = 720;
        _hoverFrame = -1;
        HoverLayers = LayerMask.All;
    }

    /// <summary>Over a view of the interface or another page over the game: a press begun there and the wheel then drive no action, and nothing is hovered.</summary>
    public bool IsOverInterface
    {
        get
        {
            return _overs > 0;
        }
    }

    /// <summary>In pixels from the window's top left.</summary>
    public Vector2 Position
    {
        get
        {
            return _input.MousePosition;
        }
    }

    /// <summary>How far it moved this frame, in pixels.</summary>
    public Vector2 Delta
    {
        get
        {
            return _input.MouseDelta;
        }
    }

    public int ScreenWidth
    {
        get
        {
            return _width;
        }
    }

    public int ScreenHeight
    {
        get
        {
            return _height;
        }
    }

    /// <summary>The first body or area under the pointer on <see cref="HoverLayers"/>; none over the interface or with no camera shown.</summary>
    public Entity Hovered
    {
        get
        {
            FindHover();
            return _hover.Entity;
        }
    }

    /// <summary>Where the pointer meets what it hovers.</summary>
    public RayHit HoverHit
    {
        get
        {
            FindHover();
            return _hover;
        }
    }

    internal int Casts
    {
        get
        {
            return _casts;
        }
    }

    /// <summary>A bit for each mouse button whose press began over the interface: it is the interface's until it is let go, wherever the pointer goes.</summary>
    internal int InterfaceButtons
    {
        get
        {
            return _interfaceButtons;
        }
    }

    /// <summary>Told true once by whatever interface the pointer comes over and false once as it leaves it, so several may lie over the game.</summary>
    public void TellOver(bool over)
    {
        if (over)
        {
            _overs++;
        }
        else
        {
            _overs--;
        }
    }

    /// <summary>The size in pixels of the view the pointer is over, the window's; the game keeps it.</summary>
    public void SetScreen(int width, int height)
    {
        if (width > 0 && height > 0)
        {
            _width = width;
            _height = height;
        }
    }

    /// <summary>The ray through the pointer from the camera shown; false with no camera shown.</summary>
    public bool TryGetRay(out Ray ray)
    {
        return TryGetRay(_input.MousePosition, out ray);
    }

    /// <summary>The ray through a pixel from the camera shown, from its near plane; false with no camera shown.</summary>
    public bool TryGetRay(Vector2 pixel, out Ray ray)
    {
        ray = default;
        CameraPose camera;
        if (!TryGetCamera(out camera))
        {
            return false;
        }

        float across = ((2 * pixel.X) / _width) - 1;
        float upward = 1 - ((2 * pixel.Y) / _height);
        float aspect = (float)_width / _height;
        if (camera.Projection.Kind == ProjectionKind.Orthographic)
        {
            float half = camera.Projection.OrthographicHeight * 0.5f;
            Vector3 side = camera.Right * (across * half * aspect);
            Vector3 lift = camera.Up * (upward * half);
            Vector3 near = camera.Forward * camera.Projection.NearPlane;
            ray = new Ray(camera.Position + side + lift + near, camera.Forward);
            return true;
        }

        float spread = MathF.Tan(camera.Projection.FieldOfView * (MathF.PI / 360));
        Vector3 sideways = camera.Right * (across * spread * aspect);
        Vector3 raised = camera.Up * (upward * spread);
        Vector3 direction = Vector3.Normalize(camera.Forward + sideways + raised);
        ray = new Ray(camera.Position, direction);
        return true;
    }

    /// <summary>
    /// Where a point of the world is seen, in pixels from the window's top left, as a prompt over a thing is placed; false with no
    /// camera shown or for a point behind its near plane. A pixel outside the screen is given as it is.
    /// </summary>
    public bool TryGetPixel(Vector3 point, out Vector2 pixel)
    {
        bool behind;
        if (!TryGetPixel(point, out pixel, out behind) || behind)
        {
            pixel = default;
            return false;
        }

        return true;
    }

    /// <summary>
    /// Where a point of the world is seen, false only with no camera shown. For a point behind the camera's near plane the pixel is
    /// on the side the point lies, as if seen with the camera turned round to it, so a marker kept on screen can point the way to turn.
    /// </summary>
    public bool TryGetPixel(Vector3 point, out Vector2 pixel, out bool behind)
    {
        pixel = default;
        behind = false;
        CameraPose camera;
        if (!TryGetCamera(out camera))
        {
            return false;
        }

        Vector3 offset = point - camera.Position;
        float ahead = Vector3.Dot(offset, camera.Forward);
        behind = ahead < camera.Projection.NearPlane;
        float aspect = (float)_width / _height;
        float halfHeight = camera.Projection.OrthographicHeight * 0.5f;
        if (camera.Projection.Kind != ProjectionKind.Orthographic)
        {
            float depth = MathF.Max(MathF.Abs(ahead), camera.Projection.NearPlane);
            halfHeight = depth * MathF.Tan(camera.Projection.FieldOfView * (MathF.PI / 360));
        }

        float across = Vector3.Dot(offset, camera.Right) / (halfHeight * aspect);
        float upward = Vector3.Dot(offset, camera.Up) / halfHeight;
        pixel = new Vector2((across + 1) * 0.5f * _width, (1 - upward) * 0.5f * _height);
        return true;
    }

    /// <summary>The first body or area under the pointer on the layers, out to the camera's far plane; casts each time it is asked.</summary>
    public bool Pick(LayerMask layers, out RayHit hit)
    {
        hit = default;
        Ray ray;
        if (_physics is null || !TryGetRay(out ray))
        {
            return false;
        }

        Entity camera = _direction!.Shown;
        CameraProjection projection = _direction.Cameras.GetShownProjection(camera);
        _casts++;
        return _physics.Raycast(in ray, projection.FarPlane, layers, out hit);
    }

    internal void Advance()
    {
        _frame++;
        _casts = 0;
        for (int code = 1; code < MouseButtons; code++)
        {
            MouseButton button = (MouseButton)code;
            if (_input.WasPressed(button) && IsOverInterface)
            {
                _interfaceButtons |= 1 << code;
            }
            else if (_input.WasPressed(button) || !_input.IsDown(button))
            {
                _interfaceButtons &= ~(1 << code);
            }
        }
    }

    private void FindHover()
    {
        if (_hoverFrame == _frame)
        {
            return;
        }

        _hoverFrame = _frame;
        _hover = default;
        if (IsOverInterface)
        {
            return;
        }

        RayHit hit;
        if (Pick(HoverLayers, out hit))
        {
            _hover = hit;
        }
    }

    private bool TryGetCamera(out CameraPose pose)
    {
        pose = default;
        if (_direction is null)
        {
            return false;
        }

        Entity camera = _direction.Shown;
        CameraTable cameras = _direction.Cameras;
        if (camera.IsNone || !cameras.Has(camera))
        {
            return false;
        }

        Quaternion rotation = cameras.GetShownRotation(camera);
        pose.Position = cameras.GetShownPosition(camera);
        pose.Projection = cameras.GetShownProjection(camera);
        pose.Forward = Vector3.Transform(-Vector3.UnitZ, rotation);
        pose.Right = Vector3.Transform(Vector3.UnitX, rotation);
        pose.Up = Vector3.Transform(Vector3.UnitY, rotation);
        return true;
    }

    /// <summary>The camera shown as last shown: where it stands, its three ways, and how it sees.</summary>
    private struct CameraPose
    {
        public Vector3 Position;
        public Vector3 Forward;
        public Vector3 Right;
        public Vector3 Up;
        public CameraProjection Projection;
    }
}
