using System;
using System.Numerics;
using Straylight.Extensions.Camera;
using Straylight.Extensions.Camera.Transitions;
using Straylight.Extensions.Vehicles;
using Straylight.Framework;
using Straylight.Framework.Direction;
using Straylight.Framework.Direction.Cameras;
using Straylight.Framework.Entities;

namespace Straylight.Kits.Driving;

/// <summary>
/// The picture while the player drives: a camera of the kit's own that sees as the scene's does, from the same side, with the vehicle in
/// the middle; it looks ahead of the vehicle's way and shows more the faster it goes. It never turns with the vehicle.
/// </summary>
internal sealed class DriveCamera
{
    // Seconds the look ahead and the width take to follow the speed.
    private const float Settle = 1.2f;
    private const float LeastDistance = 5;

    private readonly Game _game;
    private readonly VehicleTable _vehicles;
    private readonly DrivingSetup _setup;
    private readonly CameraDirector _director;
    private readonly DirectionManager _direction;
    private Entity _camera;
    private Vector3 _offset;
    private Vector3 _ahead;
    private float _zoom;
    private float _wider;

    public DriveCamera(Game game, VehicleTable vehicles, DrivingSetup setup, CameraDirector director, DirectionManager direction)
    {
        _game = game;
        _vehicles = vehicles;
        _setup = setup;
        _director = director;
        _direction = direction;
    }

    public Entity Camera
    {
        get
        {
            return _camera;
        }
    }

    public void Begin(Entity vehicle)
    {
        Entity live = _director.Live;
        if (live.IsNone || !_direction.Cameras.Has(live))
        {
            return;
        }

        CameraDescription description = _direction.Cameras.GetDescription(live);
        description.HasLimits = false;
        Quaternion rotation = _direction.Cameras.GetShownRotation(live);
        Vector3 eye = _direction.Cameras.GetShownPosition(live);
        Vector3 forward = Vector3.Transform(-Vector3.UnitZ, rotation);
        Vector3 place = _game.Transforms.GetWorldPosition(vehicle);
        float distance = MathF.Max(Vector3.Dot(place - eye, forward), LeastDistance);
        _offset = forward * -distance;
        _ahead = Vector3.Zero;
        _wider = 0;
        _zoom = _direction.Cameras.GetZoom(live);

        _camera = _game.Entities.Create();
        Transform start = Transform.Identity;
        start.Position = place + _offset;
        start.Rotation = rotation;
        _game.Transforms.Add(_camera, in start, Entity.None);
        _direction.Cameras.Add(_camera, in description);
        _direction.Cameras.SetZoom(_camera, _zoom);
        FollowDescription follow = FollowDescription.Of(vehicle);
        follow.Offset = _offset;
        _direction.Follows.Add(_camera, in follow);
        CameraTransition blend = CameraTransition.Blend(_setup.BlendSeconds);
        _director.Push(_camera, in blend);
    }

    public void Update(Entity vehicle, float seconds)
    {
        if (_camera.IsNone)
        {
            return;
        }

        Vector3 velocity = _game.Physics.GetVelocity(vehicle);
        velocity.Y = 0;
        float top = MathF.Max(_vehicles.GetFile(vehicle).Drive.TopSpeed, 1);
        float share = MathF.Min(velocity.Length() / top, 1);
        _ahead = Damping.Toward(_ahead, velocity * _setup.LookAhead, seconds, Settle);
        _wider = Damping.Toward(_wider, share * _setup.ZoomOut, seconds, Settle);
        _direction.Follows.SetOffset(_camera, _offset + _ahead);
        _direction.Cameras.SetZoom(_camera, _zoom / (1 + _wider));
    }

    public void End()
    {
        if (_camera.IsNone)
        {
            return;
        }

        if (_director.Live == _camera)
        {
            CameraTransition blend = CameraTransition.Blend(_setup.BlendSeconds);
            _director.Pop(in blend);
        }

        if (_game.Entities.IsAlive(_camera))
        {
            _game.Entities.Destroy(_camera);
        }

        _camera = Entity.None;
    }
}
