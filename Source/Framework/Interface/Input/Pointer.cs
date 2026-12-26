using System;
using System.Numerics;
using Straylight.Engine.Graphics.Cameras;
using Straylight.Engine.Graphics.Windowing;
using Straylight.Engine.Input;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Direction;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Layers;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Input;

/// <summary>
/// The mouse's pointer and what is under it: a ray through the pointer's pixel of the picture last shown, blends between cameras
/// included (straight on for an orthographic lens, spreading by its field for a perspective one), so it goes through what the player
/// saw when they clicked. What it hovers is cast once a frame, and only when asked.
/// </summary>
public sealed class Pointer
{
    private const int MouseButtons = 8;

    private readonly InputManager _input;
    // How far each step through a thing the pointer passes goes, as a ray that starts inside a body meets it at once, and the most
    // steps it takes before it gives up.
    private const float PassStep = 0.05f;
    private const int MostSteps = 64;

    private readonly TagTable _tags;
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

    /// <summary>The bodies and areas <see cref="Hovered"/> finds: the solid ones, until the game says otherwise.</summary>
    public LayerMask HoverLayers;

    /// <summary>The pointer passes through what carries this tag, such as a room's walls on the camera's side; none stops at everything.</summary>
    public Tag Through;

    /// <summary>How it looks over the world, the arrow until the game says otherwise, such as over a door.</summary>
    public CursorShape Shape;

    /// <summary>How it looks over the interface, which keeps it as the control under the pointer asks.</summary>
    public CursorShape InterfaceShape;

    internal Pointer(InputManager input, TagTable tags, PhysicsManager? physics, DirectionManager? direction)
    {
        _input = input;
        _tags = tags;
        _physics = physics;
        _direction = direction;
        _width = 1280;
        _height = 720;
        _hoverFrame = -1;
        HoverLayers = LayerMask.Solids;
    }

    /// <summary>Over a view of the interface or another page over the game: a press begun there and the wheel then drive no action, and nothing is hovered.</summary>
    public bool IsOverInterface
    {
        get
        {
            return _overs > 0;
        }
    }

    /// <summary>How many interfaces say that it is over them (<see cref="TellOver"/>).</summary>
    public int Overs
    {
        get
        {
            return _overs;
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

    /// <summary>The ray through the pointer into the picture shown; false with no camera shown.</summary>
    public bool TryGetRay(out Ray ray)
    {
        return TryGetRay(_input.MousePosition, out ray);
    }

    /// <summary>The ray through a pixel of the picture shown, from its near plane; false with no camera shown.</summary>
    public bool TryGetRay(Vector2 pixel, out Ray ray)
    {
        ray = default;
        CameraSetup camera;
        if (!TryGetPicture(out camera))
        {
            return false;
        }

        // The view's columns are the camera's ways: across, up and back.
        Vector3 right = new Vector3(camera.View.M11, camera.View.M21, camera.View.M31);
        Vector3 up = new Vector3(camera.View.M12, camera.View.M22, camera.View.M32);
        Vector3 forward = new Vector3(-camera.View.M13, -camera.View.M23, -camera.View.M33);
        float across = ((2 * pixel.X) / _width) - 1;
        float upward = 1 - ((2 * pixel.Y) / _height);
        float aspect = (float)_width / _height;
        if (camera.Projection.Kind == ProjectionKind.Orthographic)
        {
            float half = camera.Projection.OrthographicHeight * 0.5f;
            Vector3 side = right * (across * half * aspect);
            Vector3 lift = up * (upward * half);
            Vector3 near = forward * camera.Projection.NearPlane;
            ray = new Ray(camera.Position + side + lift + near, forward);
            return true;
        }

        float spread = MathF.Tan(camera.Projection.FieldOfView * (MathF.PI / 360));
        Vector3 sideways = right * (across * spread * aspect);
        Vector3 raised = up * (upward * spread);
        Vector3 direction = Vector3.Normalize(forward + sideways + raised);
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
        CameraSetup camera;
        if (!TryGetPicture(out camera))
        {
            return false;
        }

        Vector3 seen = Vector3.Transform(point, camera.View);
        float ahead = -seen.Z;
        behind = ahead < camera.Projection.NearPlane;
        float aspect = (float)_width / _height;
        float halfHeight = camera.Projection.OrthographicHeight * 0.5f;
        if (camera.Projection.Kind != ProjectionKind.Orthographic)
        {
            float depth = MathF.Max(MathF.Abs(ahead), camera.Projection.NearPlane);
            halfHeight = depth * MathF.Tan(camera.Projection.FieldOfView * (MathF.PI / 360));
        }

        float across = seen.X / (halfHeight * aspect);
        float upward = seen.Y / halfHeight;
        pixel = new Vector2((across + 1) * 0.5f * _width, (1 - upward) * 0.5f * _height);
        return true;
    }

    /// <summary>The first body or area under the pointer on the layers it doesn't pass through, out to the camera's far plane; casts each time it is asked.</summary>
    public bool Pick(LayerMask layers, out RayHit hit)
    {
        hit = default;
        Ray ray;
        if (_physics is null || !TryGetRay(out ray))
        {
            return false;
        }

        return Pick(ray, layers, out hit);
    }

    /// <summary>The first body or area along a ray of <see cref="TryGetRay(Vector2, out Ray)"/>, as <see cref="Pick(LayerMask, out RayHit)"/> finds it.</summary>
    public bool Pick(in Ray ray, LayerMask layers, out RayHit hit)
    {
        hit = default;
        if (_physics is null || _direction is null)
        {
            return false;
        }

        float reach = _direction.Picture.Projection.FarPlane;
        float gone = 0;
        for (int step = 0; step < MostSteps && gone < reach; step++)
        {
            _casts++;
            Ray rest = new Ray(ray.Origin + (ray.Direction * gone), ray.Direction);
            if (!_physics.Raycast(in rest, reach - gone, layers, out hit))
            {
                return false;
            }

            hit.Distance += gone;
            if (Through.IsNone || !_tags.Has(hit.Entity, Through))
            {
                return true;
            }

            gone = hit.Distance + PassStep;
        }

        hit = default;
        return false;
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

    private bool TryGetPicture(out CameraSetup picture)
    {
        picture = default;
        if (_direction is null || !_direction.HasPicture)
        {
            return false;
        }

        picture = _direction.Picture;
        return true;
    }
}
