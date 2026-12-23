using System;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Scenes;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Props;
using Straylight.Extensions.Props.Files;
using Straylight.Extensions.Props.Holding;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Layers;

namespace Straylight.Editor.Core.Props;

/// <summary>
/// A prop tried where it is made: it is opened and lit by a click, taken and thrown with the mouse, knocked, broken, set on fire and
/// doused, and stands again as it was made when that is asked or the trial ends.
/// </summary>
public sealed class PropTrial
{
    private const float Drags = 6;
    private const float KnockSpeed = 2.4f;
    private const float KnockHeight = 0.85f;
    private const float MostThrow = 9;

    private readonly EditorScene _scene;
    private readonly EditorCamera _camera;
    private readonly EntityId _propId;
    private readonly EntityId _handId;
    private Vector2 _pressed;
    private Entity _met;
    private Vector3 _grip;
    private Vector3 _target;
    private Vector3 _speed;
    private Vector3 _toTarget;
    private Quaternion _turn;
    private float _distance;
    private bool _isPressed;
    private bool _isHolding;

    public PropTrial(EditorScene scene, EditorCamera camera, EntityId prop, EntityId hand)
    {
        _scene = scene;
        _camera = camera;
        _propId = prop;
        _handId = hand;
    }

    /// <summary>Raised when what it says or what can be done has changed.</summary>
    public event Action? Changed;

    public bool IsRunning { get; private set; }

    /// <summary>What just happened, or what can be done.</summary>
    public string Told { get; private set; } = string.Empty;

    public bool IsBurning
    {
        get { return HasFlag(PropFlags.Burning); }
    }

    public bool IsBroken
    {
        get { return HasFlag(PropFlags.Broken); }
    }

    public void Start()
    {
        Entity prop;
        if (IsRunning || FindProps(out prop) is null)
        {
            return;
        }

        IsRunning = true;
        _scene.View.IsRunning = true;
        Tell("Click what opens or shines, drag it to take and throw it.");
    }

    public void Stop()
    {
        if (!IsRunning)
        {
            return;
        }

        IsRunning = false;
        _isPressed = false;
        _isHolding = false;
        _scene.View.IsRunning = false;
        _scene.ShowAgain();
        Tell(string.Empty);
    }

    /// <summary>Stands it again as it was made, and goes on.</summary>
    public void PutBack()
    {
        _isPressed = false;
        _isHolding = false;
        _scene.ShowAgain();
        Tell("As it was made.");
    }

    /// <summary>A push near its top, away from who looks.</summary>
    public void Knock()
    {
        Entity prop;
        PropTable? props = FindProps(out prop);
        if (props is null || (props.GetFlags(prop) & PropFlags.Broken) != 0)
        {
            return;
        }

        if ((props.GetFlags(prop) & PropFlags.Loose) == 0)
        {
            if (props.GetFile(prop).Loosens <= 0)
            {
                Tell("It stands still: a knock does not move it.");
                return;
            }

            props.SetBody(prop, PropBodyType.Loose);
        }

        Vector3 way = _camera.Forward;
        way.Y = 0;
        way = Vector3.Normalize(way);
        Bounds box = props.GetBounds(prop);
        Vector3 at = box.Center;
        at.Y = box.Min.Y + ((box.Max.Y - box.Min.Y) * KnockHeight);
        Vector3 point = Vector3.Transform(at, _scene.Game.Transforms.GetWorld(prop));
        _scene.Game.Physics.AddImpulse(prop, way * (props.GetMass(prop) * KnockSpeed), point);
        Tell("Knocked.");
    }

    public void Break()
    {
        Entity prop;
        PropTable? props = FindProps(out prop);
        if (props is null)
        {
            return;
        }

        float speed = props.Pieces.GetBreakSpeed(prop);
        Vector3 point = Vector3.Transform(props.GetBounds(prop).Center, _scene.Game.Transforms.GetWorld(prop));
        if (props.Break(prop, point, MathF.Max(speed, 3), FindHand()))
        {
            Tell("Broken, as by a knock of " + speed.ToString("0.#") + " m/s.");
            return;
        }

        Tell("It does not break. Switch Breaks on in the panel.");
    }

    /// <summary>Sets fire to it, or puts it out.</summary>
    public void Light()
    {
        Entity prop;
        PropTable? props = FindProps(out prop);
        if (props is null)
        {
            return;
        }

        if (props.Elements.Extinguish(prop, FindHand()))
        {
            Tell("Put out.");
            return;
        }

        if (props.Elements.Ignite(prop, FindHand()))
        {
            Tell("It burns for " + props.Elements.GetBurn(prop).ToString("0") + " s.");
            return;
        }

        string why = props.GetMatter(prop).Name + " does not burn.";
        if ((props.GetFlags(prop) & PropFlags.Wet) != 0)
        {
            why = "It is wet and catches no fire.";
        }
        else if (!props.GetFile(prop).Burns)
        {
            why = "It does not burn. Switch Burns on in the panel.";
        }

        Tell(why);
    }

    public void Pour()
    {
        Entity prop;
        PropTable? props = FindProps(out prop);
        if (props is null)
        {
            return;
        }

        bool burns = (props.GetFlags(prop) & PropFlags.Burning) != 0;
        props.Elements.Douse(prop, FindHand());
        if (burns)
        {
            Tell("Put out, and wet: it catches no fire now.");
            return;
        }

        Tell("Wet: it catches no fire now.");
    }

    public void Press(Vector2 pixel, int width, int height)
    {
        Entity prop;
        PropTable? props = FindProps(out prop);
        Ray ray = _camera.GetRay(pixel, width, height);
        RayHit hit;
        if (props is null || !_scene.Game.Physics.Raycast(in ray, 100, LayerMask.Solids, out hit) || props.FindProp(hit.Entity) != prop)
        {
            return;
        }

        _isPressed = true;
        _pressed = pixel;
        _met = hit.Entity;
        _distance = Vector3.Dot(hit.Point - ray.Origin, _camera.Forward) / Vector3.Dot(ray.Direction, _camera.Forward);
        Matrix4x4 back;
        Matrix4x4.Invert(_scene.Game.Transforms.GetWorld(prop), out back);
        _grip = Vector3.Transform(hit.Point, back);
        _turn = _scene.Game.Transforms.GetWorldRotation(prop);
        _target = hit.Point;
        _toTarget = hit.Point;
        _speed = Vector3.Zero;
    }

    public void Move(Vector2 pixel, int width, int height)
    {
        if (!_isPressed)
        {
            return;
        }

        Entity prop;
        PropTable? props = FindProps(out prop);
        if (props is null)
        {
            return;
        }

        if (!_isHolding && Vector2.Distance(pixel, _pressed) >= Drags)
        {
            if ((props.GetFlags(prop) & PropFlags.Loose) == 0)
            {
                _isPressed = false;
                Tell("It stands still. Make it loose to take it.");
                return;
            }

            HoldDescription hold = HoldDescription.Default();
            hold.Mode = HoldModeType.Carry;
            hold.Grip = _grip;
            hold.MaxForce = MathF.Max(hold.MaxForce, props.GetMass(prop) * 30);
            hold.MaxSpeed = MostThrow;
            hold.Slack = 5;
            _isHolding = props.Holds.Hold(FindHand(), prop, in hold);
        }

        Ray ray = _camera.GetRay(pixel, width, height);
        _target = ray.GetPoint(_distance);
        _target.Y = MathF.Max(_target.Y, 0.05f);
    }

    /// <summary>Lets go: what was only clicked opens, shuts or is switched, what was moving flies on.</summary>
    public void Release()
    {
        if (!_isPressed)
        {
            return;
        }

        _isPressed = false;
        Entity prop;
        PropTable? props = FindProps(out prop);
        if (props is null)
        {
            return;
        }

        if (_isHolding)
        {
            _isHolding = false;
            Vector3 velocity = _speed;
            float speed = velocity.Length();
            if (speed > MostThrow)
            {
                velocity *= MostThrow / speed;
            }
            else if (speed < 0.4f)
            {
                velocity = Vector3.Zero;
            }

            props.Holds.Release(FindHand(), velocity);
            return;
        }

        int part = props.Parts.FindPart(_met);
        if (part >= 0)
        {
            PropJoint joint = props.GetFile(prop).Parts[part].Joint;
            if (joint.Drive == PropDriveType.Follows)
            {
                part = joint.Leader;
            }

            props.Parts.Open(prop, part, !props.Parts.IsOpen(prop, part), FindHand());
            return;
        }

        props.SetOn(prop, (props.GetFlags(prop) & PropFlags.On) == 0);
    }

    public void Advance(float seconds)
    {
        if (!_isHolding || seconds <= 0)
        {
            return;
        }

        Entity prop;
        PropTable? props = FindProps(out prop);
        if (props is null)
        {
            _isHolding = false;
            return;
        }

        Vector3 way = (_target - _toTarget) / seconds;
        _speed = Vector3.Lerp(_speed, way, MathF.Min(seconds * 12, 1));
        _toTarget = _target;
        props.Holds.SetTarget(FindHand(), _target, _turn);
    }

    /// <summary>The props' table and the prop that is made; null while there is none.</summary>
    public PropTable? FindProps(out Entity prop)
    {
        prop = _scene.Game.Names.Find(_propId);
        PropsExtension? extension;
        if (!_scene.Game.Modules.TryGet(out extension) || extension is null || prop.IsNone || !extension.Props.Has(prop))
        {
            return null;
        }

        return extension.Props;
    }

    /// <summary>Tells the bar to look again.</summary>
    public void TellChanged()
    {
        Changed?.Invoke();
    }

    private Entity FindHand()
    {
        return _scene.Game.Names.Find(_handId);
    }

    private bool HasFlag(PropFlags flag)
    {
        Entity prop;
        PropTable? props = FindProps(out prop);
        return props is not null && (props.GetFlags(prop) & flag) != 0;
    }

    private void Tell(string text)
    {
        Told = text;
        Changed?.Invoke();
    }
}
